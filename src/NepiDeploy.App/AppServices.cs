using System.Net.NetworkInformation;
using NepiDeploy.Catalog;
using NepiDeploy.Core;
using NepiDeploy.Core.Logging;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.Storage;
using NepiDeploy.Download;
using NepiDeploy.Hardware;
using NepiDeploy.Install;
using NepiDeploy.Reporting;

namespace NepiDeploy.App;

/// <summary>
/// Central lightweight dependency container holding all independent subsystems
/// and the persistent Unified Library State (selections, download/install statuses).
/// </summary>
public sealed class AppServices : IDisposable
{
    public PortableStorageManager Storage { get; }
    public PortableFileLogger Logger { get; }
    public AppSettings Settings { get; set; }
    public UnifiedLibraryStateStore LibraryStateStore { get; }
    public UnifiedLibraryState LibraryState { get; }
    public CatalogRepository Catalog { get; }
    public HardwareDetectionService Hardware { get; }
    public InstallationVerifier Verifier { get; }
    public OfficeDeploymentManager Office { get; }
    public PackageExecutionRouter Executor { get; }
    public DownloadManagerService Downloads { get; }
    public SequentialInstallEngine InstallQueue { get; }
    public ReportingAndHistoryService Reporting { get; }

    public HardwareSnapshot? LastHardwareSnapshot { get; set; }

    /// <summary>Cached per-package installation verification snapshot (populated asynchronously on startup and refresh).</summary>
    public Dictionary<string, InstallVerificationResult> InstalledStatusCache { get; } = new(StringComparer.OrdinalIgnoreCase);
    public event EventHandler? LibraryStateChanged;

    public AppServices(string? overrideRoot = null)
    {
        Storage = new PortableStorageManager(overrideRoot);
        Storage.EnsureDirectoryStructure();
        Settings = Storage.LoadSettings();
        // Unified experience: never lock user out of downloading when internet is available unless explicitly disabled
        Settings.Mode = OperatingMode.PrepareAndDownload;

        LibraryStateStore = new UnifiedLibraryStateStore(Storage.SettingsDirectory);
        LibraryState = LibraryStateStore.Load();

        Logger = new PortableFileLogger(Storage.LogsDirectory);
        Catalog = new CatalogRepository(Storage);
        Catalog.EnsureInitialized();

        Hardware = new HardwareDetectionService();
        Verifier = new InstallationVerifier(Hardware);
        Office = new OfficeDeploymentManager(Storage, Logger);
        Executor = new PackageExecutionRouter(Storage, Verifier, Office, Hardware, Logger);
        Downloads = new DownloadManagerService(Storage, Catalog, Logger, () => Settings);
        InstallQueue = new SequentialInstallEngine(Storage, Catalog, Executor, Verifier, Logger, () => Settings);
        Reporting = new ReportingAndHistoryService(Storage);

        // Keep persistent state updated automatically on download & install events
        Downloads.ItemUpdated += (_, item) =>
        {
            if (item.Status == DownloadStatus.Completed)
            {
                LibraryState.FailedDownloadReasons.Remove(item.PackageId);
                LibraryState.VerificationFailedPackages.Remove(item.PackageId);
                if (!string.IsNullOrWhiteSpace(item.Version))
                    LibraryState.DiscoveredOnlineVersions[item.PackageId] = item.Version;
                SaveLibraryState();
            }
            else if (item.Status == DownloadStatus.Failed)
            {
                bool verifyFail = item.ErrorMessage?.Contains("SHA-256", StringComparison.OrdinalIgnoreCase) == true
                    || item.ErrorMessage?.Contains("signature", StringComparison.OrdinalIgnoreCase) == true;
                if (verifyFail) LibraryState.VerificationFailedPackages[item.PackageId] = true;
                LibraryState.FailedDownloadReasons[item.PackageId] = item.ErrorMessage ?? "Download failed";
                SaveLibraryState();
            }
            LibraryStateChanged?.Invoke(this, EventArgs.Empty);
        };

        InstallQueue.ItemRecordedForHistory += (_, item) =>
        {
            Reporting.RecordInstall(item);
            LibraryState.LastRecordedInstallStatuses[item.PackageId] = item.Status;
            LibraryState.LastRecordedInstallMessages[item.PackageId] = item.ResultMessage;
            SaveLibraryState();
            LibraryStateChanged?.Invoke(this, EventArgs.Empty);
        };

        Logger.Info("App", $"Nepi Deploy initialized (Unified Library). Root={Storage.ActivePackageRoot}, CatalogCount={Catalog.TotalCount}");
    }

    public bool IsNetworkLikelyAvailable()
    {
        try { return NetworkInterface.GetIsNetworkAvailable(); }
        catch { return false; }
    }

    public Task RefreshInstalledStatusScanAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var all = Catalog.GetAll();
            var fresh = new Dictionary<string, InstallVerificationResult>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in all)
            {
                if (ct.IsCancellationRequested) break;
                // Only run fast registry/file/Office verification (skip WMI GPU loop per package; check drivers separately)
                if (m.PackageType is PackageType.ExeInstaller or PackageType.MsiInstaller or PackageType.MsixPackage or PackageType.OfficeDeploymentTool)
                {
                    var res = Verifier.Verify(m, postInstallCheck: false);
                    fresh[m.Id] = res;
                }
            }
            lock (InstalledStatusCache)
            {
                InstalledStatusCache.Clear();
                foreach (var kv in fresh) InstalledStatusCache[kv.Key] = kv.Value;
            }
            LibraryStateChanged?.Invoke(this, EventArgs.Empty);
        }, ct);
    }

    public UnifiedDownloadBadge GetDownloadBadge(string packageId, IReadOnlyList<DownloadedPackageRecord>? localCopies, out double? activePercent)
    {
        activePercent = null;
        var active = Downloads.GetQueueSnapshot()
            .LastOrDefault(d => d.PackageId.Equals(packageId, StringComparison.OrdinalIgnoreCase));

        if (active != null)
        {
            if (active.Status is DownloadStatus.Downloading or DownloadStatus.Resolving or DownloadStatus.Verifying or DownloadStatus.Queued)
            {
                activePercent = active.TotalBytes > 0 ? active.ProgressPercent : null;
                return UnifiedDownloadBadge.Downloading;
            }
            if (active.Status == DownloadStatus.Paused)
                return UnifiedDownloadBadge.Paused;
        }

        if (LibraryState.VerificationFailedPackages.TryGetValue(packageId, out var vf) && vf)
            return UnifiedDownloadBadge.VerificationFailed;

        if (localCopies != null && localCopies.Count > 0)
        {
            if (localCopies[0].SignatureStatus == SignatureStatus.InvalidOrTampered)
                return UnifiedDownloadBadge.VerificationFailed;

            if (LibraryState.DiscoveredOnlineVersions.TryGetValue(packageId, out var onlineVer) &&
                !string.IsNullOrWhiteSpace(onlineVer) &&
                !string.Equals(onlineVer, localCopies[0].Version, StringComparison.OrdinalIgnoreCase) &&
                !onlineVer.Equals("Latest", StringComparison.OrdinalIgnoreCase))
            {
                return UnifiedDownloadBadge.UpdateAvailable;
            }

            return UnifiedDownloadBadge.Downloaded;
        }

        return UnifiedDownloadBadge.NotDownloaded;
    }

    public UnifiedInstallBadge GetInstallBadge(string packageId)
    {
        var activeQ = InstallQueue.GetQueueSnapshot()
            .LastOrDefault(q => q.PackageId.Equals(packageId, StringComparison.OrdinalIgnoreCase));
        if (activeQ != null && activeQ.Status is InstallStatus.Running or InstallStatus.Verifying)
            return UnifiedInstallBadge.Installing;

        if (LibraryState.LastRecordedInstallStatuses.TryGetValue(packageId, out var lastStatus))
        {
            if (lastStatus == InstallStatus.RebootRequired) return UnifiedInstallBadge.RebootRequired;
            if (lastStatus == InstallStatus.ActivationRequired) return UnifiedInstallBadge.ActivationRequired;
            if (lastStatus == InstallStatus.Failed) return UnifiedInstallBadge.Failed;
            if (lastStatus == InstallStatus.InstalledAndVerified) return UnifiedInstallBadge.Installed;
            if (lastStatus == InstallStatus.AlreadyInstalled) return UnifiedInstallBadge.AlreadyInstalled;
        }

        lock (InstalledStatusCache)
        {
            if (InstalledStatusCache.TryGetValue(packageId, out var ver) && ver.IsInstalled)
                return UnifiedInstallBadge.AlreadyInstalled;
        }

        return UnifiedInstallBadge.NotInstalled;
    }

    public void SaveLibraryState() => LibraryStateStore.Save(LibraryState);

    public void SaveSettings()
    {
        Storage.SaveSettings(Settings);
        Downloads.UpdateConcurrency(Settings.MaxConcurrentDownloads);
    }

    public void Dispose()
    {
        SaveLibraryState();
        Downloads.Dispose();
    }
}

