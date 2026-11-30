using NepiDeploy.Catalog;
using NepiDeploy.Core.Logging;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.Storage;
using NepiDeploy.Download;
using NepiDeploy.Hardware;
using NepiDeploy.Install;
using NepiDeploy.Reporting;

namespace NepiDeploy.App;

/// <summary>
/// Central lightweight dependency container holding all independent subsystems.
/// </summary>
public sealed class AppServices : IDisposable
{
    public PortableStorageManager Storage { get; }
    public PortableFileLogger Logger { get; }
    public AppSettings Settings { get; set; }
    public CatalogRepository Catalog { get; }
    public HardwareDetectionService Hardware { get; }
    public InstallationVerifier Verifier { get; }
    public OfficeDeploymentManager Office { get; }
    public PackageExecutionRouter Executor { get; }
    public DownloadManagerService Downloads { get; }
    public SequentialInstallEngine InstallQueue { get; }
    public ReportingAndHistoryService Reporting { get; }

    public HardwareSnapshot? LastHardwareSnapshot { get; set; }

    public AppServices(string? overrideRoot = null)
    {
        Storage = new PortableStorageManager(overrideRoot);
        Storage.EnsureDirectoryStructure();
        Settings = Storage.LoadSettings();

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

        InstallQueue.ItemRecordedForHistory += (_, item) => Reporting.RecordInstall(item);
        Logger.Info("App", $"Nepi Deploy initialized. Root={Storage.ActivePackageRoot}, Mode={Settings.Mode}, CatalogCount={Catalog.TotalCount}");
    }

    public void SaveSettings()
    {
        Storage.SaveSettings(Settings);
        Downloads.UpdateConcurrency(Settings.MaxConcurrentDownloads);
    }

    public void Dispose()
    {
        Downloads.Dispose();
    }
}
