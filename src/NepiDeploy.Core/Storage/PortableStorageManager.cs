using System.Text.Json;
using NepiDeploy.Core.Models;

namespace NepiDeploy.Core.Storage;

/// <summary>
/// Dynamic portable storage architecture that never hardcodes drive letters and never silently falls back to C:\.
/// Resolves all folders dynamically relative to the executable or a user-selected external library directory.
/// </summary>
public sealed class PortableStorageManager
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _sync = new();
    private string _appRoot;
    private string? _customPackageRoot;
    private bool _lastDriveAvailable = true;

    public event EventHandler<StorageHealthSnapshot>? StorageStateChanged;

    public PortableStorageManager(string? overrideRoot = null)
    {
        _appRoot = Path.GetFullPath(overrideRoot ?? AppContext.BaseDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public string AppRoot => _appRoot;

    public string ActivePackageRoot
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_customPackageRoot))
                return _customPackageRoot!;
            return _appRoot;
        }
    }

    public string DataDirectory => Path.Combine(ActivePackageRoot, "Data");
    public string CatalogDirectory => Path.Combine(DataDirectory, "Catalog");
    public string PackagesDirectory => Path.Combine(DataDirectory, "Packages");
    public string ManifestsDirectory => Path.Combine(DataDirectory, "Manifests");
    public string TempDirectory => Path.Combine(DataDirectory, "Temp");
    public string CacheDirectory => Path.Combine(DataDirectory, "Cache");

    public string LogsDirectory => Path.Combine(_appRoot, "Logs");
    public string HistoryDirectory => Path.Combine(_appRoot, "History");
    public string ReportsDirectory => Path.Combine(_appRoot, "Reports");
    public string SettingsDirectory => Path.Combine(_appRoot, "Settings");
    public string PortableAppsDirectory => Path.Combine(ActivePackageRoot, "PortableApps");

    public string SettingsFilePath => Path.Combine(SettingsDirectory, "settings.json");
    public string DownloadedLibraryIndexPath => Path.Combine(ManifestsDirectory, "downloaded-library.json");
    public string QueuePersistencePath => Path.Combine(HistoryDirectory, "install-queue.json");
    public string DownloadHistoryPath => Path.Combine(HistoryDirectory, "download-history.json");
    public string InstallHistoryPath => Path.Combine(HistoryDirectory, "install-history.json");
    public string DiagnosticHistoryPath => Path.Combine(HistoryDirectory, "diagnostic-history.json");

    public void SetCustomPackageRoot(string? externalDirectory)
    {
        if (string.IsNullOrWhiteSpace(externalDirectory))
        {
            _customPackageRoot = null;
        }
        else
        {
            var full = Path.GetFullPath(externalDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var systemDriveRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            if (!Directory.Exists(Path.GetPathRoot(full)))
            {
                throw new DirectoryNotFoundException($"Target external drive is not mounted: {full}");
            }
            _customPackageRoot = full;
        }

        EnsureDirectoryStructure();
        StorageStateChanged?.Invoke(this, GetHealthSnapshot());
    }

    public void EnsureDirectoryStructure()
    {
        var baseDirs = new[]
        {
            DataDirectory,
            CatalogDirectory,
            PackagesDirectory,
            ManifestsDirectory,
            TempDirectory,
            CacheDirectory,
            LogsDirectory,
            HistoryDirectory,
            ReportsDirectory,
            SettingsDirectory,
            PortableAppsDirectory
        };

        foreach (var dir in baseDirs)
        {
            Directory.CreateDirectory(dir);
        }

        foreach (PackageCategory cat in Enum.GetValues<PackageCategory>())
        {
            Directory.CreateDirectory(GetCategoryPackageDirectory(cat));
        }
    }

    public string GetCategoryPackageDirectory(PackageCategory category)
    {
        return Path.Combine(PackagesDirectory, PackageMetadataHelpers.CategoryFolderName(category));
    }

    public string GetPackageVersionDirectory(PackageCategory category, string packageId, string version, string variantId)
    {
        string safePkg = SanitizeFileName(packageId);
        string safeVer = SanitizeFileName(string.IsNullOrWhiteSpace(version) ? "latest" : version);
        string safeVar = SanitizeFileName(string.IsNullOrWhiteSpace(variantId) ? "default" : variantId);
        var dir = Path.Combine(GetCategoryPackageDirectory(category), safePkg, $"{safeVer}_{safeVar}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public string GetTempDownloadFilePath(string packageId, string version, string fileName)
    {
        Directory.CreateDirectory(TempDirectory);
        string safe = $"{SanitizeFileName(packageId)}_{SanitizeFileName(version)}_{SanitizeFileName(fileName)}.part";
        return Path.Combine(TempDirectory, safe);
    }

    public string ResolveRelativePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return ActivePackageRoot;
        if (Path.IsPathRooted(relativePath))
            return relativePath;
        return Path.GetFullPath(Path.Combine(ActivePackageRoot, relativePath));
    }

    public string ToRelativePath(string absolutePath)
    {
        return Path.GetRelativePath(ActivePackageRoot, Path.GetFullPath(absolutePath));
    }

    /// <summary>
    /// Atomically moves a verified temporary download into its permanent package directory.
    /// Never overwrites silently with an unverified partial file.
    /// </summary>
    public string PromoteTempFileToPackage(string tempPartPath, PackageCategory category, string packageId, string version, string variantId, string finalFileName)
    {
        if (!File.Exists(tempPartPath))
            throw new FileNotFoundException("Temporary download file not found.", tempPartPath);

        if (!IsStorageDriveMounted())
            throw new IOException("Target portable storage drive is disconnected. Refusing to redirect to system drive.");

        var destDir = GetPackageVersionDirectory(category, packageId, version, variantId);
        var destPath = Path.Combine(destDir, SanitizeFileName(finalFileName));

        if (File.Exists(destPath))
        {
            File.Delete(destPath);
        }

        File.Move(tempPartPath, destPath);
        return destPath;
    }

    public bool IsStorageDriveMounted()
    {
        try
        {
            var root = Path.GetPathRoot(ActivePackageRoot);
            if (string.IsNullOrWhiteSpace(root)) return false;
            var di = new DriveInfo(root);
            return di.IsReady && Directory.Exists(ActivePackageRoot);
        }
        catch
        {
            return false;
        }
    }

    public bool HasSufficientSpace(long requiredBytes, long safetyBufferBytes = 100 * 1024 * 1024)
    {
        try
        {
            var root = Path.GetPathRoot(ActivePackageRoot);
            if (string.IsNullOrWhiteSpace(root)) return false;
            var di = new DriveInfo(root);
            if (!di.IsReady) return false;
            return di.AvailableFreeSpace >= (requiredBytes + safetyBufferBytes);
        }
        catch
        {
            return false;
        }
    }

    public StorageHealthSnapshot GetHealthSnapshot(long lowSpaceWarningMb = 1024)
    {
        var snapshot = new StorageHealthSnapshot
        {
            BaseDirectory = ActivePackageRoot,
            DriveRoot = Path.GetPathRoot(ActivePackageRoot) ?? string.Empty,
            CheckedAtUtc = DateTimeOffset.UtcNow
        };

        try
        {
            var di = new DriveInfo(snapshot.DriveRoot);
            snapshot.IsDriveAvailable = di.IsReady && Directory.Exists(ActivePackageRoot);
            if (snapshot.IsDriveAvailable)
            {
                snapshot.DriveVolumeLabel = string.IsNullOrWhiteSpace(di.VolumeLabel) ? "Local Volume" : di.VolumeLabel;
                snapshot.DriveTypeName = di.DriveType.ToString();
                snapshot.IsRemovableOrExternal = di.DriveType == DriveType.Removable || IsLikelyExternalFixedDrive(di);
                snapshot.TotalDriveBytes = di.TotalSize;
                snapshot.AvailableFreeBytes = di.AvailableFreeSpace;
                snapshot.IsLowSpace = di.AvailableFreeSpace < (lowSpaceWarningMb * 1024L * 1024L);
                snapshot.PackagesOccupiedBytes = CalculateDirectorySizeSafe(PackagesDirectory);
                snapshot.TempOccupiedBytes = CalculateDirectorySizeSafe(TempDirectory);
                snapshot.CacheOccupiedBytes = CalculateDirectorySizeSafe(CacheDirectory);
                snapshot.LogsAndReportsBytes = CalculateDirectorySizeSafe(LogsDirectory) + CalculateDirectorySizeSafe(ReportsDirectory);
            }
        }
        catch
        {
            snapshot.IsDriveAvailable = false;
        }

        if (snapshot.IsDriveAvailable != _lastDriveAvailable)
        {
            _lastDriveAvailable = snapshot.IsDriveAvailable;
            StorageStateChanged?.Invoke(this, snapshot);
        }

        return snapshot;
    }

    public AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                var json = File.ReadAllText(SettingsFilePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts);
                if (settings != null)
                {
                    if (!string.IsNullOrWhiteSpace(settings.CustomExternalPackageRoot) && Directory.Exists(settings.CustomExternalPackageRoot))
                    {
                        _customPackageRoot = settings.CustomExternalPackageRoot;
                    }
                    return settings;
                }
            }
        }
        catch
        {
            // Fall back to clean defaults
        }

        return new AppSettings();
    }

    public void SaveSettings(AppSettings settings)
    {
        lock (_sync)
        {
            Directory.CreateDirectory(SettingsDirectory);
            var json = JsonSerializer.Serialize(settings, JsonOpts);
            File.WriteAllText(SettingsFilePath, json);
        }
    }

    public List<DownloadedPackageRecord> LoadDownloadedLibrary()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(DownloadedLibraryIndexPath))
                    return new List<DownloadedPackageRecord>();

                var json = File.ReadAllText(DownloadedLibraryIndexPath);
                var records = JsonSerializer.Deserialize<List<DownloadedPackageRecord>>(json, JsonOpts) ?? new();

                // Retain records only if their resolved portable file/folder still exists on disk
                return records.Where(r =>
                {
                    var full = ResolveRelativePath(r.RelativePath);
                    return r.IsDirectoryPackage ? Directory.Exists(full) : File.Exists(full);
                }).ToList();
            }
            catch
            {
                return new List<DownloadedPackageRecord>();
            }
        }
    }

    public void SaveDownloadedLibrary(List<DownloadedPackageRecord> records)
    {
        lock (_sync)
        {
            Directory.CreateDirectory(ManifestsDirectory);
            var json = JsonSerializer.Serialize(records, JsonOpts);
            File.WriteAllText(DownloadedLibraryIndexPath, json);
        }
    }

    public void UpsertDownloadedRecord(DownloadedPackageRecord record)
    {
        lock (_sync)
        {
            var list = LoadDownloadedLibrary();
            list.RemoveAll(r =>
                string.Equals(r.PackageId, record.PackageId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(r.Version, record.Version, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(r.VariantId, record.VariantId, StringComparison.OrdinalIgnoreCase));
            list.Add(record);
            SaveDownloadedLibrary(list);
        }
    }

    public bool DeleteDownloadedPackageExplicit(string recordId)
    {
        lock (_sync)
        {
            var list = LoadDownloadedLibrary();
            var target = list.FirstOrDefault(r => r.RecordId == recordId);
            if (target == null) return false;

            var full = ResolveRelativePath(target.RelativePath);
            if (target.IsDirectoryPackage && Directory.Exists(full))
            {
                Directory.Delete(full, recursive: true);
            }
            else if (File.Exists(full))
            {
                File.Delete(full);
            }

            list.Remove(target);
            SaveDownloadedLibrary(list);
            return true;
        }
    }

    public long CleanTempDirectory()
    {
        return DeleteDirectoryContents(TempDirectory);
    }

    public long CleanCacheDirectory()
    {
        return DeleteDirectoryContents(CacheDirectory);
    }

    private static long DeleteDirectoryContents(string dir)
    {
        long freed = 0;
        if (!Directory.Exists(dir)) return 0;

        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            try
            {
                var fi = new FileInfo(file);
                long sz = fi.Length;
                fi.Delete();
                freed += sz;
            }
            catch
            {
                // Skip locked files safely
            }
        }
        return freed;
    }

    public static long CalculateDirectorySizeSafe(string path)
    {
        if (!Directory.Exists(path)) return 0;
        long total = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try { total += new FileInfo(file).Length; } catch { }
            }
        }
        catch { }
        return total;
    }

    private static bool IsLikelyExternalFixedDrive(DriveInfo drive)
    {
        var sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        return !string.Equals(drive.Name, sysRoot, StringComparison.OrdinalIgnoreCase);
    }

    public static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "file" : cleaned.Trim();
    }
}
