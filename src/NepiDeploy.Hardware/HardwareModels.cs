using NepiDeploy.Core;

namespace NepiDeploy.Hardware;

public sealed class CpuInfo
{
    public string Manufacturer { get; set; } = "Unable to detect";
    public string Model { get; set; } = "Unable to detect";
    public int Cores { get; set; }
    public int Threads { get; set; }
    public string Architecture { get; set; } = Environment.Is64BitOperatingSystem ? "x64" : "x86";
    public uint MaxClockMhz { get; set; }
    public uint CurrentClockMhz { get; set; }
    public string DataSource { get; set; } = "Windows WMI (Win32_Processor)";
}

public sealed class GpuInfo
{
    public GpuVendor Vendor { get; set; } = GpuVendor.Unknown;
    public string Manufacturer { get; set; } = "Unknown";
    public string Model { get; set; } = "Unknown";
    public long VramBytes { get; set; }
    public string DriverVersion { get; set; } = "Unable to detect";
    public string DriverDate { get; set; } = "Unable to detect";
    public string HardwareId { get; set; } = "Unable to detect";
    public string VideoProcessor { get; set; } = string.Empty;
    public string DataSource { get; set; } = "Windows WMI (Win32_VideoController)";
}

public sealed class RamModuleInfo
{
    public string Slot { get; set; } = string.Empty;
    public long CapacityBytes { get; set; }
    public uint SpeedMhz { get; set; }
    public string MemoryType { get; set; } = "Unknown";
    public string Manufacturer { get; set; } = "Unknown";
    public string PartNumber { get; set; } = string.Empty;
}

public sealed class RamInfo
{
    public long TotalPhysicalBytes { get; set; }
    public long AvailablePhysicalBytes { get; set; }
    public string PrimaryMemoryType { get; set; } = "Unable to detect";
    public List<RamModuleInfo> Modules { get; set; } = new();
    public string DataSource { get; set; } = "Windows Win32 API & WMI (Win32_PhysicalMemory)";
}

public sealed class MotherboardInfo
{
    public string Manufacturer { get; set; } = "Unable to detect";
    public string Model { get; set; } = "Unable to detect";
    public string BiosManufacturer { get; set; } = "Unable to detect";
    public string BiosVersion { get; set; } = "Unable to detect";
    public string BiosReleaseDate { get; set; } = "Unable to detect";
    public string DataSource { get; set; } = "Windows WMI (Win32_BaseBoard / Win32_BIOS)";
}

public sealed class StorageDriveInfo
{
    public string Model { get; set; } = "Unknown";
    public long CapacityBytes { get; set; }
    public string InterfaceType { get; set; } = "Unknown";
    public string DriveType { get; set; } = "Unable to detect";
    public string HealthStatus { get; set; } = "Not detected";
    public string SmartSummary { get; set; } = "SMART unavailable (requires elevation or CrystalDiskInfo)";
    public int? TemperatureCelsius { get; set; }
    public string DataSource { get; set; } = "Windows WMI (Win32_DiskDrive / MSFT_PhysicalDisk)";
}

public sealed class OsInfo
{
    public string Edition { get; set; } = "Unable to detect";
    public string Version { get; set; } = Environment.OSVersion.Version.ToString();
    public string BuildNumber { get; set; } = "Unable to detect";
    public string Architecture { get; set; } = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString();
    public string ComputerName { get; set; } = Environment.MachineName;
    public string ActivationStatus { get; set; } = "Unable to detect";
    public string DataSource { get; set; } = "Windows WMI (Win32_OperatingSystem / SoftwareLicensingProduct)";
}

public sealed class HardwareSnapshot
{
    public DateTimeOffset CollectedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public CpuInfo Cpu { get; set; } = new();
    public List<GpuInfo> Gpus { get; set; } = new();
    public RamInfo Ram { get; set; } = new();
    public MotherboardInfo Motherboard { get; set; } = new();
    public List<StorageDriveInfo> StorageDrives { get; set; } = new();
    public OsInfo Os { get; set; } = new();
    public List<string> UndetectableItems { get; set; } = new();
    public List<string> ExternalToolNotes { get; set; } = new();
    public string DiagnosticDisclaimer { get; set; } =
        "Notice: Hardware identification collected from Windows does not by itself diagnose a faulty component. " +
        "Use dedicated diagnostic tools (HWiNFO64, CrystalDiskInfo, Memtest86+, controlled stress tests) for fault verification.";
}

public sealed class DriverCompatibilityAssessment
{
    public bool IsCompatible { get; set; }
    public string Summary { get; set; } = string.Empty;
    public GpuInfo? MatchedGpu { get; set; }
    public List<string> Warnings { get; set; } = new();
    public List<string> BlockingReasons { get; set; } = new();
}
