using NepiDeploy.Core;
using NepiDeploy.Core.Models;

namespace NepiDeploy.Catalog;

public static partial class BuiltInCatalogDefinitions
{
    private static List<PackageManifest> BuildDriversNetworkIsoTechnicianNepiPhone() => new()
    {
        // I. GPU Drivers
        new PackageManifest
        {
            Id = "nvidia-geforce-game-ready",
            Name = "NVIDIA GeForce Game Ready Driver",
            Publisher = "NVIDIA Corporation",
            Version = "Official Offline Package",
            Description = "Full offline NVIDIA GeForce Game Ready Driver (DCH x64). Verify GPU hardware match and Authenticode signature before installing.",
            Category = PackageCategory.GPUDrivers,
            PackageType = PackageType.GraphicsDriver,
            DriverGpuVendor = GpuVendor.NVIDIA,
            SupportedHardwareHints = new() { "PCI\\VEN_10DE", "NVIDIA", "GeForce", "RTX", "GTX" },
            Source = new SourceSpec
            {
                Adapter = "NvidiaDriver",
                OfficialPageUrl = "https://www.nvidia.com/en-us/drivers/",
                AdapterParameter = "GameReady",
                ImportGuidance = "Download the exact GPU-matched WHQL Game Ready driver from nvidia.com/en-us/drivers/ or use Import Local Driver."
            },
            Variants = new() { new PackageVariant { VariantId = "x64-whql", DisplayLabel = "Windows 10/11 64-bit WHQL", Architecture = ArchitectureType.X64 } },
            ExpectedSignaturePublisher = "NVIDIA Corporation",
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Display output will flicker or briefly go black during NVIDIA driver installation. Confirm GPU model compatibility and close 3D applications first.",
            InstallCommand = new InstallCommandSpec { SilentArgs = "-s -noreboot", InteractiveArgs = "", RequiresElevation = true, MayRequireReboot = true },
            License = new LicenseInfo
            {
                LicenseType = "NVIDIA Software License",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://www.nvidia.com/en-us/drivers/nvidia-license/"
            },
            Verification = new VerificationRule { CheckGpuDriverVersion = true, TargetGpuVendor = GpuVendor.NVIDIA }
        },
        new PackageManifest
        {
            Id = "nvidia-studio-driver",
            Name = "NVIDIA Studio Driver",
            Publisher = "NVIDIA Corporation",
            Version = "Official Offline Package",
            Description = "Stability-focused NVIDIA Studio Driver for creative and workstation applications.",
            Category = PackageCategory.GPUDrivers,
            PackageType = PackageType.GraphicsDriver,
            DriverGpuVendor = GpuVendor.NVIDIA,
            SupportedHardwareHints = new() { "PCI\\VEN_10DE", "NVIDIA", "RTX", "Quadro" },
            Source = new SourceSpec
            {
                Adapter = "NvidiaDriver",
                OfficialPageUrl = "https://www.nvidia.com/en-us/drivers/",
                AdapterParameter = "Studio",
                ImportGuidance = "Download the official NVIDIA Studio Driver package from nvidia.com/en-us/drivers/ and import to retain offline versions."
            },
            Variants = new() { new PackageVariant { VariantId = "x64-studio", DisplayLabel = "Windows 10/11 64-bit Studio", Architecture = ArchitectureType.X64 } },
            ExpectedSignaturePublisher = "NVIDIA Corporation",
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Display interruption may occur during driver installation. Verify NVIDIA hardware match first.",
            InstallCommand = new InstallCommandSpec { SilentArgs = "-s -noreboot", RequiresElevation = true, MayRequireReboot = true },
            License = new LicenseInfo
            {
                LicenseType = "NVIDIA Software License",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://www.nvidia.com/en-us/drivers/nvidia-license/"
            },
            Verification = new VerificationRule { CheckGpuDriverVersion = true, TargetGpuVendor = GpuVendor.NVIDIA }
        },
        new PackageManifest
        {
            Id = "amd-radeon-adrenalin",
            Name = "AMD Software: Adrenalin Edition",
            Publisher = "Advanced Micro Devices, Inc.",
            Version = "Official Offline Package",
            Description = "Full offline AMD Radeon Software Adrenalin Edition graphics driver for Radeon RX and Ryzen integrated GPUs.",
            Category = PackageCategory.GPUDrivers,
            PackageType = PackageType.GraphicsDriver,
            DriverGpuVendor = GpuVendor.AMD,
            SupportedHardwareHints = new() { "PCI\\VEN_1002", "AMD", "Radeon" },
            Source = new SourceSpec
            {
                Adapter = "AmdDriver",
                OfficialPageUrl = "https://www.amd.com/en/support/download/drivers.html",
                AdapterParameter = "Adrenalin",
                ImportGuidance = "Download the full offline Adrenalin driver package from amd.com/en/support/download/drivers.html (AMD blocks automated scraping; import official WHQL EXE)."
            },
            Variants = new() { new PackageVariant { VariantId = "x64-whql", DisplayLabel = "Windows 10/11 64-bit WHQL", Architecture = ArchitectureType.X64 } },
            ExpectedSignaturePublisher = "Advanced Micro Devices",
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Display interruption will occur during AMD driver installation. Ensure AMD Radeon hardware is detected.",
            InstallCommand = new InstallCommandSpec { SilentArgs = "-install", RequiresElevation = true, MayRequireReboot = true },
            License = new LicenseInfo
            {
                LicenseType = "AMD Software EULA",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://www.amd.com/en/legal/eula/amd-software-eula.html"
            },
            Verification = new VerificationRule { CheckGpuDriverVersion = true, TargetGpuVendor = GpuVendor.AMD }
        },
        new PackageManifest
        {
            Id = "amd-radeon-pro",
            Name = "AMD Software: PRO Edition",
            Publisher = "Advanced Micro Devices, Inc.",
            Version = "Official Offline Package",
            Description = "Enterprise-validated AMD Radeon PRO workstation graphics driver.",
            Category = PackageCategory.GPUDrivers,
            PackageType = PackageType.GraphicsDriver,
            DriverGpuVendor = GpuVendor.AMD,
            SupportedHardwareHints = new() { "PCI\\VEN_1002", "AMD", "Radeon PRO", "FirePro" },
            Source = new SourceSpec
            {
                Adapter = "AmdDriver",
                OfficialPageUrl = "https://www.amd.com/en/support/download/drivers.html",
                AdapterParameter = "PRO",
                ImportGuidance = "Download official Radeon PRO offline package from amd.com and import into Nepi Deploy."
            },
            Variants = new() { new PackageVariant { VariantId = "x64-pro", DisplayLabel = "Windows 10/11 64-bit PRO", Architecture = ArchitectureType.X64 } },
            ExpectedSignaturePublisher = "Advanced Micro Devices",
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Display interruption will occur during AMD PRO driver installation.",
            InstallCommand = new InstallCommandSpec { SilentArgs = "-install", RequiresElevation = true, MayRequireReboot = true },
            License = new LicenseInfo
            {
                LicenseType = "AMD Software EULA",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://www.amd.com/en/legal/eula/amd-software-eula.html"
            },
            Verification = new VerificationRule { CheckGpuDriverVersion = true, TargetGpuVendor = GpuVendor.AMD }
        },
        new PackageManifest
        {
            Id = "intel-arc-iris-graphics",
            Name = "Intel Arc & Iris Xe / UHD Graphics Driver",
            Publisher = "Intel Corporation",
            Version = "Official Offline Package",
            Description = "Official Intel Arc discrete & Core integrated graphics offline driver package.",
            Category = PackageCategory.GPUDrivers,
            PackageType = PackageType.GraphicsDriver,
            DriverGpuVendor = GpuVendor.Intel,
            SupportedHardwareHints = new() { "PCI\\VEN_8086", "Intel", "Arc", "Iris", "UHD", "HD Graphics" },
            Source = new SourceSpec
            {
                Adapter = "IntelDriver",
                OfficialPageUrl = "https://www.intel.com/content/www/us/en/download-center/home.html",
                ImportGuidance = "Download official Intel Arc / Iris Xe / UHD offline installer EXE from Intel Download Center and import."
            },
            Variants = new() { new PackageVariant { VariantId = "x64-whql", DisplayLabel = "Windows 10/11 64-bit WHQL", Architecture = ArchitectureType.X64 } },
            ExpectedSignaturePublisher = "Intel Corporation",
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Display flicker will occur during Intel graphics driver update. Verify Intel GPU hardware ID first.",
            InstallCommand = new InstallCommandSpec { SilentArgs = "-s", RequiresElevation = true, MayRequireReboot = true },
            License = new LicenseInfo
            {
                LicenseType = "Intel Software License Agreement",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://www.intel.com/content/www/us/en/legal/terms-of-use.html"
            },
            Verification = new VerificationRule { CheckGpuDriverVersion = true, TargetGpuVendor = GpuVendor.Intel }
        },

        // J. GPU Tuning and Driver Cleanup
        new PackageManifest
        {
            Id = "msi-afterburner",
            Name = "MSI Afterburner",
            Publisher = "MSI / Guru3D",
            Version = "Latest",
            Description = "GPU monitoring, OSD telemetry, and fan-curve utility. Nepi Deploy never applies automatic overclocking or voltage changes.",
            Category = PackageCategory.GPUTuning,
            PackageType = PackageType.PortableZip,
            Source = new SourceSpec
            {
                Adapter = "WingetManifest",
                OfficialPageUrl = "https://www.msi.com/Landing/afterburner/graphics-cards",
                AdapterParameter = "manifests/g/Guru3D/Afterburner",
                ImportGuidance = "Automatically fetches official Guru3D/MSI Afterburner ZIP with SHA-256 verification. Manual import also remains available."
            },
            Variants = new() { new PackageVariant { VariantId = "x86-x64", DisplayLabel = "Official Installer ZIP", Architecture = ArchitectureType.Any } },
            ExpectedSignaturePublisher = "Micro-Star",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/S", SupportsSilentInstall = true, RequiresElevation = true, PortableEntryExecutable = "MSIAfterburnerSetup*.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://www.msi.com/Landing/afterburner/graphics-cards"
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "MSI Afterburner" } }
        },
        new PackageManifest
        {
            Id = "ddu",
            Name = "Display Driver Uninstaller (DDU)",
            Publisher = "Wagnardsoft",
            Version = "Latest",
            Description = "Advanced GPU/Audio driver cleanup utility. NEVER run automatically — requires Safe Mode workflow and explicit technician confirmation.",
            Category = PackageCategory.GPUTuning,
            PackageType = PackageType.PortableExe,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "ADVANCED REPAIR TOOL WARNING:\n\n" +
                "1. DDU completely removes NVIDIA, AMD, or Intel display drivers from Windows.\n" +
                "2. ALWAYS download and verify your replacement offline graphics driver FIRST before running DDU.\n" +
                "3. Recommended workflow: Disconnect network (to stop Windows Update auto-installing drivers), boot into Windows Safe Mode, run DDU 'Clean and restart', then install your prepared offline driver.\n" +
                "4. Create a System Restore Point beforehand.\n\nConfirm you understand and wish to launch DDU manually.",
            Source = new SourceSpec
            {
                Adapter = "WingetManifest",
                OfficialPageUrl = "https://www.wagnardsoft.com/",
                AdapterParameter = "manifests/w/Wagnardsoft/DisplayDriverUninstaller",
                ImportGuidance = "Automatically fetches the latest official Wagnardsoft DDU package with SHA-256 verification. Manual import remains available."
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Official Wagnardsoft Package", Architecture = ArchitectureType.Any } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "Display Driver Uninstaller.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://www.wagnardsoft.com/"
            }
        },

        // K. Network Troubleshooting and Management
        new PackageManifest
        {
            Id = "advanced-ip-scanner",
            Name = "Advanced IP Scanner",
            Publisher = "Famatech",
            Version = "Latest",
            Description = "Fast LAN host discovery and MAC/service inspection. Technician-initiated only with network owner authorization.",
            Category = PackageCategory.Network,
            PackageType = PackageType.ExeInstaller,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Network Discovery Notice: Only scan networks where you have explicit authorization from the school or organization IT administrator.",
            Source = new SourceSpec
            {
                Adapter = "RegexOfficialPage",
                OfficialPageUrl = "https://www.advanced-ip-scanner.com/",
                AdapterParameter = @"https://www.advanced-ip-scanner.com/||(?<url>https?://download\.advanced-ip-scanner\.com/download/files/Advanced_IP_Scanner_(?<ver>[\d\.]+)\.exe)||https://download.advanced-ip-scanner.com/download/files/Advanced_IP_Scanner_2.5.4594.1.exe",
                ImportGuidance = "Automatically fetches the official Famatech Advanced IP Scanner executable. Manual import remains available."
            },
            Variants = new() { new PackageVariant { VariantId = "any", DisplayLabel = "Installer / Portable Runner", Architecture = ArchitectureType.Any } },
            ExpectedSignaturePublisher = "Famatech",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/VERYSILENT /NORESTART", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "Freeware",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://www.advanced-ip-scanner.com/license.php"
            }
        },
        new PackageManifest
        {
            Id = "angry-ip-scanner",
            Name = "Angry IP Scanner",
            Publisher = "Anton Keks",
            Version = "Latest",
            Description = "Open-source cross-platform IP and port scanner (requires Java runtime).",
            Category = PackageCategory.Network,
            PackageType = PackageType.PortableExe,
            Dependencies = new() { "java-temurin-21" },
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Network Discovery Notice: Only run port/IP scans with explicit authorization on the target network.",
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://angryip.org/download/",
                GitHubOwner = "angryip",
                GitHubRepo = "ipscan",
                GitHubAssetPattern = @"^ipscan-.*-setup\.exe$"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "portable-jar", DisplayLabel = "Windows EXE", Architecture = ArchitectureType.X64, GitHubAssetPatternOverride = @"^ipscan-.*\.exe$" }
            },
            InstallCommand = new InstallCommandSpec { RequiresElevation = false },
            License = new LicenseInfo
            {
                LicenseType = "GPLv2 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/angryip/ipscan/blob/master/LICENSE"
            }
        },
        new PackageManifest
        {
            Id = "wireshark",
            Name = "Wireshark",
            Publisher = "Wireshark Foundation",
            Version = "Latest",
            Description = "Industry-standard network packet capture and protocol analyzer.",
            Category = PackageCategory.Network,
            PackageType = PackageType.ExeInstaller,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Packet capture must only be performed with explicit network administrator authorization.",
            Source = new SourceSpec
            {
                Adapter = "RegexOfficialPage",
                OfficialPageUrl = "https://www.wireshark.org/download.html",
                AdapterParameter = @"https://www.wireshark.org/download.html||(?<url>https?://[^\s""'<>]+/win64/Wireshark-(?<ver>[\d\.]+)-x64\.exe)",
                ImportGuidance = "Automatically fetches the latest official Wireshark x64 installer from wireshark.org. Manual import remains available."
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Installer", Architecture = ArchitectureType.X64 } },
            ExpectedSignaturePublisher = "Wireshark Foundation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/S", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "GPLv2 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://www.wireshark.org/about.html"
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "Wireshark" } }
        },
        new PackageManifest
        {
            Id = "nmap",
            Name = "Nmap (Network Mapper)",
            Publisher = "Nmap Project",
            Version = "Latest",
            Description = "Network discovery, host inventory, and service diagnostics tool.",
            Category = PackageCategory.Network,
            PackageType = PackageType.ExeInstaller,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Only run Nmap scans on networks where you have explicit written authorization.",
            Source = new SourceSpec
            {
                Adapter = "RegexOfficialPage",
                OfficialPageUrl = "https://nmap.org/download.html",
                AdapterParameter = @"https://nmap.org/download.html||(?<url>https?://nmap\.org/dist/nmap-(?<ver>[\d\.]+)-setup\.exe)",
                ImportGuidance = "Automatically fetches the latest official Nmap Windows setup from nmap.org/dist/. Manual import remains available."
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "Windows Setup EXE", Architecture = ArchitectureType.X64 } },
            ExpectedSignaturePublisher = "Insecure.Com",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/S", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "NPSL (Nmap Public Source License)",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://nmap.org/npsl/",
                Notes = "Free to run commercially; embedding/redistribution in commercial products requires NPSL license."
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "Nmap" } }
        },
        new PackageManifest
        {
            Id = "winmtr",
            Name = "WinMTR (Portable)",
            Publisher = "WinMTR Project",
            Version = "0.92 / Redux",
            Description = "Portable combined traceroute and continuous ping diagnostic tool for packet loss analysis.",
            Category = PackageCategory.Network,
            PackageType = PackageType.PortableZip,
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://github.com/White-Tiger/WinMTR/releases",
                GitHubOwner = "White-Tiger",
                GitHubRepo = "WinMTR",
                GitHubAssetPattern = @".*\.zip$"
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Portable ZIP", Architecture = ArchitectureType.X64 } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = false, PortableEntryExecutable = "WinMTR*.exe" },
            License = new LicenseInfo
            {
                LicenseType = "GPLv2 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/White-Tiger/WinMTR/blob/master/LICENSE"
            }
        },
        new PackageManifest
        {
            Id = "putty",
            Name = "PuTTY (Portable SSH/Serial Client)",
            Publisher = "Simon Tatham",
            Version = "Latest",
            Description = "Lightweight portable SSH, Telnet, and Serial COM console client for switch/router/server administration.",
            Category = PackageCategory.Network,
            PackageType = PackageType.PortableExe,
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://www.chiark.greenend.org.uk/~sgtatham/putty/latest.html",
                DirectDownloadUrl = "https://the.earth.li/~sgtatham/putty/latest/w64/putty.exe"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Portable EXE", Architecture = ArchitectureType.X64, DownloadUrlOverride = "https://the.earth.li/~sgtatham/putty/latest/w64/putty.exe", ExpectedFileName = "putty-x64.exe" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit Portable EXE", Architecture = ArchitectureType.X86, DownloadUrlOverride = "https://the.earth.li/~sgtatham/putty/latest/w32/putty.exe", ExpectedFileName = "putty-x86.exe" }
            },
            ExpectedSignaturePublisher = "Simon Tatham",
            InstallCommand = new InstallCommandSpec { RequiresElevation = false, PortableEntryExecutable = "putty*.exe" },
            License = new LicenseInfo
            {
                LicenseType = "MIT (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://www.chiark.greenend.org.uk/~sgtatham/putty/licence.html"
            }
        },
        new PackageManifest
        {
            Id = "iperf3",
            Name = "iPerf3 (Portable Bandwidth Tester)",
            Publisher = "ESnet / iPerf3",
            Version = "Latest",
            Description = "Portable command-line TCP/UDP LAN/WAN throughput testing tool.",
            Category = PackageCategory.Network,
            PackageType = PackageType.PortableZip,
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://iperf.fr/iperf-download.php",
                GitHubOwner = "ar51an",
                GitHubRepo = "iperf3-win-builds",
                GitHubAssetPattern = @"^iperf-.*-win64\.zip$"
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Portable ZIP", Architecture = ArchitectureType.X64 } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = false, PortableEntryExecutable = "iperf3.exe" },
            License = new LicenseInfo
            {
                LicenseType = "BSD-3-Clause (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/esnet/iperf/blob/master/LICENSE"
            }
        },

        // L. ISO and Bootable Media Utilities
        new PackageManifest
        {
            Id = "ventoy",
            Name = "Ventoy",
            Publisher = "longpanda",
            Version = "Latest",
            Description = "Multi-boot USB creator: copy multiple Windows, Linux, and Rescuezilla ISO files onto a single bootable USB.",
            Category = PackageCategory.ISO,
            PackageType = PackageType.PortableZip,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "DESTRUCTIVE USB WARNING: Installing Ventoy onto a USB drive formats and erases all existing data on that drive. Double-check the target drive letter before proceeding.",
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://www.ventoy.net/",
                GitHubOwner = "ventoy",
                GitHubRepo = "Ventoy",
                GitHubAssetPattern = @"^ventoy-.*-windows\.zip$"
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Windows Portable ZIP", Architecture = ArchitectureType.Any } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "Ventoy2Disk.exe" },
            License = new LicenseInfo
            {
                LicenseType = "GPLv3 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/ventoy/Ventoy/blob/master/COPYING"
            }
        },
        new PackageManifest
        {
            Id = "rufus",
            Name = "Rufus (Portable)",
            Publisher = "Pete Batard (Akeo Consulting)",
            Version = "Latest",
            Description = "Reliable portable utility for writing Windows and Linux bootable ISO images to USB flash drives.",
            Category = PackageCategory.ISO,
            PackageType = PackageType.PortableExe,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "DESTRUCTIVE USB WARNING: Writing an ISO with Rufus erases all partitions and data on the target USB flash drive. Verify the target device carefully.",
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://rufus.ie/",
                GitHubOwner = "pbatard",
                GitHubRepo = "rufus",
                GitHubAssetPattern = @"^rufus-[\d\.]+p\.exe$"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "portable", DisplayLabel = "Portable Standalone EXE", Architecture = ArchitectureType.X64, GitHubAssetPatternOverride = @"^rufus-[\d\.]+p\.exe$" }
            },
            ExpectedSignaturePublisher = "Akeo Consulting",
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "rufus*.exe" },
            License = new LicenseInfo
            {
                LicenseType = "GPLv3 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/pbatard/rufus/blob/master/LICENSE.txt"
            }
        },
        new PackageManifest
        {
            Id = "rescuezilla-iso",
            Name = "Rescuezilla (Bootable Disk Imaging ISO)",
            Publisher = "Rescuezilla Project",
            Version = "Latest",
            Description = "Bootable Clonezilla-compatible disk imaging, cloning, and bare-metal recovery ISO image. Store on external drive or write to USB.",
            Category = PackageCategory.ISO,
            PackageType = PackageType.BootableIso,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Bootable ISO image: Storing or mounting is safe. Writing to a USB drive erases the target USB; disk cloning can overwrite target drives.",
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://rescuezilla.com/",
                GitHubOwner = "rescuezilla",
                GitHubRepo = "rescuezilla",
                GitHubAssetPattern = @"^rescuezilla-.*-64bit\..*\.iso$"
            },
            Variants = new() { new PackageVariant { VariantId = "iso-x64", DisplayLabel = "64-bit Live Recovery ISO", Architecture = ArchitectureType.X64 } },
            ExpectAuthenticodeSignature = false,
            License = new LicenseInfo
            {
                LicenseType = "GPLv3 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/rescuezilla/rescuezilla/blob/master/LICENSE"
            }
        },
        new PackageManifest
        {
            Id = "wincdemu",
            Name = "WinCDEmu",
            Publisher = "Sysprogs",
            Version = "4.1",
            Description = "Open-source ISO/CUE/NRG optical disc image mounter (supports portable version).",
            Category = PackageCategory.ISO,
            PackageType = PackageType.PortableExe,
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://wincdemu.sysprogs.org/",
                GitHubOwner = "sysprogs",
                GitHubRepo = "WinCDEmu",
                GitHubAssetPattern = @"^PortableWinCDEmu-.*\.exe$"
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Portable EXE", Architecture = ArchitectureType.Any } },
            ExpectedSignaturePublisher = "Sysprogs",
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "PortableWinCDEmu*.exe" },
            License = new LicenseInfo
            {
                LicenseType = "LGPL (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://wincdemu.sysprogs.org/"
            }
        },
        new PackageManifest
        {
            Id = "anyburn",
            Name = "AnyBurn (Portable)",
            Publisher = "Power Software Ltd.",
            Version = "Latest",
            Description = "Lightweight ISO creation, extraction, conversion, and burning utility.",
            Category = PackageCategory.ISO,
            PackageType = PackageType.PortableZip,
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://www.anyburn.com/download.php",
                DirectDownloadUrl = "https://www.anyburn.com/anyburn.zip",
                AdapterParameter = "browser-ua"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "portable-x64", DisplayLabel = "Portable ZIP (x64/x86)", Architecture = ArchitectureType.X64, DownloadUrlOverride = "https://www.anyburn.com/anyburn.zip", ExpectedFileName = "anyburn.zip" },
                new PackageVariant { VariantId = "installer", DisplayLabel = "Setup Installer EXE", Architecture = ArchitectureType.Any, DownloadUrlOverride = "https://www.anyburn.com/anyburn_setup.exe", ExpectedFileName = "anyburn_setup.exe" }
            },
            InstallCommand = new InstallCommandSpec { RequiresElevation = false, PortableEntryExecutable = "AnyBurn.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware (Personal & Business)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://www.anyburn.com/"
            }
        },
        new PackageManifest
        {
            Id = "poweriso",
            Name = "PowerISO",
            Publisher = "Power Software Ltd.",
            Version = "Latest",
            Description = "Commercial ISO/BIN/DAA disc image authoring and mounting tool.",
            Category = PackageCategory.ISO,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "RegexOfficialPage",
                OfficialPageUrl = "https://www.poweriso.com/download.php",
                AdapterParameter = @"https://www.poweriso.com/download.php||href=""(?<url>(?:https?://www\.poweriso\.com/)?PowerISO(?<ver>\d+)-x64\.exe)""||https://www.poweriso.com/PowerISO9-x64.exe"
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Installer", Architecture = ArchitectureType.X64 } },
            InstallCommand = new InstallCommandSpec { SilentArgs = "/S", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "Commercial Shareware",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.poweriso.com/order.htm",
                Notes = "Unregistered version limits image sizes; paid commercial license required for business use."
            }
        },

        // M. Windows Maintenance and Technician Tools
        new PackageManifest
        {
            Id = "sysinternals-suite",
            Name = "Microsoft Sysinternals Suite (Portable)",
            Publisher = "Microsoft Corporation",
            Version = "Latest",
            Description = "Complete official Microsoft Sysinternals portable diagnostics bundle (Process Explorer, Autoruns, ProcMon, TCPView, RAMMap, etc.).",
            Category = PackageCategory.TechnicianTools,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "General stability",
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/sysinternals/",
                DirectDownloadUrl = "https://download.sysinternals.com/files/SysinternalsSuite.zip"
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Complete Portable ZIP", Architecture = ArchitectureType.Any, ExpectedFileName = "SysinternalsSuite.zip" } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "procexp64.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Microsoft Sysinternals License",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://learn.microsoft.com/en-us/sysinternals/license-terms"
            }
        },
        new PackageManifest
        {
            Id = "sysinternals-autoruns",
            Name = "Sysinternals Autoruns (Portable)",
            Publisher = "Microsoft Corporation",
            Version = "Latest",
            Description = "Inspect and manage Windows startup programs, scheduled tasks, services, and shell extensions.",
            Category = PackageCategory.TechnicianTools,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "General stability",
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/sysinternals/downloads/autoruns",
                DirectDownloadUrl = "https://download.sysinternals.com/files/Autoruns.zip"
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Portable ZIP", Architecture = ArchitectureType.Any, ExpectedFileName = "Autoruns.zip" } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "Autoruns64.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Microsoft Sysinternals License",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://learn.microsoft.com/en-us/sysinternals/license-terms"
            }
        },
        new PackageManifest
        {
            Id = "sysinternals-procexp",
            Name = "Sysinternals Process Explorer (Portable)",
            Publisher = "Microsoft Corporation",
            Version = "Latest",
            Description = "Advanced process, handle, DLL, GPU, and memory inspector.",
            Category = PackageCategory.TechnicianTools,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "General stability",
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/sysinternals/downloads/process-explorer",
                DirectDownloadUrl = "https://download.sysinternals.com/files/ProcessExplorer.zip"
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Portable ZIP", Architecture = ArchitectureType.Any, ExpectedFileName = "ProcessExplorer.zip" } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "procexp64.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Microsoft Sysinternals License",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://learn.microsoft.com/en-us/sysinternals/license-terms"
            }
        },
        new PackageManifest
        {
            Id = "bluescreenview",
            Name = "BlueScreenView (Portable)",
            Publisher = "NirSoft",
            Version = "Latest",
            Description = "Reads Windows minidump crash files (BSOD) to identify faulting drivers and bugcheck codes.",
            Category = PackageCategory.TechnicianTools,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "General stability",
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://www.nirsoft.net/utils/blue_screen_view.html",
                DirectDownloadUrl = "https://www.nirsoft.net/utils/bluescreenview-x64.zip"
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Portable ZIP", Architecture = ArchitectureType.X64, ExpectedFileName = "bluescreenview-x64.zip" } },
            ExpectAuthenticodeSignature = false,
            InstallCommand = new InstallCommandSpec { RequiresElevation = false, PortableEntryExecutable = "BlueScreenView.exe" },
            License = new LicenseInfo
            {
                LicenseType = "NirSoft Freeware",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://www.nirsoft.net/utils/blue_screen_view.html"
            }
        },
        new PackageManifest
        {
            Id = "revo-uninstaller",
            Name = "Revo Uninstaller (Portable)",
            Publisher = "VS Revo Group",
            Version = "Latest",
            Description = "Deep uninstaller and leftover registry/folder cleanup utility.",
            Category = PackageCategory.TechnicianTools,
            PackageType = PackageType.PortableZip,
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://www.revouninstaller.com/revo-uninstaller-free-download/",
                DirectDownloadUrl = "https://download.revouninstaller.com/download/RevoUninstaller_Portable.zip",
                AdapterParameter = "browser-ua"
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Portable ZIP (Free)", Architecture = ArchitectureType.Any, ExpectedFileName = "RevoUninstaller_Portable.zip" } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "RevoUPort.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Free (Personal) / Pro Commercial",
                Classification = LicenseClassification.PersonalUseOnly,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.revouninstaller.com/products/revo-uninstaller-pro/",
                Notes = "Free version is personal use only; Revo Uninstaller Pro Technician license required for paid IT services."
            }
        },
        new PackageManifest
        {
            Id = "wiztree",
            Name = "WizTree (Portable Disk Space Analyzer)",
            Publisher = "Antibody Software",
            Version = "Latest",
            Description = "Ultra-fast NTFS MFT disk space analyzer for cleaning full school/office drives.",
            Category = PackageCategory.TechnicianTools,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "Storage",
            Source = new SourceSpec
            {
                Adapter = "RegexOfficialPage",
                OfficialPageUrl = "https://www.diskanalyzer.com/download",
                AdapterParameter = @"https://www.diskanalyzer.com/download||href=""(?<url>(?:https?://www\.diskanalyzer\.com/)?/?files/wiztree_(?<ver>[\d_]+)_portable\.zip)"""
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Portable ZIP", Architecture = ArchitectureType.Any } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "WizTree64.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Free (Personal) / Supporter Commercial",
                Classification = LicenseClassification.PersonalUseOnly,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.diskanalyzer.com/commercial-license",
                Notes = "Free for personal use only; commercial license required for paid business/IT support use."
            }
        },
        new PackageManifest
        {
            Id = "treesize",
            Name = "TreeSize Free (Portable)",
            Publisher = "JAM Software",
            Version = "Latest",
            Description = "Folder size hierarchy scanner for diagnosing storage usage.",
            Category = PackageCategory.TechnicianTools,
            PackageType = PackageType.PortableZip,
            DiagnosticSubcategory = "Storage",
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://www.jam-software.com/treesize_free",
                DirectDownloadUrl = "https://downloads.jam-software.de/treesize_free/TreeSizeFree-Portable.zip",
                AdapterParameter = "browser-ua"
            },
            Variants = new() { new PackageVariant { VariantId = "portable", DisplayLabel = "Portable ZIP", Architecture = ArchitectureType.X64, ExpectedFileName = "TreeSizeFree-Portable.zip" } },
            InstallCommand = new InstallCommandSpec { RequiresElevation = true, PortableEntryExecutable = "TreeSizeFree.exe" },
            License = new LicenseInfo
            {
                LicenseType = "Freeware (Restrictions apply in domain environments)",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://www.jam-software.com/treesize_free",
                Notes = "Free for local drives; Windows Server / network shares require TreeSize Professional."
            }
        },
        new PackageManifest
        {
            Id = "windirstat",
            Name = "WinDirStat",
            Publisher = "WinDirStat Team",
            Version = "Latest",
            Description = "Open-source disk usage statistics viewer and treemap cleanup tool (commercial-friendly).",
            Category = PackageCategory.TechnicianTools,
            PackageType = PackageType.MsiInstaller,
            DiagnosticSubcategory = "Storage",
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://windirstat.net/",
                GitHubOwner = "windirstat",
                GitHubRepo = "windirstat",
                GitHubAssetPattern = @"^WinDirStat-x64\.msi$"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit MSI", Architecture = ArchitectureType.X64, GitHubAssetPatternOverride = @"^WinDirStat-x64\.msi$" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit MSI", Architecture = ArchitectureType.X86, GitHubAssetPatternOverride = @"^WinDirStat-x86\.msi$" }
            },
            InstallCommand = new InstallCommandSpec { SilentArgs = "/qn /norestart", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "GPLv2 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/windirstat/windirstat/blob/main/LICENSE"
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "WinDirStat" } }
        },

        // N. Nepi Applications
        new PackageManifest
        {
            Id = "nepi-dns",
            Name = "Nepi DNS",
            Publisher = "Nepimeshi",
            Version = "Latest GitHub Release",
            Description = "Official Nepi DNS Windows application downloaded directly from GitHub Releases (Nepi.DNS.Setup.exe — never repository source archives). Retains previous versions and tracks release changelogs.",
            Category = PackageCategory.Nepi,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://github.com/Nepimeshi/nepi-dns/releases",
                GitHubOwner = "Nepimeshi",
                GitHubRepo = "nepi-dns",
                GitHubAssetPattern = @"^Nepi\.DNS\.Setup.*\.exe$",
                GitHubChecksumPattern = @"sha256|checksum"
            },
            Variants = new()
            {
                new PackageVariant
                {
                    VariantId = "x64",
                    DisplayLabel = "Windows Release Installer (Nepi.DNS.Setup.exe)",
                    Architecture = ArchitectureType.X64,
                    ExpectedFileName = "Nepi.DNS.Setup.exe"
                }
            },
            ExpectAuthenticodeSignature = false, // Community GitHub release may be unsigned; warn transparently
            InstallCommand = new InstallCommandSpec { SilentArgs = "/S", InteractiveArgs = "", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "Non-Commercial License",
                Classification = LicenseClassification.NonCommercialOnly,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                RedistributionPermitted = false,
                LicenseUrl = "https://github.com/Nepimeshi/nepi-dns",
                Notes = "Nepi DNS carries a non-commercial license. Do NOT redistribute commercially or represent it as commercially redistributable."
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "Nepi DNS", "Nepi.DNS" },
                ExecutablePaths = new() { @"%LocalAppData%\Programs\nepi-dns\Nepi DNS.exe", @"%ProgramFiles%\Nepi DNS\Nepi DNS.exe" }
            }
        },

        // O. Phone Connectivity and USB Tethering — PdaNet+ (Windows & Android APK kept strictly separate!)
        new PackageManifest
        {
            Id = "pdanet-windows",
            Name = "PdaNet+ (Windows Desktop Client)",
            Publisher = "June Fabrics Technology Inc.",
            Version = "Latest Official",
            Description = "Official Windows desktop client required for PdaNet+ USB tethering and Wi-Fi Direct sharing from an Android phone.",
            Category = PackageCategory.PhoneConnectivity,
            PackageType = PackageType.ExeInstaller,
            CompanionPackageId = "pdanet-android-apk",
            Source = new SourceSpec
            {
                Adapter = "PdaNetOfficial",
                OfficialPageUrl = "https://pdanet.co/install/",
                AdapterParameter = "windows"
            },
            Variants = new() { new PackageVariant { VariantId = "windows", DisplayLabel = "Windows Client Installer (.exe)", Architecture = ArchitectureType.Any } },
            ExpectedSignaturePublisher = "June Fabrics",
            OfflineLimitationsNote = "Installs Windows USB/Wi-Fi tethering client offline. Requires the PdaNet+ Android companion app on the connected phone and an appropriate USB data cable.",
            SetupInstructions =
                "PdaNet+ Setup Instructions (Official: https://pdanet.co/help/inst.php):\n\n" +
                "1. Install this Windows client on the PC (accept virtual network adapter driver prompt if shown).\n" +
                "2. Install the matching PdaNet+ Android app on the phone (from Google Play or the separately stored official PdaNet+ Android APK).\n" +
                "3. Keep Windows client and Android companion versions synchronized — if either updates, update both.\n" +
                "4. USB Tethering Setup:\n" +
                "   - Enable Developer Options -> USB Debugging on Android.\n" +
                "   - Connect phone with a quality USB data cable (charge-only cables will not work).\n" +
                "   - Open PdaNet+ on Android, enable 'USB Tether', then click Connect USB in the Windows tray icon.\n" +
                "5. Wi-Fi Direct Setup:\n" +
                "   - Open PdaNet+ on Android -> enable 'WiFi Direct Hotspot'.\n" +
                "   - Connect Windows to the DIRECT-... Wi-Fi network using the shown password, then choose 'Connect WiFi' in Windows PdaNet+.\n" +
                "6. Compatibility Notice: Connection modes depend on Android version, phone manufacturer USB drivers, carrier policies, and the PC's Wi-Fi adapter.",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/VERYSILENT /NORESTART", InteractiveArgs = "", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "Freemium / Paid Full Version",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://pdanet.co/install/",
                Notes = "Free edition has periodic session limits; paid license unlocks full version."
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "PdaNet" },
                ExecutablePaths = new() { @"%ProgramFiles(x86)%\PdaNet for Android\PdaNetPC.exe", @"%ProgramFiles%\PdaNet for Android\PdaNetPC.exe" }
            }
        },
        new PackageManifest
        {
            Id = "pdanet-android-apk",
            Name = "PdaNet+ (Android Companion APK)",
            Publisher = "June Fabrics Technology Inc.",
            Version = "Latest Official",
            Description = "Official Android companion APK from pdanet.co/install/ stored separately from the Windows client. NEVER installed as a Windows app or pushed automatically to phones.",
            Category = PackageCategory.PhoneConnectivity,
            PackageType = PackageType.AndroidApk,
            CompanionPackageId = "pdanet-windows",
            Source = new SourceSpec
            {
                Adapter = "PdaNetOfficial",
                OfficialPageUrl = "https://pdanet.co/install/",
                AdapterParameter = "android"
            },
            Variants = new() { new PackageVariant { VariantId = "android-apk", DisplayLabel = "Official Android APK (.apk)", Architecture = ArchitectureType.Android } },
            ExpectAuthenticodeSignature = false,
            OfflineLimitationsNote = "Android package only. Transfer manually to the Android phone or install via Google Play. Nepi Deploy will never auto-push APKs or modify phone settings without explicit user action.",
            SetupInstructions =
                "PdaNet+ Android Companion APK Instructions:\n\n" +
                "- This file is an Android APK, NOT a Windows installer.\n" +
                "- Preferred option when online: Install PdaNet+ directly from Google Play on the Android phone.\n" +
                "- Offline option: Copy this verified official APK (downloaded from https://pdanet.co/install/) to the Android device via USB file transfer or SD card, then manually tap it on the phone to install.\n" +
                "- Always verify the Android APK version matches the PdaNet+ Windows Desktop Client version.",
            License = new LicenseInfo
            {
                LicenseType = "Freemium / Paid Full Version",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://pdanet.co/install/",
                Notes = "Downloaded strictly from official pdanet.co — never from unofficial APK mirrors."
            }
        }
    };
}
