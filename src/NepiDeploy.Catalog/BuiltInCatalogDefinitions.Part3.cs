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
                Adapter = "WingetManifest",
                OfficialPageUrl = "https://www.hwinfo.com/download/",
                AdapterParameter = "manifests/r/REALiX/HWiNFO|hwinfo-portable-zip",
                ImportGuidance = "Automatically downloads the official REALiX HWiNFO Portable ZIP or Installer from sac.sk mirror. Manual import remains available."
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "portable-x64", DisplayLabel = "Portable ZIP (x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "installer-x64", DisplayLabel = "Installer EXE (x64)", Architecture = ArchitectureType.X64 }
            },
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
                Adapter = "RegexOfficialPage",
                OfficialPageUrl = "https://www.cpuid.com/softwares/cpu-z.html",
                AdapterParameter = @"https://www.cpuid.com/softwares/cpu-z.html||href=""(?<url>/downloads/cpu-z/cpu-z_(?<ver>[\d\.]+)-en\.zip)""",
                ImportGuidance = "Automatically downloads official CPU-Z Portable ZIP from cpuid.com. Manual import remains available as fallback."
            },
            Variants = new()
            {
                new PackageVariant
                {
                    VariantId = "portable",
                    DisplayLabel = "Portable ZIP (x64/x86)",
                    Architecture = ArchitectureType.Any,
                    DownloadUrlOverride = @"https://www.cpuid.com/softwares/cpu-z.html||href=""(?<url>/downloads/cpu-z/cpu-z_(?<ver>[\d\.]+)-en\.zip)"""
                },
                new PackageVariant
                {
                    VariantId = "installer",
                    DisplayLabel = "Setup Installer EXE",
                    Architecture = ArchitectureType.Any,
                    DownloadUrlOverride = @"https://www.cpuid.com/softwares/cpu-z.html||href=""(?<url>/downloads/cpu-z/cpu-z_(?<ver>[\d\.]+)-en\.exe)"""
                }
            },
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
            Description = "Graphics card model, GPU architecture, VRAM, memory type, GPU BIOS, PCIe bus, driver version, and live sensors. Downloaded directly from TechPowerUp with official SHA-256 verification.",
            Category = PackageCategory.HardwareMonitoring,
            PackageType = PackageType.PortableExe,
            DiagnosticSubcategory = "GPU",
            Source = new SourceSpec
            {
                Adapter = "TechPowerUpGpuZ",
                OfficialPageUrl = "https://www.techpowerup.com/download/techpowerup-gpu-z/",
                ImportGuidance = "Automatically resolves the latest Standard Version GPU-Z from techpowerup.com and verifies its published SHA-256 hash. Manual import remains available as fallback."
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Standard Portable EXE", Architecture = ArchitectureType.Any } },
            ExpectedSignaturePublisher = "TechPowerUp",
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "GPU-Z*.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware (No Redistribution)",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://www.techpowerup.com/gpuz/",
                Notes = "Downloaded directly from official TechPowerUp servers for local use; do not repackage or redistribute GPU-Z."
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
                Adapter = "RegexOfficialPage",
                OfficialPageUrl = "https://www.cpuid.com/softwares/hwmonitor.html",
                AdapterParameter = @"https://www.cpuid.com/softwares/hwmonitor.html||href=""(?<url>/downloads/hwmonitor/hwmonitor_(?<ver>[\d\.]+)\.zip)""",
                ImportGuidance = "Automatically downloads official HWMonitor Portable ZIP from cpuid.com. Manual import remains available."
            },
            Variants = new()
            {
                new PackageVariant
                {
                    VariantId = "portable",
                    DisplayLabel = "Portable ZIP",
                    Architecture = ArchitectureType.Any,
                    DownloadUrlOverride = @"https://www.cpuid.com/softwares/hwmonitor.html||href=""(?<url>/downloads/hwmonitor/hwmonitor_(?<ver>[\d\.]+)\.zip)"""
                },
                new PackageVariant
                {
                    VariantId = "installer",
                    DisplayLabel = "Setup Installer EXE",
                    Architecture = ArchitectureType.Any,
                    DownloadUrlOverride = @"https://www.cpuid.com/softwares/hwmonitor.html||href=""(?<url>/downloads/hwmonitor/hwmonitor_(?<ver>[\d\.]+)\.exe)"""
                }
            },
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
            Description = "HDD/SSD health inspection, SMART attributes, temperature, power-on hours, and drive failure warnings. Official Standard Edition ZIP & Installer via crystalmark.info.",
            Category = PackageCategory.HardwareMonitoring,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "Storage",
            Source = new SourceSpec
            {
                Adapter = "CrystalMarkOfficial",
                OfficialPageUrl = "https://crystalmark.info/en/software/CrystalDiskInfo/",
                AdapterParameter = "CrystalDiskInfo"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "portable", DisplayLabel = "Standard Edition Portable ZIP", Architecture = ArchitectureType.Any },
                new PackageVariant { VariantId = "installer", DisplayLabel = "Standard Edition Installer EXE", Architecture = ArchitectureType.Any }
            },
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
            Description = "Sequential and random 4K storage read/write benchmark for HDD, SATA SSD, and NVMe drives. Official Standard Edition ZIP & Installer via crystalmark.info.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "Storage",
            Source = new SourceSpec
            {
                Adapter = "CrystalMarkOfficial",
                OfficialPageUrl = "https://crystalmark.info/en/software/crystaldiskmark/",
                AdapterParameter = "CrystalDiskMark"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "portable", DisplayLabel = "Standard Edition Portable ZIP", Architecture = ArchitectureType.Any },
                new PackageVariant { VariantId = "installer", DisplayLabel = "Standard Edition Installer EXE", Architecture = ArchitectureType.Any }
            },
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
                Adapter = "RegexOfficialPage",
                OfficialPageUrl = "https://www.aida64.com/downloads",
                AdapterParameter = @"https://www.aida64.com/downloads/latesta64xe||(?<url>https?://download\.aida64\.com/aida64extreme(?<ver>\d+)\.exe)",
                ImportGuidance = "Automatically fetches official AIDA64 Extreme installer from aida64.com; import your licensed AIDA64 Engineer Portable ZIP manually if preferred."
            },
            Variants = new()
            {
                new PackageVariant
                {
                    VariantId = "extreme-exe",
                    DisplayLabel = "AIDA64 Extreme Installer EXE",
                    Architecture = ArchitectureType.Any,
                    DownloadUrlOverride = @"https://www.aida64.com/downloads/latesta64xe||(?<url>https?://download\.aida64\.com/aida64extreme(?<ver>\d+)\.exe)"
                },
                new PackageVariant
                {
                    VariantId = "extreme-zip",
                    DisplayLabel = "AIDA64 Extreme Portable ZIP",
                    Architecture = ArchitectureType.Any,
                    DownloadUrlOverride = @"https://www.aida64.com/downloads/latesta64xzip||(?<url>https?://download\.aida64\.com/aida64extreme(?<ver>\d+)\.zip)"
                }
            },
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
            Description = "Intensive OpenGL/Vulkan GPU thermal and power stability stress test. Automatically resolved from geeks3d.com/furmark/downloads/.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "GPU",
            IsStressTest = true,
            SupportsDurationSetting = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "WARNING: FurMark drives GPUs to extreme thermal and power limits. Monitor GPU/hotspot temperatures, ensure adequate PSU/cooling, and press ESC at any time to stop immediately. Never assume a GPU is healthy solely from one pass.",
            Source = new SourceSpec
            {
                Adapter = "FurMarkOfficial",
                OfficialPageUrl = "https://geeks3d.com/furmark/",
                ImportGuidance = "Automatically fetches the latest FurMark 2 Windows x64 ZIP or Installer from geeks3d.com. Manual import remains available as fallback."
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "portable-x64", DisplayLabel = "64-bit Portable ZIP (Windows x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "installer-x64", DisplayLabel = "64-bit Setup Installer EXE (Windows x64)", Architecture = ArchitectureType.X64 }
            },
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
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://www.ocbase.com/",
                DirectDownloadUrl = "https://www.ocbase.com/download/edition:Personal",
                AdapterParameter = "browser-ua",
                ImportGuidance = "Automatically downloads the official OCCT Personal standalone executable from ocbase.com. Manual import available for OCCT Enterprise."
            },
            Variants = new()
            {
                new PackageVariant
                {
                    VariantId = "x64",
                    DisplayLabel = "Portable Standalone EXE (Personal)",
                    Architecture = ArchitectureType.X64,
                    ExpectedFileName = "OCCT.exe"
                }
            },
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
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://benchmark.unigine.com/superposition",
                DirectDownloadUrl = "https://assets.unigine.com/d/Unigine_Superposition-1.1.exe"
            },
            Variants = new()
            {
                new PackageVariant
                {
                    VariantId = "x64",
                    DisplayLabel = "64-bit Offline Installer (~1.3 GB)",
                    Architecture = ArchitectureType.X64,
                    ExpectedFileName = "Unigine_Superposition-1.1.exe"
                }
            },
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
            Description = "Industry-standard GPU & CPU gaming/graphics benchmark suite. Commercial UL Solutions / Steam account required for official standalone media.",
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
                ImportOnly = true,
                ImportGuidance = "UL Solutions distributes 3DMark strictly through Steam, Epic Games, or licensed UL Solutions commercial portals (no authorized unauthenticated direct URL). Download your licensed standalone installer and click Import Local File."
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
            Name = "Cinebench R23",
            Publisher = "Maxon Computer",
            Version = "23.200",
            Description = "Real-world CPU multi-core and single-core rendering benchmark downloaded directly from Maxon's official installer CDN with SHA-256 verification.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.DiagnosticBenchmark,
            DiagnosticSubcategory = "CPU",
            IsStressTest = true,
            SupportsDurationSetting = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Cinebench utilizes 100% of all CPU threads and generates high thermal output. Click Stop in Cinebench to abort early.",
            Source = new SourceSpec
            {
                Adapter = "WingetManifest",
                OfficialPageUrl = "https://www.maxon.net/en/cinebench",
                AdapterParameter = "manifests/m/Maxon/CinebenchR23",
                ImportGuidance = "Automatically downloads official Cinebench R23 ZIP from installer.maxon.net with SHA-256 verification. You can also import Cinebench 2024 ZIP manually."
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
                Adapter = "RegexOfficialPage",
                OfficialPageUrl = "https://www.mersenne.org/download/",
                AdapterParameter = @"https://www.mersenne.org/download/||(?<url>https?://[^\s""'<>]+/p95v(?<ver>\d+b\d+)\.win64\.zip)"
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
            Name = "MemTest86 (Bootable USB Diagnostics)",
            Publisher = "PassMark Software",
            Version = "Latest (11.x UEFI)",
            Description = "Official PassMark MemTest86 bootable USB ZIP stored under Bootable Diagnostics (NOT a Windows installer). Contains imageUSB + bootable image files to create UEFI bootable media manually. NOTE: Current MemTest86 11.x requires UEFI firmware; select Legacy BIOS V4 variant for older non-UEFI BIOS motherboards.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.BootableIso,
            DiagnosticSubcategory = "Bootable Diagnostics",
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "UEFI & BOOTABLE MEDIA NOTICE:\n\n" +
                "1. Current MemTest86 11.x requires a UEFI-capable motherboard. For legacy non-UEFI BIOS PCs, select the 'Legacy BIOS V4 (4.3.7)' variant.\n" +
                "2. This ZIP is NOT a Windows installer — it contains the bootable image and PassMark imageUSB tool needed to create a bootable USB flash drive.\n" +
                "3. Nepi Deploy NEVER automatically writes to any USB drive. Writing to a USB flash drive manually will ERASE all data on the target USB.",
            OfflineLimitationsNote = "Bootable Diagnostics archive: extract the verified ZIP and use PassMark imageUSB or Rufus manually to prepare a dedicated bootable USB flash drive.",
            Source = new SourceSpec
            {
                Adapter = "MemTest86Official",
                OfficialPageUrl = "https://www.memtest86.com/download.htm"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "uefi-usb", DisplayLabel = "UEFI Bootable USB ZIP (v11.x — Requires UEFI)", Architecture = ArchitectureType.Any },
                new PackageVariant { VariantId = "bios-v4-usb", DisplayLabel = "Legacy BIOS USB Image ZIP (v4.3.7)", Architecture = ArchitectureType.Any },
                new PackageVariant { VariantId = "bios-v4-iso", DisplayLabel = "Legacy BIOS ISO Image ZIP (v4.3.7)", Architecture = ArchitectureType.Any }
            },
            ExpectAuthenticodeSignature = false,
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
            Description = "Open-source (GPLv2) bootable RAM tester supporting both Legacy BIOS and UEFI systems. Automatically resolved from memtest.org.",
            Category = PackageCategory.Benchmarks,
            PackageType = PackageType.BootableIso,
            DiagnosticSubcategory = "Bootable Diagnostics",
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Bootable ISO image. Copy onto a Ventoy USB or write to a dedicated USB drive (erases target USB).",
            Source = new SourceSpec
            {
                Adapter = "Memtest86PlusOfficial",
                OfficialPageUrl = "https://www.memtest.org/"
            },
            Variants = new() { new PackageVariant { VariantId = "iso-x64", DisplayLabel = "64-bit Bootable ISO ZIP", Architecture = ArchitectureType.X64 } },
            ExpectAuthenticodeSignature = false,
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
