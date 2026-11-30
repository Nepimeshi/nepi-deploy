using NepiDeploy.Core;
using NepiDeploy.Core.Models;

namespace NepiDeploy.Catalog;

public static partial class BuiltInCatalogDefinitions
{
    private static List<PackageManifest> BuildHardwareMonitoringAndBenchmarks() => new()
    {
        // G. Hardware Information and Monitoring
        new PackageManifest
        {
            Id = "hwinfo64",
            Name = "HWiNFO64 (Portable)",
            Publisher = "REALiX",
            Version = "Latest",
            Description = "Deep hardware sensors (CPU/GPU temps, voltages, fan RPMs, RAM timings, motherboard, NVMe/SMART).",
            Category = PackageCategory.HardwareMonitoring,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "Temperature monitoring",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://www.hwinfo.com/download/",
                ImportGuidance = "Download the official HWiNFO Portable ZIP from hwinfo.com/download/ and import it into Nepi Deploy."
            },
            Variants = new() { new PackageVariant { VariantId = "portable-x64", DisplayLabel = "Portable ZIP (x64)", Architecture = ArchitectureType.X64 } },
            ExpectedSignaturePublisher = "Martin Malik",
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "HWiNFO64.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware (Non-Commercial) / Pro Commercial",
                Classification = LicenseClassification.PersonalUseOnly,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.hwinfo.com/licenses/",
                Notes = "HWiNFO Free is for personal/non-commercial use. HWiNFO Pro license is required for commercial IT service use."
            }
        },
        new PackageManifest
        {
            Id = "cpu-z",
            Name = "CPU-Z (Portable)",
            Publisher = "CPUID",
            Version = "Latest",
            Description = "Processor model, core count, clocks, motherboard, BIOS, RAM configuration, and memory timings.",
            Category = PackageCategory.HardwareMonitoring,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "CPU",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://www.cpuid.com/softwares/cpu-z.html",
                ImportGuidance = "Download the official CPU-Z Portable ZIP from cpuid.com and import into Nepi Deploy."
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Portable ZIP (x64/x86)", Architecture = ArchitectureType.Any } },
            ExpectedSignaturePublisher = "CPUID",
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "cpuz_x64.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://www.cpuid.com/softwares/cpu-z.html",
                Notes = "Free to use; review CPUID commercial redistribution terms."
            }
        },
        new PackageManifest
        {
            Id = "gpu-z",
            Name = "GPU-Z (Portable)",
            Publisher = "TechPowerUp",
            Version = "Latest",
            Description = "Graphics card model, GPU architecture, VRAM, memory type, GPU BIOS, PCIe bus, driver version, and live sensors.",
            Category = PackageCategory.HardwareMonitoring,
            PackageType = PackageType.PortableExe,
            DiagnosticSubcategory = "GPU",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://www.techpowerup.com/gpuz/",
                ImportGuidance = "Download the official standalone GPU-Z executable from techpowerup.com/gpuz/ and import into Nepi Deploy."
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Standalone Portable EXE", Architecture = ArchitectureType.Any } },
            ExpectedSignaturePublisher = "TechPowerUp",
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "GPU-Z*.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://www.techpowerup.com/gpuz/"
            }
        },
        new PackageManifest
        {
            Id = "hwmonitor",
            Name = "HWMonitor (Portable)",
            Publisher = "CPUID",
            Version = "Latest",
            Description = "Hardware temperatures, rail voltages, and fan speeds.",
            Category = PackageCategory.HardwareMonitoring,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "Temperature monitoring",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://www.cpuid.com/softwares/hwmonitor.html",
                ImportGuidance = "Download HWMonitor Portable ZIP from cpuid.com and import into Nepi Deploy."
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Portable ZIP", Architecture = ArchitectureType.Any } },
            ExpectedSignaturePublisher = "CPUID",
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "HWMonitor_x64.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware / Pro Commercial",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                LicenseUrl = "https://www.cpuid.com/softwares/hwmonitor-pro.html",
                Notes = "Check CPUID Pro license requirements for commercial deployments."
            }
        },
        new PackageManifest
        {
            Id = "crystaldiskinfo",
            Name = "CrystalDiskInfo (Portable)",
            Publisher = "hiyohiyo (Crystal Dew World)",
            Version = "Latest",
            Description = "HDD/SSD health inspection, SMART attributes, temperature, power-on hours, and drive failure warnings.",
            Category = PackageCategory.HardwareMonitoring,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "Storage",
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://crystalmark.info/en/software/crystaldiskinfo/",
                GitHubOwner = "hiyohiyo",
                GitHubRepo = "CrystalDiskInfo",
                GitHubAssetPattern = @"^CrystalDiskInfo\d+_\d+_\d+\.zip$"
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Standard Portable ZIP", Architecture = ArchitectureType.Any } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "DiskInfo64.exe" },
            License = new LicenseInfo
            {
                LicenseType = "MIT (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://crystalmark.info/en/software/crystaldiskinfo/crystaldiskinfo-license/"
            }
        },
        new PackageManifest
        {
            Id = "crystaldiskmark",
            Name = "CrystalDiskMark (Portable)",
            Publisher = "hiyohiyo (Crystal Dew World)",
            Version = "Latest",
            Description = "Sequential and random 4K storage read/write benchmark for HDD, SATA SSD, and NVMe drives.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "Storage",
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://crystalmark.info/en/software/crystaldiskmark/",
                GitHubOwner = "hiyohiyo",
                GitHubRepo = "CrystalDiskMark",
                GitHubAssetPattern = @"^CrystalDiskMark\d+_\d+_\d+\.zip$"
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Standard Portable ZIP", Architecture = ArchitectureType.Any } },
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Storage benchmarks perform heavy sequential and random writes. Avoid running repeatedly on failing or heavily worn SSDs.",
            InstallCommand = new InstallCommandSpec { RequiresElevation = false, PortableEntryExecutable = "DiskMark64.exe" },
            License = new LicenseInfo
            {
                LicenseType = "MIT (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://crystalmark.info/en/software/crystaldiskmark/crystaldiskmark-license/"
            }
        },
        new PackageManifest
        {
            Id = "aida64",
            Name = "AIDA64 Engineer / Extreme",
            Publisher = "FinalWire Ltd.",
            Version = "Latest",
            Description = "Comprehensive motherboard, memory, sensor diagnostics, and system stability test (Commercial license required for technician use).",
            Category = PackageCategory.HardwareMonitoring,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "Motherboard",
            IsStressTest = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "AIDA64 System Stability Test places sustained maximum load on CPU, FPU, cache, memory, and storage. Monitor temperatures closely.",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://www.aida64.com/downloads",
                ImportGuidance = "Download your licensed AIDA64 Engineer Portable ZIP from aida64.com/downloads and import it."
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Portable ZIP", Architecture = ArchitectureType.Any } },
            ExpectedSignaturePublisher = "FinalWire",
            RequiresOnlineActivation = false,
            ActivationRequirements = "Commercial AIDA64 Engineer license required for paid IT service work.",
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "aida64.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Commercial Software",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                PersonalUsePermitted = false,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.aida64.com/licensing",
                Notes = "AIDA64 Engineer license required for IT technicians servicing third-party PCs."
            }
        },

        // H. Benchmarks and Stress Testing
        new PackageManifest
        {
            Id = "furmark",
            Name = "FurMark 2",
            Publisher = "Geeks3D",
            Version = "Latest",
            Description = "Intensive OpenGL/Vulkan GPU thermal and power stability stress test.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "GPU",
            IsStressTest = true,
            SupportsDurationSetting = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "WARNING: FurMark drives GPUs to extreme thermal and power limits. Monitor GPU/hotspot temperatures, ensure adequate PSU/cooling, and press ESC at any time to stop immediately. Never assume a GPU is healthy solely from one pass.",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://geeks3d.com/furmark/",
                ImportGuidance = "Download the official FurMark 2 ZIP/installer from geeks3d.com/furmark/ and import into Nepi Deploy."
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Portable / Installer", Architecture = ArchitectureType.X64 } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = false, PortableEntryExecutable = "FurMark_GUI.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://geeks3d.com/furmark/"
            }
        },
        new PackageManifest
        {
            Id = "occt",
            Name = "OCCT (CPU, GPU, RAM, PSU Stability)",
            Publisher = "OCBASE",
            Version = "Latest",
            Description = "All-in-one CPU, GPU, VRAM, Memory, and Power stability test suite with built-in hardware monitoring.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "General stability",
            IsStressTest = true,
            SupportsDurationSetting = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "WARNING: OCCT places heavy sustained thermal and electrical load on CPU, GPU, and PSU. Monitor temperatures and click STOP in OCCT immediately if temps exceed safe limits.",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://www.ocbase.com/",
                ImportGuidance = "Download the official standalone OCCT executable from ocbase.com and import into Nepi Deploy."
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "Portable Standalone EXE", Architecture = ArchitectureType.X64 } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "OCCT.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Personal Free / Commercial Pro",
                Classification = LicenseClassification.PersonalUseOnly,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.ocbase.com/pricing",
                Notes = "OCCT Personal is free for personal use only; OCCT Enterprise/Pro is required for commercial repair shops."
            }
        },
        new PackageManifest
        {
            Id = "unigine-superposition",
            Name = "Unigine Superposition Benchmark",
            Publisher = "UNIGINE Corp.",
            Version = "1.1",
            Description = "Realistic 3D GPU performance and stability benchmark (DirectX/OpenGL).",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "GPU",
            IsStressTest = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "GPU benchmark increases graphics power draw and temperature. Press ESC to exit benchmark at any time.",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://benchmark.unigine.com/superposition",
                ImportGuidance = "Download the official ~1.5 GB offline installer from benchmark.unigine.com/superposition and import."
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Installer", Architecture = ArchitectureType.X64 } },
            License = new LicenseInfo
            {
                LicenseType = "Free Basic (Non-Commercial) / Pro Commercial",
                Classification = LicenseClassification.PersonalUseOnly,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://benchmark.unigine.com/superposition",
                Notes = "Basic Edition is for non-commercial use; Pro/Advanced edition required for commercial testing."
            }
        },
        new PackageManifest
        {
            Id = "3dmark",
            Name = "3DMark",
            Publisher = "UL Solutions",
            Version = "Latest",
            Description = "Industry-standard GPU & CPU gaming/graphics benchmark suite.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "GPU",
            IsStressTest = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "3DMark stress tests place high load on GPU and CPU. Commercial use requires 3DMark Professional Edition.",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://www.3dmark.com/",
                ImportGuidance = "Import licensed 3DMark standalone installer from UL Solutions."
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Installer", Architecture = ArchitectureType.X64 } },
            License = new LicenseInfo
            {
                LicenseType = "Commercial / Paid License",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                PersonalUsePermitted = false,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://benchmarks.ul.com/3dmark"
            }
        },
        new PackageManifest
        {
            Id = "cinebench",
            Name = "Cinebench 2024 / R23",
            Publisher = "Maxon Computer",
            Version = "2024",
            Description = "Real-world CPU multi-core and single-core rendering benchmark.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "CPU",
            IsStressTest = true,
            SupportsDurationSetting = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Cinebench utilizes 100% of all CPU threads and generates high thermal output. Click Stop in Cinebench to abort early.",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://www.maxon.net/en/cinebench",
                ImportGuidance = "Download official Cinebench ZIP from maxon.net/en/cinebench and import into Nepi Deploy."
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "Portable ZIP (x64)", Architecture = ArchitectureType.X64 } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = false, PortableEntryExecutable = "Cinebench.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware (Maxon EULA)",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://www.maxon.net/en/legal/eula"
            }
        },
        new PackageManifest
        {
            Id = "prime95",
            Name = "Prime95 (Torture Test)",
            Publisher = "Mersenne Research, Inc.",
            Version = "Latest",
            Description = "Intensive CPU and memory stability stress test (Small FFTs / Blend).",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "CPU",
            IsStressTest = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "WARNING: Prime95 Small FFTs (AVX) generates extreme CPU heat and power draw. Monitor CPU package temperature closely; choose Test -> Stop to end safely.",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://www.mersenne.org/download/",
                ImportGuidance = "Download official Windows 64-bit ZIP from mersenne.org/download/ and import into Nepi Deploy."
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "Portable ZIP (x64)", Architecture = ArchitectureType.X64 } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = false, PortableEntryExecutable = "prime95.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware (GIMPS License)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://www.mersenne.org/legal/"
            }
        },
        new PackageManifest
        {
            Id = "memtest86",
            Name = "MemTest86 (Bootable USB Image)",
            Publisher = "PassMark Software",
            Version = "Latest",
            Description = "UEFI bootable RAM diagnostic image to test memory modules outside Windows.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.BootableIso,
            DiagnosticSubcategory = "RAM",
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "MemTest86 is a bootable image. Writing it to a USB flash drive will ERASE all data on the selected USB drive.",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://www.memtest86.com/",
                ImportGuidance = "Download official MemTest86 Free/Pro USB image ZIP from memtest86.com and import."
            },
            Variants = new() { new PackageVariant { VariantId = "uefi", DisplayLabel = "Bootable USB Image (UEFI)", Architecture = ArchitectureType.Any } },
            License = new LicenseInfo
            {
                LicenseType = "Free (Personal) / Pro Commercial",
                Classification = LicenseClassification.PersonalUseOnly,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.memtest86.com/license.htm",
                Notes = "Free edition is for personal use; PassMark Pro/Site license required for commercial repair shops."
            }
        },
        new PackageManifest
        {
            Id = "memtest86-plus",
            Name = "Memtest86+ (Open-Source Bootable ISO)",
            Publisher = "Memtest86+ Project",
            Version = "Latest",
            Description = "Open-source (GPLv2) bootable RAM tester supporting BIOS and UEFI systems.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.BootableIso,
            DiagnosticSubcategory = "RAM",
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Bootable ISO image. Copy onto a Ventoy USB or write to a dedicated USB drive (erases target USB).",
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://www.memtest.org/",
                GitHubOwner = "memtest86plus",
                GitHubRepo = "memtest86plus",
                GitHubAssetPattern = @"^mt86plus_.*_64\.iso\.zip$"
            },
            Variants = new() { new PackageVariant { VariantId = "iso-x64", DisplayLabel = "64-bit Bootable ISO ZIP", Architecture = ArchitectureType.X64 } },
            License = new LicenseInfo
            {
                LicenseType = "GPLv2 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/memtest86plus/memtest86plus/blob/main/LICENSE"
            }
        }
    };
}
