using System.Text.Json;
using NepiDeploy.Catalog;
using NepiDeploy.Core;
using NepiDeploy.Core.Logging;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.Storage;

namespace NepiDeploy.Install;

public sealed class InstallQueueItem
{
    public string QueueItemId { get; set; } = Guid.NewGuid().ToString("N");
    public string PackageId { get; set; } = string.Empty;
    public string RecordId { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public PackageType PackageType { get; set; }
    public ArchitectureType Architecture { get; set; }
    public bool SilentInstall { get; set; } = true;
    public bool SkipIfAlreadyInstalled { get; set; } = true;
    public InstallStatus Status { get; set; } = InstallStatus.Pending;
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public int? ExitCode { get; set; }
    public string ResultMessage { get; set; } = "Queued";
    public string? ErrorDetails { get; set; }
    public string? VerificationEvidence { get; set; }
    public string? DetectedVersion { get; set; }
}

/// <summary>
/// Persistent sequential installation engine. Runs compatible installers one at a time,
/// respects dependencies, blocks benchmarks/DDU/ISOs/APKs from unintended auto-execution,
/// and survives application restarts via History/install-queue.json.
/// </summary>
public sealed class SequentialInstallEngine
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private readonly PortableStorageManager _storage;
    private readonly CatalogRepository _catalog;
    private readonly PackageExecutionRouter _router;
    private readonly InstallationVerifier _verifier;
    private readonly PortableFileLogger _logger;
    private readonly Func<AppSettings> _settingsAccessor;
    private readonly object _lock = new();
    private List<InstallQueueItem> _items = new();
    private CancellationTokenSource? _runCts;
    private bool _pauseRequested;
    private bool _isRunning;

    public event EventHandler<InstallQueueItem>? ItemChanged;
    public event EventHandler<InstallQueueItem>? ItemRecordedForHistory;
    public event EventHandler<bool>? RunningStateChanged;

    public SequentialInstallEngine(
        PortableStorageManager storage,
        CatalogRepository catalog,
        PackageExecutionRouter router,
        InstallationVerifier verifier,
        PortableFileLogger logger,
        Func<AppSettings> settingsAccessor)
    {
        _storage = storage;
        _catalog = catalog;
        _router = router;
        _verifier = verifier;
        _logger = logger;
        _settingsAccessor = settingsAccessor;
        LoadPersistedQueue();
    }

    public bool IsRunning => _isRunning;
    public bool IsPaused => _pauseRequested;

    public IReadOnlyList<InstallQueueItem> GetQueueSnapshot()
    {
        lock (_lock) return _items.ToList();
    }

    public (bool Added, string Reason) Enqueue(PackageManifest manifest, DownloadedPackageRecord record, bool silent = true)
    {
        // Safety guard: never silently batch stress tests, DDU, ISOs, or Android APKs
        if (manifest.IsStressTest || manifest.PackageType == PackageType.DiagnosticBenchmark)
            return (false, $"{manifest.Name} is a benchmark/stress test and must be launched manually from Diagnostics & Benchmarks.");
        if (manifest.Id.Equals("ddu", StringComparison.OrdinalIgnoreCase))
            return (false, "Display Driver Uninstaller (DDU) must never be queued for automatic execution. Launch manually after reading Safe Mode guidance.");
        if (manifest.PackageType == PackageType.BootableIso)
            return (false, $"{manifest.Name} is a bootable ISO image, not an installer. Use Mount or Rufus/Ventoy.");
        if (manifest.PackageType == PackageType.AndroidApk)
            return (false, $"{manifest.Name} is an Android APK companion package and cannot be installed on Windows.");

        var item = new InstallQueueItem
        {
            PackageId = manifest.Id,
            RecordId = record.RecordId,
            PackageName = manifest.Name,
            Version = record.Version,
            PackageType = manifest.PackageType,
            Architecture = record.Architecture,
            SilentInstall = silent,
            Status = InstallStatus.Pending,
            ResultMessage = "Waiting in sequential queue"
        };

        lock (_lock)
        {
            _items.Add(item);
            SavePersistedQueue();
        }
        ItemChanged?.Invoke(this, item);
        return (true, "Added to sequential installation queue.");
    }

    public void MoveItem(string queueItemId, int delta)
    {
        lock (_lock)
        {
            var idx = _items.FindIndex(i => i.QueueItemId == queueItemId);
            if (idx < 0) return;
            var target = Math.Clamp(idx + delta, 0, _items.Count - 1);
            if (target == idx) return;
            var item = _items[idx];
            _items.RemoveAt(idx);
            _items.Insert(target, item);
            SavePersistedQueue();
            ItemChanged?.Invoke(this, item);
        }
    }

    public void SkipItem(string queueItemId)
    {
        lock (_lock)
        {
            var item = _items.FirstOrDefault(i => i.QueueItemId == queueItemId);
            if (item == null || item.Status == InstallStatus.Running) return;
            item.Status = InstallStatus.Skipped;
            item.ResultMessage = "Skipped by technician";
            item.CompletedAtUtc = DateTimeOffset.UtcNow;
            SavePersistedQueue();
            ItemChanged?.Invoke(this, item);
        }
    }

    public void RetryItem(string queueItemId)
    {
        lock (_lock)
        {
            var item = _items.FirstOrDefault(i => i.QueueItemId == queueItemId);
            if (item == null || item.Status == InstallStatus.Running) return;
            item.Status = InstallStatus.Pending;
            item.ErrorDetails = null;
            item.ResultMessage = "Re-queued for retry";
            item.StartedAtUtc = null;
            item.CompletedAtUtc = null;
            SavePersistedQueue();
            ItemChanged?.Invoke(this, item);
        }
    }

    public void RemoveItem(string queueItemId)
    {
        lock (_lock)
        {
            var item = _items.FirstOrDefault(i => i.QueueItemId == queueItemId);
            if (item == null || item.Status == InstallStatus.Running) return;
            _items.Remove(item);
            SavePersistedQueue();
        }
    }

    public void ClearCompleted()
    {
        lock (_lock)
        {
            _items.RemoveAll(i => i.Status is InstallStatus.InstalledAndVerified or InstallStatus.AlreadyInstalled or InstallStatus.Skipped or InstallStatus.Cancelled);
            SavePersistedQueue();
        }
    }

    public void RequestPause()
    {
        _pauseRequested = true;
        _logger.Info("InstallQueue", "Pause requested — queue will pause safely after the current package completes.");
    }

    public void CancelQueue()
    {
        _pauseRequested = false;
        _runCts?.Cancel();
        _logger.Warn("InstallQueue", "Cancellation requested for installation queue.");
    }

    public async Task StartAsync(bool safetyConfirmedForDriversAndLegacy = false)
    {
        if (_isRunning) return;
        _isRunning = true;
        _pauseRequested = false;
        _runCts = new CancellationTokenSource();
        RunningStateChanged?.Invoke(this, true);

        var ct = _runCts.Token;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (_pauseRequested)
                {
                    _logger.Info("InstallQueue", "Sequential installation queue paused.");
                    break;
                }

                InstallQueueItem? next;
                lock (_lock)
                {
                    next = _items.FirstOrDefault(i => i.Status == InstallStatus.Pending);
                }
                if (next == null) break;

                await ExecuteSingleQueueItemAsync(next, safetyConfirmedForDriversAndLegacy, ct).ConfigureAwait(false);
            }
        }
        finally
        {
            _isRunning = false;
            _runCts?.Dispose();
            _runCts = null;
            RunningStateChanged?.Invoke(this, false);
        }
    }

    private async Task ExecuteSingleQueueItemAsync(InstallQueueItem item, bool safetyConfirmed, CancellationToken ct)
    {
        var manifest = _catalog.GetById(item.PackageId);
        var record = _storage.LoadDownloadedLibrary().FirstOrDefault(r => r.RecordId == item.RecordId)
            ?? _storage.LoadDownloadedLibrary().FirstOrDefault(r => r.PackageId == item.PackageId);

        item.StartedAtUtc = DateTimeOffset.UtcNow;

        if (manifest == null || record == null)
        {
            item.Status = InstallStatus.Failed;
            item.ErrorDetails = "Offline package file or catalog manifest not found on portable storage.";
            item.ResultMessage = item.ErrorDetails;
            item.CompletedAtUtc = DateTimeOffset.UtcNow;
            SaveAndNotify(item);
            ItemRecordedForHistory?.Invoke(this, item);
            return;
        }

        // Pre-check if already installed
        if (item.SkipIfAlreadyInstalled &&
            manifest.PackageType is PackageType.ExeInstaller or PackageType.MsiInstaller or PackageType.MsixPackage or PackageType.OfficeDeploymentTool)
        {
            var preCheck = _verifier.Verify(manifest, postInstallCheck: false);
            if (preCheck.IsInstalled)
            {
                item.Status = InstallStatus.AlreadyInstalled;
                item.DetectedVersion = preCheck.DetectedVersion;
                item.VerificationEvidence = preCheck.Evidence;
                item.ResultMessage = $"Already installed ({preCheck.Evidence}). Skipped to avoid unwanted overwrite.";
                item.CompletedAtUtc = DateTimeOffset.UtcNow;
                SaveAndNotify(item);
                ItemRecordedForHistory?.Invoke(this, item);
                return;
            }
        }

        item.Status = InstallStatus.Running;
        item.ResultMessage = $"Installing {item.PackageName}...";
        SaveAndNotify(item);

        try
        {
            var settings = _settingsAccessor();
            var outcome = await _router.ExecuteAsync(
                manifest,
                record,
                silent: item.SilentInstall,
                createRestorePointForDrivers: settings.CreateRestorePointBeforeDriverInstall,
                safetyConfirmed: safetyConfirmed,
                ct: ct).ConfigureAwait(false);

            item.Status = outcome.Status;
            item.ExitCode = outcome.ExitCode;
            item.ResultMessage = outcome.Message;
            item.VerificationEvidence = outcome.VerificationEvidence;
            item.DetectedVersion = outcome.DetectedVersion;
            if (outcome.Status == InstallStatus.Failed)
                item.ErrorDetails = outcome.Message;
            item.CompletedAtUtc = DateTimeOffset.UtcNow;
        }
        catch (OperationCanceledException)
        {
            item.Status = InstallStatus.Cancelled;
            item.ResultMessage = "Cancelled during installation.";
            item.CompletedAtUtc = DateTimeOffset.UtcNow;
        }
        catch (Exception ex)
        {
            item.Status = InstallStatus.Failed;
            item.ErrorDetails = ex.Message;
            item.ResultMessage = $"Exception: {ex.Message}";
            item.CompletedAtUtc = DateTimeOffset.UtcNow;
            _logger.Error("InstallQueue", $"Failed installing {item.PackageName}", ex);
        }

        SaveAndNotify(item);
        ItemRecordedForHistory?.Invoke(this, item);
    }

    private void SaveAndNotify(InstallQueueItem item)
    {
        lock (_lock) SavePersistedQueue();
        ItemChanged?.Invoke(this, item);
    }

    private void LoadPersistedQueue()
    {
        try
        {
            if (!File.Exists(_storage.QueuePersistencePath)) return;
            var loaded = JsonSerializer.Deserialize<List<InstallQueueItem>>(File.ReadAllText(_storage.QueuePersistencePath));
            if (loaded != null)
            {
                // Recover any item that was mid-run if the machine rebooted/closed
                foreach (var it in loaded.Where(i => i.Status == InstallStatus.Running))
                {
                    it.Status = InstallStatus.Pending;
                    it.ResultMessage = "Recovered after restart — ready to resume";
                }
                _items = loaded;
            }
        }
        catch
        {
            _items = new();
        }
    }

    private void SavePersistedQueue()
    {
        try
        {
            Directory.CreateDirectory(_storage.HistoryDirectory);
            File.WriteAllText(_storage.QueuePersistencePath, JsonSerializer.Serialize(_items, JsonOpts));
        }
        catch { }
    }
}
