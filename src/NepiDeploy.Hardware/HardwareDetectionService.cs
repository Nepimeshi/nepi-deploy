using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using NepiDeploy.Core;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.SystemInfo;

namespace NepiDeploy.Hardware;

/// <summary>
/// Collects real hardware & OS diagnostics directly from Windows WMI/CIM and Win32 APIs.
/// Explicitly separates Windows-native facts from fields that could not be detected.
/// </summary>
public sealed class HardwareDetectionService
{
    public Task<HardwareSnapshot> CollectAsync(CancellationToken ct = default)
    {
        return Task.Run(() => CollectInternal(ct), ct);
    }

    public HardwareSnapshot CollectInternal(CancellationToken ct = default)
    {
        var snap = new HardwareSnapshot { CollectedAtUtc = DateTimeOffset.UtcNow };
        CollectCpu(snap);
        ct.ThrowIfCancellationRequested();
        CollectGpus(snap);
        ct.ThrowIfCancellationRequested();
        CollectRam(snap);
        ct.ThrowIfCancellationRequested();
        CollectMotherboard(snap);
        ct.ThrowIfCancellationRequested();
        CollectStorage(snap);
        ct.ThrowIfCancellationRequested();
        CollectOs(snap);
        return snap;
    }

    public DriverCompatibilityAssessment AssessDriverCompatibility(
        PackageManifest driverManifest,
        ArchitectureType packageArch,
        HardwareSnapshot hardware)
    {
        var result = new DriverCompatibilityAssessment();

        var osArch = RuntimeInformation.OSArchitecture switch
        {
            Architecture.Arm64 => ArchitectureType.Arm64,
            Architecture.X86 => ArchitectureType.X86,
            _ => ArchitectureType.X64
        };

        if (packageArch != ArchitectureType.Any && packageArch != osArch)
        {
            result.BlockingReasons.Add($"Architecture mismatch: Package is {packageArch}, but Windows OS is {osArch}.");
        }

        if (driverManifest.DriverGpuVendor.HasValue && driverManifest.DriverGpuVendor.Value != GpuVendor.Unknown)
        {
            var matched = hardware.Gpus.FirstOrDefault(g => g.Vendor == driverManifest.DriverGpuVendor.Value);
            if (matched == null)
            {
                var found = hardware.Gpus.Count > 0
                    ? string.Join(", ", hardware.Gpus.Select(g => $"{g.Model} ({g.Vendor})"))
                    : "None detected";
                result.BlockingReasons.Add(
                    $"Hardware mismatch: Package targets {driverManifest.DriverGpuVendor.Value} graphics, but detected GPU(s) are: {found}.");
            }
            else
            {
                result.MatchedGpu = matched;
                result.Warnings.Add($"Detected {matched.Vendor} GPU: {matched.Model} (Current driver: {matched.DriverVersion}, HWID: {matched.HardwareId}).");
            }
        }

        result.Warnings.Add("Installing graphics drivers may cause brief screen blanking or flickering.");
        result.IsCompatible = result.BlockingReasons.Count == 0;
        result.Summary = result.IsCompatible
            ? $"Compatible with {result.MatchedGpu?.Model ?? "detected system"} ({osArch})."
            : string.Join(" ", result.BlockingReasons);

        return result;
    }

    public static (bool Success, string Message) TryCreateSystemRestorePoint(string description)
    {
        try
        {
            var scope = new ManagementScope(@"\\localhost\root\default");
            scope.Connect();
            var path = new ManagementPath("SystemRestore");
            using var restoreClass = new ManagementClass(scope, path, new ObjectGetOptions());
            using var inParams = restoreClass.GetMethodParameters("CreateRestorePoint");
            inParams["Description"] = description;
            inParams["RestorePointType"] = 10; // DEVICE_DRIVER_INSTALL
            inParams["EventType"] = 100;       // BEGIN_SYSTEM_CHANGE

            using var outParams = restoreClass.InvokeMethod("CreateRestorePoint", inParams, null);
            var rc = Convert.ToUInt32(outParams?["ReturnValue"] ?? 1);
            if (rc == 0)
            {
                return (true, "Windows System Restore Point created. Note: A restore point assists rollback but does not guarantee recovery in all failure scenarios.");
            }
            return (false, $"Restore point skipped or unavailable (Windows code {rc}; System Protection may be disabled or frequency-limited).");
        }
        catch (Exception ex)
        {
            return (false, $"Could not create restore point ({ex.Message}). Requires Administrator rights and enabled System Protection.");
        }
    }

    private static void CollectCpu(HardwareSnapshot snap)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, CurrentClockSpeed, Architecture FROM Win32_Processor");
            foreach (ManagementObject obj in searcher.Get())
            {
                snap.Cpu.Model = (obj["Name"]?.ToString() ?? "Unknown").Trim();
                snap.Cpu.Manufacturer = (obj["Manufacturer"]?.ToString() ?? "Unknown").Trim();
                snap.Cpu.Cores = Convert.ToInt32(obj["NumberOfCores"] ?? 0);
                snap.Cpu.Threads = Convert.ToInt32(obj["NumberOfLogicalProcessors"] ?? Environment.ProcessorCount);
                snap.Cpu.MaxClockMhz = Convert.ToUInt32(obj["MaxClockSpeed"] ?? 0);
                snap.Cpu.CurrentClockMhz = Convert.ToUInt32(obj["CurrentClockSpeed"] ?? 0);
                var archCode = Convert.ToUInt16(obj["Architecture"] ?? 9);
                snap.Cpu.Architecture = archCode switch
                {
                    0 => "x86",
                    5 or 12 => "ARM64",
                    9 => "x64",
                    _ => RuntimeInformation.ProcessArchitecture.ToString()
                };
                break;
            }
        }
        catch (Exception ex)
        {
            snap.UndetectableItems.Add($"CPU details via WMI: {ex.Message}");
        }
    }

    private static void CollectGpus(HardwareSnapshot snap)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, AdapterCompatibility, AdapterRAM, DriverVersion, DriverDate, PNPDeviceID, VideoProcessor FROM Win32_VideoController");
            foreach (ManagementObject obj in searcher.Get())
            {
                var name = obj["Name"]?.ToString() ?? "Unknown GPU";
                var compat = obj["AdapterCompatibility"]?.ToString() ?? string.Empty;
                var hwid = obj["PNPDeviceID"]?.ToString() ?? "Unavailable";
                var vram = Convert.ToInt64(obj["AdapterRAM"] ?? 0);

                // Win32_VideoController.AdapterRAM is uint32 and caps at 4GB; refine via registry qwMemorySize when available
                var regVram = TryReadRegistryGpuVram(name);
                if (regVram > vram) vram = regVram;

                snap.Gpus.Add(new GpuInfo
                {
                    Vendor = DetectVendor(hwid, compat, name),
                    Manufacturer = string.IsNullOrWhiteSpace(compat) ? "Unknown" : compat,
                    Model = name,
                    VramBytes = vram,
                    DriverVersion = obj["DriverVersion"]?.ToString() ?? "Unavailable",
                    DriverDate = ParseWmiDate(obj["DriverDate"]?.ToString()),
                    HardwareId = hwid,
                    VideoProcessor = obj["VideoProcessor"]?.ToString() ?? string.Empty
                });
            }
        }
        catch (Exception ex)
        {
            snap.UndetectableItems.Add($"GPU details via WMI: {ex.Message}");
        }
    }

    private static long TryReadRegistryGpuVram(string gpuName)
    {
        try
        {
            using var baseKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\ControlSet001\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (baseKey == null) return 0;
            foreach (var sub in baseKey.GetSubKeyNames())
            {
                if (sub.Length != 4) continue;
                using var sk = baseKey.OpenSubKey(sub);
                var desc = sk?.GetValue("DriverDesc")?.ToString();
                if (desc != null && desc.Equals(gpuName, StringComparison.OrdinalIgnoreCase))
                {
                    var qw = sk?.GetValue("HardwareInformation.qwMemorySize");
                    if (qw is long l && l > 0) return l;
                    if (qw is byte[] b && b.Length >= 8) return BitConverter.ToInt64(b, 0);
                }
            }
        }
        catch { }
        return 0;
    }

    private static void CollectRam(HardwareSnapshot snap)
    {
        var mem = MemoryProfileManager.Evaluate();
        snap.Ram.TotalPhysicalBytes = mem.TotalPhysicalBytes;
        snap.Ram.AvailablePhysicalBytes = mem.AvailablePhysicalBytes;

        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT DeviceLocator, Capacity, Speed, SMBIOSMemoryType, MemoryType, Manufacturer, PartNumber FROM Win32_PhysicalMemory");
            foreach (ManagementObject obj in searcher.Get())
            {
                var smbiosType = Convert.ToUInt32(obj["SMBIOSMemoryType"] ?? 0);
                var legacyType = Convert.ToUInt32(obj["MemoryType"] ?? 0);
                var memLabel = DecodeMemoryType(smbiosType, legacyType);

                snap.Ram.Modules.Add(new RamModuleInfo
                {
                    Slot = obj["DeviceLocator"]?.ToString() ?? "Slot",
                    CapacityBytes = Convert.ToInt64(obj["Capacity"] ?? 0),
                    SpeedMhz = Convert.ToUInt32(obj["Speed"] ?? 0),
                    MemoryType = memLabel,
                    Manufacturer = (obj["Manufacturer"]?.ToString() ?? "Unknown").Trim(),
                    PartNumber = (obj["PartNumber"]?.ToString() ?? string.Empty).Trim()
                });
            }

            if (snap.Ram.Modules.Count > 0)
            {
                snap.Ram.PrimaryMemoryType = snap.Ram.Modules
                    .Select(m => m.MemoryType)
                    .FirstOrDefault(t => t != "Unknown") ?? "Unable to detect";
            }
            else
            {
                snap.UndetectableItems.Add("Individual RAM DIMM module details (SMBIOS table restricted or virtualized).");
            }
        }
        catch (Exception ex)
        {
            snap.UndetectableItems.Add($"RAM module SMBIOS details: {ex.Message}");
        }
    }

    private static void CollectMotherboard(HardwareSnapshot snap)
    {
        try
        {
            using var board = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard");
            foreach (ManagementObject obj in board.Get())
            {
                snap.Motherboard.Manufacturer = (obj["Manufacturer"]?.ToString() ?? "Unknown").Trim();
                snap.Motherboard.Model = (obj["Product"]?.ToString() ?? "Unknown").Trim();
                break;
            }
        }
        catch (Exception ex)
        {
            snap.UndetectableItems.Add($"Motherboard details: {ex.Message}");
        }

        try
        {
            using var bios = new ManagementObjectSearcher("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS");
            foreach (ManagementObject obj in bios.Get())
            {
                snap.Motherboard.BiosManufacturer = (obj["Manufacturer"]?.ToString() ?? "Unknown").Trim();
                snap.Motherboard.BiosVersion = (obj["SMBIOSBIOSVersion"]?.ToString() ?? "Unknown").Trim();
                snap.Motherboard.BiosReleaseDate = ParseWmiDate(obj["ReleaseDate"]?.ToString());
                break;
            }
        }
        catch (Exception ex)
        {
            snap.UndetectableItems.Add($"BIOS version details: {ex.Message}");
        }
    }

    private static void CollectStorage(HardwareSnapshot snap)
    {
        var mediaByModel = new Dictionary<string, (string Type, string Health)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var storageScope = new ManagementScope(@"\\localhost\root\Microsoft\Windows\Storage");
            storageScope.Connect();
            using var ps = new ManagementObjectSearcher(storageScope, new ObjectQuery("SELECT FriendlyName, MediaType, BusType, HealthStatus FROM MSFT_PhysicalDisk"));
            foreach (ManagementObject obj in ps.Get())
            {
                var name = (obj["FriendlyName"]?.ToString() ?? string.Empty).Trim();
                var media = Convert.ToUInt16(obj["MediaType"] ?? 0);
                var bus = Convert.ToUInt16(obj["BusType"] ?? 0);
                var health = Convert.ToUInt16(obj["HealthStatus"] ?? 0);

                var typeStr = bus == 17 ? "NVMe SSD" : media switch
                {
                    3 => "HDD",
                    4 => "SSD",
                    5 => "SCM",
                    _ => "Unknown"
                };
                var healthStr = health switch
                {
                    0 => "Healthy",
                    1 => "Warning",
                    2 => "Unhealthy",
                    _ => "Unknown"
                };
                if (!string.IsNullOrWhiteSpace(name))
                    mediaByModel[name] = (typeStr, healthStr);
            }
        }
        catch
        {
            // Fallback to Win32_DiskDrive only
        }

        var smartWarnings = new List<string>();
        try
        {
            var wmiScope = new ManagementScope(@"\\localhost\root\wmi");
            wmiScope.Connect();
            using var smart = new ManagementObjectSearcher(wmiScope, new ObjectQuery("SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus"));
            foreach (ManagementObject obj in smart.Get())
            {
                bool fail = Convert.ToBoolean(obj["PredictFailure"] ?? false);
                var inst = obj["InstanceName"]?.ToString() ?? string.Empty;
                smartWarnings.Add(fail ? $"PREDICT FAILURE ({inst})" : "OK");
            }
        }
        catch
        {
            snap.UndetectableItems.Add("Low-level SMART attributes (requires Administrator privileges or CrystalDiskInfo).");
        }

        try
        {
            int idx = 0;
            using var disks = new ManagementObjectSearcher("SELECT Model, Size, InterfaceType, Status FROM Win32_DiskDrive");
            foreach (ManagementObject obj in disks.Get())
            {
                var model = (obj["Model"]?.ToString() ?? "Unknown Disk").Trim();
                var info = new StorageDriveInfo
                {
                    Model = model,
                    CapacityBytes = Convert.ToInt64(obj["Size"] ?? 0),
                    InterfaceType = obj["InterfaceType"]?.ToString() ?? "Unknown",
                    HealthStatus = obj["Status"]?.ToString() ?? "Unknown"
                };

                if (mediaByModel.TryGetValue(model, out var extra))
                {
                    info.DriveType = extra.Type;
                    info.HealthStatus = extra.Health;
                }
                else
                {
                    info.DriveType = model.Contains("NVMe", StringComparison.OrdinalIgnoreCase) ? "NVMe SSD"
                        : model.Contains("SSD", StringComparison.OrdinalIgnoreCase) ? "SSD"
                        : "Disk Drive";
                }

                if (idx < smartWarnings.Count)
                {
                    info.SmartSummary = $"WMI SMART PredictStatus: {smartWarnings[idx]}";
                }

                snap.StorageDrives.Add(info);
                idx++;
            }
        }
        catch (Exception ex)
        {
            snap.UndetectableItems.Add($"Storage drive listing: {ex.Message}");
        }
    }

    private static void CollectOs(HardwareSnapshot snap)
    {
        try
        {
            using var os = new ManagementObjectSearcher("SELECT Caption, Version, BuildNumber, OSArchitecture FROM Win32_OperatingSystem");
            foreach (ManagementObject obj in os.Get())
            {
                snap.Os.Edition = (obj["Caption"]?.ToString() ?? "Windows").Trim();
                snap.Os.Version = obj["Version"]?.ToString() ?? Environment.OSVersion.Version.ToString();
                snap.Os.BuildNumber = obj["BuildNumber"]?.ToString() ?? string.Empty;
                snap.Os.Architecture = obj["OSArchitecture"]?.ToString() ?? snap.Os.Architecture;
                break;
            }

            var displayVer = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", null)?.ToString();
            if (!string.IsNullOrWhiteSpace(displayVer))
            {
                snap.Os.Version = $"{displayVer} ({snap.Os.Version})";
            }
        }
        catch (Exception ex)
        {
            snap.UndetectableItems.Add($"OS version details: {ex.Message}");
        }

        try
        {
            using var lic = new ManagementObjectSearcher("SELECT LicenseStatus, Name FROM SoftwareLicensingProduct WHERE PartialProductKey IS NOT NULL AND ApplicationID='55c92734-d682-4d71-98e3-d6ec3f16059f'");
            foreach (ManagementObject obj in lic.Get())
            {
                var status = Convert.ToUInt32(obj["LicenseStatus"] ?? 0);
                snap.Os.ActivationStatus = status switch
                {
                    1 => "Licensed (Activated)",
                    2 => "Out-of-Box Grace Period",
                    3 => "Out-of-Tolerance Grace",
                    4 => "Non-Genuine Grace",
                    5 => "Notification (Not Activated)",
                    6 => "Extended Grace",
                    _ => "Unlicensed"
                };
                break;
            }
        }
        catch
        {
            snap.Os.ActivationStatus = "Unable to query licensing status";
            snap.UndetectableItems.Add("Windows Activation Status (SoftwareLicensingProduct query restricted).");
        }
    }

    public static GpuVendor DetectVendor(string hwid, string manufacturer, string model)
    {
        var combined = $"{hwid} {manufacturer} {model}";
        if (hwid.Contains("VEN_10DE", StringComparison.OrdinalIgnoreCase) || combined.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
            return GpuVendor.NVIDIA;
        if (hwid.Contains("VEN_1002", StringComparison.OrdinalIgnoreCase) || combined.Contains("AMD", StringComparison.OrdinalIgnoreCase) || combined.Contains("Radeon", StringComparison.OrdinalIgnoreCase))
            return GpuVendor.AMD;
        if (hwid.Contains("VEN_8086", StringComparison.OrdinalIgnoreCase) || combined.Contains("Intel", StringComparison.OrdinalIgnoreCase))
            return GpuVendor.Intel;
        return GpuVendor.Unknown;
    }

    private static string DecodeMemoryType(uint smbiosType, uint legacyType) => smbiosType switch
    {
        20 => "DDR",
        21 => "DDR2",
        24 => "DDR3",
        26 => "DDR4",
        27 => "LPDDR",
        28 => "LPDDR2",
        29 => "LPDDR3",
        30 => "LPDDR4",
        34 => "DDR5",
        35 => "LPDDR5",
        _ => legacyType switch
        {
            20 => "DDR",
            21 => "DDR2",
            24 => "DDR3",
            _ => "Unknown"
        }
    };

    private static string ParseWmiDate(string? dmtf)
    {
        if (string.IsNullOrWhiteSpace(dmtf) || dmtf.Length < 8) return "Unavailable";
        try
        {
            var dt = ManagementDateTimeConverter.ToDateTime(dmtf);
            return dt.ToString("yyyy-MM-dd");
        }
        catch
        {
            return dmtf[..8];
        }
    }
}
