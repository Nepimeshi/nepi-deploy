namespace NepiDeploy.Core.Models;

public sealed class DownloadedPackageRecord
{
    public string RecordId { get; set; } = Guid.NewGuid().ToString("N");
    public string PackageId { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public PackageCategory Category { get; set; }
    public PackageType PackageType { get; set; }
    public string Version { get; set; } = string.Empty;
    public string VariantId { get; set; } = "default";
    public ArchitectureType Architecture { get; set; } = ArchitectureType.X64;
    public string Language { get; set; } = "en-US";
    public string? Edition { get; set; }

    /// <summary>Always stored relative to the portable root so drive-letter changes never break links.</summary>
    public string RelativePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string? Sha256 { get; set; }
    public bool Sha256MatchedAuthoritative { get; set; }
    public SignatureStatus SignatureStatus { get; set; } = SignatureStatus.NotChecked;
    public string? SignerSubject { get; set; }
    public string? SourceUrl { get; set; }
    public bool IsImportedLocally { get; set; }
    public bool IsDirectoryPackage { get; set; }
    public DateTimeOffset DownloadedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ReleaseDate { get; set; }
    public string? Changelog { get; set; }
}

public sealed class AppSettings
{
    public OperatingMode Mode { get; set; } = OperatingMode.PrepareAndDownload;
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public ArchitectureType DefaultArchitecture { get; set; } = ArchitectureType.X64;
    public string DefaultLanguage { get; set; } = "en-US";
    public PerformanceProfile PerformanceProfile { get; set; } = PerformanceProfile.Auto;
    public int MaxConcurrentDownloads { get; set; } = 2;
    public bool VerifySha256WhenAvailable { get; set; } = true;
    public bool VerifyAuthenticodeSignatures { get; set; } = true;
    public bool WarnOnCommercialLicenseRestrictions { get; set; } = true;
    public bool AutoCheckCatalogUpdatesInOnlineMode { get; set; } = false;
    public bool PortableModeEnabled { get; set; } = true;
    /// <summary>Optional external package library root (blank = portable root relative to executable).</summary>
    public string? CustomExternalPackageRoot { get; set; }
    public long MinimumFreeSpaceMbWarning { get; set; } = 1024;
    public bool CreateRestorePointBeforeDriverInstall { get; set; } = true;
}

public sealed class StorageHealthSnapshot
{
    public string BaseDirectory { get; set; } = string.Empty;
    public string DriveRoot { get; set; } = string.Empty;
    public string DriveVolumeLabel { get; set; } = string.Empty;
    public string DriveTypeName { get; set; } = string.Empty;
    public bool IsDriveAvailable { get; set; }
    public bool IsRemovableOrExternal { get; set; }
    public long TotalDriveBytes { get; set; }
    public long AvailableFreeBytes { get; set; }
    public long PackagesOccupiedBytes { get; set; }
    public long TempOccupiedBytes { get; set; }
    public long CacheOccupiedBytes { get; set; }
    public long LogsAndReportsBytes { get; set; }
    public bool IsLowSpace { get; set; }
    public DateTimeOffset CheckedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
