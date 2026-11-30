using System.Text.Json.Serialization;

namespace NepiDeploy.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OperatingMode
{
    /// <summary>Mode A — Prepare and Download (internet permitted).</summary>
    PrepareAndDownload,
    /// <summary>Mode B — Offline Technician Mode (strictly zero network requests).</summary>
    OfflineTechnician
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PackageCategory
{
    Office,
    Browsers,
    PDF,
    Utilities,
    DownloadManagers,
    Runtimes,
    HardwareMonitoring,
    Benchmarks,
    GPUDrivers,
    GPUTuning,
    Network,
    ISO,
    TechnicianTools,
    PhoneConnectivity,
    Nepi
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PackageType
{
    ExeInstaller,
    MsiInstaller,
    MsixPackage,
    PortableZip,
    PortableExe,
    OfficeDeploymentTool,
    GraphicsDriver,
    BootableIso,
    AndroidApk,
    DiagnosticBenchmark
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PackageAction
{
    Install,
    ExtractAndLaunch,
    Launch,
    DetectAndInstallDriver,
    DeployOfficeOffline,
    MountOrWriteIso,
    TransferOrInstructionsApk,
    LaunchBenchmarkManually
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LicenseClassification
{
    FreeForCommercialUse,
    PersonalUseOnly,
    PaidCommercialLicenseRequired,
    FreeWithRestrictions,
    NonCommercialOnly,
    LicenseNotVerified
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ArchitectureType
{
    X64,
    X86,
    Arm64,
    Any,
    Android
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DownloadStatus
{
    Queued,
    Resolving,
    Downloading,
    Paused,
    Verifying,
    Completed,
    Failed,
    Cancelled
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum InstallStatus
{
    Pending,
    Running,
    Verifying,
    InstalledAndVerified,
    InstalledVerificationInconclusive,
    AlreadyInstalled,
    Failed,
    Skipped,
    RebootRequired,
    ActivationRequired,
    ManualActionRequired,
    Cancelled
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SignatureStatus
{
    NotChecked,
    ValidSigned,
    ValidSignedPublisherMismatch,
    Unsigned,
    InvalidOrTampered,
    NotApplicable
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PerformanceProfile
{
    Auto,
    LowMemory,
    Balanced,
    Performance
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum GpuVendor
{
    Unknown,
    NVIDIA,
    AMD,
    Intel
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AppTheme
{
    Dark,
    Light
}

public static class PackageMetadataHelpers
{
    public static string CategoryFolderName(PackageCategory category) => category switch
    {
        PackageCategory.Office => "Office",
        PackageCategory.Browsers => "Browsers",
        PackageCategory.PDF => "PDF",
        PackageCategory.Utilities => "Utilities",
        PackageCategory.DownloadManagers => "DownloadManagers",
        PackageCategory.Runtimes => "Runtimes",
        PackageCategory.HardwareMonitoring => "HardwareMonitoring",
        PackageCategory.Benchmarks => "Benchmarks",
        PackageCategory.GPUDrivers => "GPUDrivers",
        PackageCategory.GPUTuning => "GPUTuning",
        PackageCategory.Network => "Network",
        PackageCategory.ISO => "ISO",
        PackageCategory.TechnicianTools => "TechnicianTools",
        PackageCategory.PhoneConnectivity => "PhoneConnectivity",
        PackageCategory.Nepi => "Nepi",
        _ => "Utilities"
    };

    public static string CategoryDisplayName(PackageCategory category) => category switch
    {
        PackageCategory.Office => "Office & Productivity",
        PackageCategory.Browsers => "Browsers",
        PackageCategory.PDF => "PDF & Documents",
        PackageCategory.Utilities => "Essential Utilities",
        PackageCategory.DownloadManagers => "Download Managers",
        PackageCategory.Runtimes => "Windows Runtimes",
        PackageCategory.HardwareMonitoring => "Hardware Monitoring",
        PackageCategory.Benchmarks => "Benchmarks & Stress Tests",
        PackageCategory.GPUDrivers => "Graphics Drivers",
        PackageCategory.GPUTuning => "GPU Tuning & Cleanup",
        PackageCategory.Network => "Network Diagnostics",
        PackageCategory.ISO => "ISO & Bootable Media",
        PackageCategory.TechnicianTools => "Technician Tools",
        PackageCategory.PhoneConnectivity => "Phone Connectivity & Tethering",
        PackageCategory.Nepi => "Nepi Applications",
        _ => category.ToString()
    };

    public static PackageAction PrimaryActionForType(PackageType type) => type switch
    {
        PackageType.ExeInstaller => PackageAction.Install,
        PackageType.MsiInstaller => PackageAction.Install,
        PackageType.MsixPackage => PackageAction.Install,
        PackageType.PortableZip => PackageAction.ExtractAndLaunch,
        PackageType.PortableExe => PackageAction.Launch,
        PackageType.OfficeDeploymentTool => PackageAction.DeployOfficeOffline,
        PackageType.GraphicsDriver => PackageAction.DetectAndInstallDriver,
        PackageType.BootableIso => PackageAction.MountOrWriteIso,
        PackageType.AndroidApk => PackageAction.TransferOrInstructionsApk,
        PackageType.DiagnosticBenchmark => PackageAction.LaunchBenchmarkManually,
        _ => PackageAction.Install
    };

    public static string ActionButtonLabel(PackageType type) => type switch
    {
        PackageType.ExeInstaller => "Install",
        PackageType.MsiInstaller => "Install",
        PackageType.MsixPackage => "Install Package",
        PackageType.PortableZip => "Extract & Launch",
        PackageType.PortableExe => "Launch Portable",
        PackageType.OfficeDeploymentTool => "Deploy Office Offline",
        PackageType.GraphicsDriver => "Check & Install Driver",
        PackageType.BootableIso => "Mount / Write USB",
        PackageType.AndroidApk => "Setup Guide / Copy APK",
        PackageType.DiagnosticBenchmark => "Launch Benchmark",
        _ => "Run"
    };

    public static string LicenseBadgeText(LicenseClassification classification) => classification switch
    {
        LicenseClassification.FreeForCommercialUse => "Free for Commercial Use",
        LicenseClassification.PersonalUseOnly => "Personal Use Only",
        LicenseClassification.PaidCommercialLicenseRequired => "Paid Commercial License Required",
        LicenseClassification.FreeWithRestrictions => "Free with Restrictions",
        LicenseClassification.NonCommercialOnly => "Non-Commercial Only",
        _ => "License Not Verified"
    };

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0) return "Unknown";
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }
}
