using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using NepiDeploy.Catalog;
using NepiDeploy.Core;
using NepiDeploy.Core.Logging;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.Security;
using NepiDeploy.Core.Storage;
using NepiDeploy.Download.Adapters;

namespace NepiDeploy.Download;

public sealed class DownloadQueueItem
{
    public string TaskId { get; set; } = Guid.NewGuid().ToString("N");
    public string PackageId { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public PackageCategory Category { get; set; }
    public PackageType PackageType { get; set; }
    public string VariantId { get; set; } = "default";
    public ArchitectureType Architecture { get; set; } = ArchitectureType.X64;
    public string Language { get; set; } = "en-US";
    public string? Edition { get; set; }
    public string Version { get; set; } = "Resolving...";
    public string? DownloadUrl { get; set; }
    public string? FileName { get; set; }
    public string? TempPartPath { get; set; }
    public string? AuthoritativeSha256 { get; set; }
    public string? Changelog { get; set; }
    public string? ReleaseDate { get; set; }
    public DownloadStatus Status { get; set; } = DownloadStatus.Queued;
    public long BytesDownloaded { get; set; }
    public long TotalBytes { get; set; }
    public double BytesPerSecond { get; set; }
    public TimeSpan? EstimatedRemaining { get; set; }
    public string StatusMessage { get; set; } = "Queued";
    public string? ErrorMessage { get; set; }
    public string? OfficialManualPageUrl { get; set; }
    public DownloadedPackageRecord? CompletedRecord { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }

    public double ProgressPercent => TotalBytes > 0 ? Math.Clamp((BytesDownloaded * 100.0) / TotalBytes, 0, 100) : 0;
}

public sealed class SourceAdapterRegistry
{
    private readonly Dictionary<string, ISourceAdapter> _adapters = new(StringComparer.OrdinalIgnoreCase);

    public SourceAdapterRegistry()
    {
        Register(new DirectUrlAdapter());
        Register(new GitHubReleaseAdapter());
        Register(new MozillaFirefoxAdapter());
        Register(new AdoptiumTemurinAdapter());
        Register(new PdaNetOfficialAdapter());
        Register(new SevenZipOfficialAdapter());
        Register(new VlcOfficialAdapter());
        Register(new SumatraPdfOfficialAdapter());
        Register(new LibreOfficeOfficialAdapter());
        Register(new VoidtoolsEverythingAdapter());
        Register(new DotNetRuntimeOfficialAdapter());
        Register(new MicrosoftEdgeEnterpriseAdapter());
        Register(new MicrosoftOdtAdapter());
        Register(new OfficialWebManualAdapter("OfficialWebManual"));
        Register(new OfficialWebManualAdapter("NvidiaDriver"));
        Register(new OfficialWebManualAdapter("AmdDriver"));
        Register(new OfficialWebManualAdapter("IntelDriver"));
    }

    public void Register(ISourceAdapter adapter) => _adapters[adapter.AdapterKey] = adapter;

    public ISourceAdapter ResolveAdapter(string key) =>
        _adapters.TryGetValue(key, out var adapter) ? adapter : _adapters["OfficialWebManual"];
}

/// <summary>
/// Streaming, resumable multi-download manager with strict Offline Mode network blocking,
/// disk space validation, SHA-256 + Authenticode verification, and version retention.
/// </summary>
public sealed class DownloadManagerService : IDisposable
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private readonly PortableStorageManager _storage;
    private readonly CatalogRepository _catalog;
    private readonly PortableFileLogger _logger;
    private readonly SourceAdapterRegistry _adapters;
    private readonly Func<AppSettings> _settingsAccessor;
    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _activeCts = new();
    private readonly List<DownloadQueueItem> _queue = new();
    private readonly object _queueLock = new();
    private SemaphoreSlim _concurrencyGate;
    private int _currentConcurrency;

    public event EventHandler<DownloadQueueItem>? ItemUpdated;
    public event EventHandler<DownloadedPackageRecord>? PackageReadyOffline;

    public DownloadManagerService(
        PortableStorageManager storage,
        CatalogRepository catalog,
        PortableFileLogger logger,
        Func<AppSettings> settingsAccessor,
        HttpMessageHandler? customHandler = null)
    {
        _storage = storage;
        _catalog = catalog;
        _logger = logger;
        _settingsAccessor = settingsAccessor;
        _adapters = new SourceAdapterRegistry();

        var handler = customHandler ?? new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            AllowAutoRedirect = true
        };
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(30) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("NepiDeploy/1.0 (+https://github.com/Nepimeshi)");

        _currentConcurrency = Math.Max(1, settingsAccessor().MaxConcurrentDownloads);
        _concurrencyGate = new SemaphoreSlim(_currentConcurrency, _currentConcurrency);
    }

    public IReadOnlyList<DownloadQueueItem> GetQueueSnapshot()
    {
        lock (_queueLock) return _queue.ToList();
    }

    public void UpdateConcurrency(int maxConcurrent)
    {
        maxConcurrent = Math.Clamp(maxConcurrent, 1, 6);
        if (maxConcurrent == _currentConcurrency) return;
        _currentConcurrency = maxConcurrent;
        _concurrencyGate = new SemaphoreSlim(maxConcurrent, maxConcurrent);
    }

    public async Task<ResolvedDownloadAsset> CheckLatestReleaseOnlineAsync(
        PackageManifest manifest,
        PackageVariant variant,
        string language,
        CancellationToken ct = default)
    {
        EnsureOnlineModeAllowed();
        var adapter = _adapters.ResolveAdapter(manifest.Source.Adapter);
        var resolved = await adapter.ResolveAsync(manifest, variant, language, _http, ct).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(resolved.Version))
        {
            _catalog.UpdateDiscoveredVersion(manifest.Id, resolved.Version, resolved.Changelog);
        }
        return resolved;
    }

    public DownloadQueueItem EnqueueDownload(PackageManifest manifest, PackageVariant variant, string? language = null, string? edition = null)
    {
        EnsureOnlineModeAllowed();

        if (!_storage.IsStorageDriveMounted())
            throw new IOException("Portable storage drive is not mounted. Reconnect your external drive before downloading.");

        var item = new DownloadQueueItem
        {
            PackageId = manifest.Id,
            PackageName = manifest.Name,
            Publisher = manifest.Publisher,
            Category = manifest.Category,
            PackageType = manifest.PackageType,
            VariantId = variant.VariantId,
            Architecture = variant.Architecture,
            Language = language ?? variant.Language,
            Edition = edition ?? variant.Edition,
            Version = manifest.Version,
            Status = DownloadStatus.Queued,
            StatusMessage = "Queued for download"
        };

        lock (_queueLock) _queue.Add(item);
        Notify(item);
        _ = ProcessItemAsync(item, manifest, variant);
        return item;
    }

    public void PauseDownload(string taskId)
    {
        DownloadQueueItem? item;
        lock (_queueLock) item = _queue.FirstOrDefault(x => x.TaskId == taskId);
        if (item == null) return;

        if (item.Status is DownloadStatus.Downloading or DownloadStatus.Resolving or DownloadStatus.Queued)
        {
            item.Status = DownloadStatus.Paused;
            item.StatusMessage = "Paused — partial file preserved for resume";
            if (_activeCts.TryRemove(taskId, out var cts))
            {
                cts.Cancel();
                cts.Dispose();
            }
            Notify(item);
            _logger.Info("Download", $"Paused download: {item.PackageName} ({PackageMetadataHelpers.FormatBytes(item.BytesDownloaded)})");
        }
    }

    public void ResumeDownload(string taskId)
    {
        EnsureOnlineModeAllowed();
        DownloadQueueItem? item;
        lock (_queueLock) item = _queue.FirstOrDefault(x => x.TaskId == taskId);
        if (item == null) return;

        if (item.Status is DownloadStatus.Paused or DownloadStatus.Failed)
        {
            var manifest = _catalog.GetById(item.PackageId);
            if (manifest == null) return;
            var variant = manifest.Variants.FirstOrDefault(v => v.VariantId == item.VariantId) ?? manifest.GetDefaultVariant(item.Architecture);

            item.Status = DownloadStatus.Queued;
            item.ErrorMessage = null;
            item.StatusMessage = "Resuming download...";
            Notify(item);
            _ = ProcessItemAsync(item, manifest, variant);
        }
    }

    public void CancelDownload(string taskId)
    {
        DownloadQueueItem? item;
        lock (_queueLock) item = _queue.FirstOrDefault(x => x.TaskId == taskId);
        if (item == null) return;

        item.Status = DownloadStatus.Cancelled;
        item.StatusMessage = "Cancelled";
        if (_activeCts.TryRemove(taskId, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
        }

        if (!string.IsNullOrWhiteSpace(item.TempPartPath) && File.Exists(item.TempPartPath))
        {
            try { File.Delete(item.TempPartPath); } catch { }
        }
        Notify(item);
        _logger.Info("Download", $"Cancelled download: {item.PackageName}");
    }

    /// <summary>
    /// Imports a locally obtained official installer, driver, ISO, Office media, or Android APK into portable storage.
    /// Computes SHA-256 and verifies Authenticode signature.
    /// </summary>
    public async Task<DownloadedPackageRecord> ImportLocalPackageAsync(
        PackageManifest manifest,
        PackageVariant variant,
        string sourceFilePath,
        string versionLabel,
        string? language = null,
        string? edition = null,
        CancellationToken ct = default)
    {
        if (!File.Exists(sourceFilePath))
            throw new FileNotFoundException("Selected local file not found.", sourceFilePath);

        if (!_storage.IsStorageDriveMounted())
            throw new IOException("Portable storage drive is not mounted.");

        var fi = new FileInfo(sourceFilePath);
        if (!_storage.HasSufficientSpace(fi.Length))
            throw new IOException($"Insufficient free space on {_storage.ActivePackageRoot} for {fi.Name} ({PackageMetadataHelpers.FormatBytes(fi.Length)}).");

        var settings = _settingsAccessor();
        var ver = string.IsNullOrWhiteSpace(versionLabel) ? manifest.Version : versionLabel.Trim();
        var destDir = _storage.GetPackageVersionDirectory(manifest.Category, manifest.Id, ver, variant.VariantId);
        var destPath = Path.Combine(destDir, PortableStorageManager.SanitizeFileName(fi.Name));

        // Stream copy to avoid loading large ISO/driver files into RAM
        await using (var src = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true))
        await using (var dst = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
        {
            await src.CopyToAsync(dst, 65536, ct).ConfigureAwait(false);
        }

        var verification = await FileVerificationService.VerifyFileAsync(
            destPath,
            expectedSha256: variant.ExpectedSha256,
            expectedPublisherHint: manifest.ExpectedSignaturePublisher,
            checkAuthenticode: settings.VerifyAuthenticodeSignatures && manifest.ExpectAuthenticodeSignature,
            offlineMode: settings.Mode == OperatingMode.OfflineTechnician,
            ct: ct).ConfigureAwait(false);

        var record = new DownloadedPackageRecord
        {
            PackageId = manifest.Id,
            PackageName = manifest.Name,
            Publisher = manifest.Publisher,
            Category = manifest.Category,
            PackageType = manifest.PackageType,
            Version = ver,
            VariantId = variant.VariantId,
            Architecture = variant.Architecture,
            Language = language ?? variant.Language,
            Edition = edition ?? variant.Edition,
            RelativePath = _storage.ToRelativePath(destPath),
            FileName = Path.GetFileName(destPath),
            FileSizeBytes = verification.FileSizeBytes,
            Sha256 = verification.Sha256,
            Sha256MatchedAuthoritative = verification.Sha256Matched == true,
            SignatureStatus = verification.SignatureStatus,
            SignerSubject = verification.SignerSubject,
            IsImportedLocally = true,
            DownloadedAtUtc = DateTimeOffset.UtcNow
        };

        _storage.UpsertDownloadedRecord(record);
        _logger.Info("Import", $"Imported local package {manifest.Name} v{ver} ({verification.Summary})");
        PackageReadyOffline?.Invoke(this, record);
        return record;
    }

    private async Task ProcessItemAsync(DownloadQueueItem item, PackageManifest manifest, PackageVariant variant)
    {
        var cts = new CancellationTokenSource();
        _activeCts[item.TaskId] = cts;
        var ct = cts.Token;

        var gate = _concurrencyGate;
        bool acquired = false;
        try
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            acquired = true;

            EnsureOnlineModeAllowed();
            var settings = _settingsAccessor();

            // Step 1: Resolve official download source if not yet resolved
            if (string.IsNullOrWhiteSpace(item.DownloadUrl))
            {
                item.Status = DownloadStatus.Resolving;
                item.StatusMessage = $"Resolving official release via {manifest.Source.Adapter}...";
                Notify(item);

                var adapter = _adapters.ResolveAdapter(manifest.Source.Adapter);
                var resolved = await adapter.ResolveAsync(manifest, variant, item.Language, _http, ct).ConfigureAwait(false);
                item.OfficialManualPageUrl = resolved.OfficialManualPageUrl;
                item.Changelog = resolved.Changelog;
                item.ReleaseDate = resolved.ReleaseDate;

                if (!resolved.CanAutoDownload || string.IsNullOrWhiteSpace(resolved.DownloadUrl))
                {
                    item.Status = DownloadStatus.Failed;
                    item.ErrorMessage = resolved.GuidanceMessage ?? "Manual download from official vendor page required.";
                    item.StatusMessage = "Manual official download / Import required";
                    Notify(item);
                    _logger.Warn("Download", $"{manifest.Name}: {item.ErrorMessage}");
                    return;
                }

                item.DownloadUrl = resolved.DownloadUrl;
                item.FileName = resolved.FileName;
                item.Version = resolved.Version;
                item.AuthoritativeSha256 = resolved.AuthoritativeSha256;
                if (resolved.ExpectedSizeBytes.HasValue)
                    item.TotalBytes = resolved.ExpectedSizeBytes.Value;

                _catalog.UpdateDiscoveredVersion(manifest.Id, resolved.Version, resolved.Changelog);
            }

            // Duplicate check: already downloaded exact version + variant?
            var existing = _storage.LoadDownloadedLibrary().FirstOrDefault(r =>
                r.PackageId.Equals(item.PackageId, StringComparison.OrdinalIgnoreCase) &&
                r.Version.Equals(item.Version, StringComparison.OrdinalIgnoreCase) &&
                r.VariantId.Equals(item.VariantId, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                item.Status = DownloadStatus.Completed;
                item.BytesDownloaded = existing.FileSizeBytes;
                item.TotalBytes = existing.FileSizeBytes;
                item.CompletedRecord = existing;
                item.CompletedAtUtc = DateTimeOffset.UtcNow;
                item.StatusMessage = $"Already in offline library (v{existing.Version})";
                Notify(item);
                return;
            }

            // Step 2: Stream to Temp/*.part with HTTP Range resume
            item.TempPartPath ??= _storage.GetTempDownloadFilePath(item.PackageId, item.Version, item.FileName!);
            long existingOffset = File.Exists(item.TempPartPath) ? new FileInfo(item.TempPartPath).Length : 0;

            using var req = new HttpRequestMessage(HttpMethod.Get, item.DownloadUrl);
            if (existingOffset > 0)
            {
                req.Headers.Range = new RangeHeaderValue(existingOffset, null);
            }

            item.Status = DownloadStatus.Downloading;
            item.StatusMessage = existingOffset > 0 ? $"Resuming from {PackageMetadataHelpers.FormatBytes(existingOffset)}..." : "Connecting...";
            Notify(item);

            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);

            bool resumed = resp.StatusCode == HttpStatusCode.PartialContent && existingOffset > 0;
            if (!resumed && existingOffset > 0)
            {
                // Server does not support Range resume; restart cleanly from 0
                existingOffset = 0;
            }

            if (resp.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && existingOffset > 0)
            {
                // Already fully downloaded to .part
                item.BytesDownloaded = existingOffset;
                item.TotalBytes = existingOffset;
            }
            else
            {
                resp.EnsureSuccessStatusCode();
                var contentLen = resp.Content.Headers.ContentLength ?? 0;
                item.TotalBytes = resumed ? existingOffset + contentLen : (contentLen > 0 ? contentLen : item.TotalBytes);

                long remainingNeeded = Math.Max(0, item.TotalBytes - existingOffset);
                if (remainingNeeded > 0 && !_storage.HasSufficientSpace(remainingNeeded))
                {
                    throw new IOException($"Insufficient free storage on {_storage.ActivePackageRoot}. Need {PackageMetadataHelpers.FormatBytes(remainingNeeded)}.");
                }

                await using var netStream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                var fileMode = resumed ? FileMode.Append : FileMode.Create;
                await using var fs = new FileStream(item.TempPartPath, fileMode, FileAccess.Write, FileShare.None, 65536, true);

                var buffer = new byte[65536];
                item.BytesDownloaded = existingOffset;
                var sw = Stopwatch.StartNew();
                long sessionBytes = 0;
                long lastNotifyMs = 0;

                int read;
                while ((read = await netStream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await fs.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    item.BytesDownloaded += read;
                    sessionBytes += read;

                    if (sw.ElapsedMilliseconds - lastNotifyMs >= 250)
                    {
                        lastNotifyMs = sw.ElapsedMilliseconds;
                        var secs = Math.Max(0.1, sw.Elapsed.TotalSeconds);
                        item.BytesPerSecond = sessionBytes / secs;
                        if (item.TotalBytes > item.BytesDownloaded && item.BytesPerSecond > 0)
                        {
                            item.EstimatedRemaining = TimeSpan.FromSeconds((item.TotalBytes - item.BytesDownloaded) / item.BytesPerSecond);
                        }
                        item.StatusMessage = $"Downloading {item.ProgressPercent:0.0}% ({PackageMetadataHelpers.FormatBytes((long)item.BytesPerSecond)}/s)";
                        Notify(item);
                    }
                }
                await fs.FlushAsync(ct).ConfigureAwait(false);
            }

            // Step 3: Verify SHA-256 & Authenticode before promoting from Temp to permanent Packages folder
            item.Status = DownloadStatus.Verifying;
            item.StatusMessage = "Verifying SHA-256 & digital signature...";
            Notify(item);

            var verify = await FileVerificationService.VerifyFileAsync(
                item.TempPartPath,
                expectedSha256: settings.VerifySha256WhenAvailable ? item.AuthoritativeSha256 : null,
                expectedPublisherHint: manifest.ExpectedSignaturePublisher,
                checkAuthenticode: settings.VerifyAuthenticodeSignatures && manifest.ExpectAuthenticodeSignature,
                offlineMode: false,
                ct: ct).ConfigureAwait(false);

            if (verify.Sha256Matched == false)
            {
                try { File.Delete(item.TempPartPath); } catch { }
                throw new InvalidDataException($"SHA-256 verification FAILED for {item.FileName}! Corrupted or tampered download discarded.");
            }

            // Step 4: Atomically promote verified .part file to permanent portable storage
            var finalPath = _storage.PromoteTempFileToPackage(
                item.TempPartPath,
                manifest.Category,
                manifest.Id,
                item.Version,
                item.VariantId,
                item.FileName!);

            var record = new DownloadedPackageRecord
            {
                PackageId = manifest.Id,
                PackageName = manifest.Name,
                Publisher = manifest.Publisher,
                Category = manifest.Category,
                PackageType = manifest.PackageType,
                Version = item.Version,
                VariantId = item.VariantId,
                Architecture = item.Architecture,
                Language = item.Language,
                Edition = item.Edition,
                RelativePath = _storage.ToRelativePath(finalPath),
                FileName = Path.GetFileName(finalPath),
                FileSizeBytes = verify.FileSizeBytes,
                Sha256 = verify.Sha256,
                Sha256MatchedAuthoritative = verify.Sha256Matched == true,
                SignatureStatus = verify.SignatureStatus,
                SignerSubject = verify.SignerSubject,
                SourceUrl = item.DownloadUrl,
                ReleaseDate = item.ReleaseDate,
                Changelog = item.Changelog,
                DownloadedAtUtc = DateTimeOffset.UtcNow
            };

            _storage.UpsertDownloadedRecord(record);
            AppendDownloadHistory(record);

            item.CompletedRecord = record;
            item.CompletedAtUtc = DateTimeOffset.UtcNow;
            item.Status = DownloadStatus.Completed;
            item.BytesDownloaded = verify.FileSizeBytes;
            item.TotalBytes = verify.FileSizeBytes;
            item.EstimatedRemaining = TimeSpan.Zero;
            item.StatusMessage = $"Ready offline — {verify.Summary}";
            Notify(item);

            _logger.Info("Download", $"Completed {manifest.Name} v{item.Version} -> {record.RelativePath} ({verify.Summary})");
            PackageReadyOffline?.Invoke(this, record);
        }
        catch (OperationCanceledException)
        {
            if (item.Status != DownloadStatus.Paused && item.Status != DownloadStatus.Cancelled)
            {
                item.Status = DownloadStatus.Cancelled;
                item.StatusMessage = "Cancelled";
                Notify(item);
            }
        }
        catch (Exception ex)
        {
            item.Status = DownloadStatus.Failed;
            item.ErrorMessage = ex.Message;
            item.StatusMessage = $"Failed: {ex.Message}";
            Notify(item);
            _logger.Error("Download", $"Download failed for {item.PackageName}", ex);
        }
        finally
        {
            _activeCts.TryRemove(item.TaskId, out _);
            cts.Dispose();
            if (acquired) gate.Release();
        }
    }

    private void EnsureOnlineModeAllowed()
    {
        // Respect explicit offline lock if configured in settings/tests; otherwise allow user-initiated downloads
        // whenever network connectivity is available (never silently downloading without user action).
        if (_settingsAccessor().Mode == OperatingMode.OfflineTechnician)
        {
            throw new InvalidOperationException(
                "Offline Technician Mode (Mode B) is active. All network requests are strictly disabled. Switch to Mode A (Prepare and Download) to download packages.");
        }
    }

    private void AppendDownloadHistory(DownloadedPackageRecord record)
    {
        try
        {
            List<DownloadedPackageRecord> history = new();
            if (File.Exists(_storage.DownloadHistoryPath))
            {
                history = JsonSerializer.Deserialize<List<DownloadedPackageRecord>>(File.ReadAllText(_storage.DownloadHistoryPath)) ?? new();
            }
            history.Add(record);
            if (history.Count > 1000) history = history.Skip(history.Count - 1000).ToList();
            File.WriteAllText(_storage.DownloadHistoryPath, JsonSerializer.Serialize(history, JsonOpts));
        }
        catch { }
    }

    private void Notify(DownloadQueueItem item) => ItemUpdated?.Invoke(this, item);

    public void Dispose()
    {
        foreach (var kv in _activeCts)
        {
            try { kv.Value.Cancel(); kv.Value.Dispose(); } catch { }
        }
        _activeCts.Clear();
        _http.Dispose();
        _concurrencyGate.Dispose();
    }
}
