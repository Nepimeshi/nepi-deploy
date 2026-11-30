using NepiDeploy.Core;
using NepiDeploy.Core.Models;

namespace NepiDeploy.Catalog;

public static partial class BuiltInCatalogDefinitions
{
    private static List<PackageManifest> BuildUtilitiesDownloadManagersAndRuntimes() => new()
    {
        // D. Essential Windows Utilities
        new PackageManifest
        {
            Id = "7zip",
            Name = "7-Zip",
            Publisher = "Igor Pavlov",
            Version = "Latest",
            Description = "High-compression open-source file archiver (7z, ZIP, RAR, TAR, ISO extraction).",
            Category = PackageCategory.Utilities,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "SevenZipOfficial",
                OfficialPageUrl = "https://www.7-zip.org/download.html"
            },
            AvailableLanguages = new() { "Multi" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit EXE (x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit EXE (x86)", Architecture = ArchitectureType.X86 },
                new PackageVariant { VariantId = "arm64", DisplayLabel = "ARM64 EXE", Architecture = ArchitectureType.Arm64 }
            },
            ExpectAuthenticodeSignature = false, // 7-Zip official releases by Igor Pavlov are historically unsigned; warn transparently
            InstallCommand = new InstallCommandSpec { SilentArgs = "/S", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "GNU LGPL + BSD",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://www.7-zip.org/license.txt"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "7-Zip" },
                ExecutablePaths = new() { @"%ProgramFiles%\7-Zip\7zFM.exe" }
            }
        },
        new PackageManifest
        {
            Id = "vlc",
            Name = "VLC Media Player",
            Publisher = "VideoLAN",
            Version = "Latest",
            Description = "Universal offline multimedia player supporting nearly all audio and video codecs.",
            Category = PackageCategory.Utilities,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "VlcOfficial",
                OfficialPageUrl = "https://www.videolan.org/vlc/download-windows.html"
            },
            AvailableLanguages = new() { "Multi" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit EXE (x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit EXE (x86)", Architecture = ArchitectureType.X86 }
            },
            ExpectedSignaturePublisher = "VideoLAN",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/L=1033 /S", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "GPLv2+ (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://www.videolan.org/legal.html"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "VLC media player" },
                ExecutablePaths = new() { @"%ProgramFiles%\VideoLAN\VLC\vlc.exe" }
            }
        },
        new PackageManifest
        {
            Id = "notepadplusplus",
            Name = "Notepad++",
            Publisher = "Don Ho",
            Version = "Latest",
            Description = "Fast native source code and plain-text editor with syntax highlighting and plugin ecosystem.",
            Category = PackageCategory.Utilities,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://notepad-plus-plus.org/downloads/",
                GitHubOwner = "notepad-plus-plus",
                GitHubRepo = "notepad-plus-plus",
                GitHubAssetPattern = @"^npp\..*\.Installer\.x64\.exe$",
                GitHubChecksumPattern = @"sha256"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Installer", Architecture = ArchitectureType.X64, GitHubAssetPatternOverride = @"^npp\..*\.Installer\.x64\.exe$" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit Installer", Architecture = ArchitectureType.X86, GitHubAssetPatternOverride = @"^npp\..*\.Installer\.exe$" },
                new PackageVariant { VariantId = "arm64", DisplayLabel = "ARM64 Installer", Architecture = ArchitectureType.Arm64, GitHubAssetPatternOverride = @"^npp\..*\.Installer\.arm64\.exe$" }
            },
            ExpectedSignaturePublisher = "Notepad++",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/S", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "GPLv3 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/notepad-plus-plus/notepad-plus-plus/blob/master/LICENSE"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "Notepad++" },
                ExecutablePaths = new() { @"%ProgramFiles%\Notepad++\notepad++.exe" }
            }
        },
        new PackageManifest
        {
            Id = "everything-search",
            Name = "Everything Search",
            Publisher = "voidtools",
            Version = "Latest",
            Description = "Instant NTFS file and folder search utility with minimal memory usage.",
            Category = PackageCategory.Utilities,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "VoidtoolsEverything",
                OfficialPageUrl = "https://www.voidtools.com/downloads/"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Installer", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit Installer", Architecture = ArchitectureType.X86 }
            },
            ExpectedSignaturePublisher = "voidtools",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/S", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "MIT-style Freeware",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://www.voidtools.com/License.txt"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "Everything" },
                ExecutablePaths = new() { @"%ProgramFiles%\Everything\Everything.exe" }
            }
        },
        new PackageManifest
        {
            Id = "sharex",
            Name = "ShareX",
            Publisher = "ShareX Team",
            Version = "Latest",
            Description = "Open-source screen capture, annotation, OCR, and productivity tool.",
            Category = PackageCategory.Utilities,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://getsharex.com/",
                GitHubOwner = "ShareX",
                GitHubRepo = "ShareX",
                GitHubAssetPattern = @"^ShareX-.*-setup\.exe$"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "Setup EXE (x64)", Architecture = ArchitectureType.X64, GitHubAssetPatternOverride = @"^ShareX-.*-setup\.exe$" },
                new PackageVariant { VariantId = "portable", DisplayLabel = "Portable ZIP", Architecture = ArchitectureType.X64, GitHubAssetPatternOverride = @"^ShareX-.*-portable\.zip$" }
            },
            InstallCommand = new InstallCommandSpec { SilentArgs = "/VERYSILENT /NORESTART", RequiresElevation = true, PortableEntryExecutable = "ShareX.exe" },
            License = new LicenseInfo
            {
                LicenseType = "GPLv3 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/ShareX/ShareX/blob/master/LICENSE.txt"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "ShareX" },
                ExecutablePaths = new() { @"%ProgramFiles%\ShareX\ShareX.exe" }
            }
        },
        new PackageManifest
        {
            Id = "microsoft-powertoys",
            Name = "Microsoft PowerToys",
            Publisher = "Microsoft Corporation",
            Version = "Latest",
            Description = "Official Microsoft power-user utilities (FancyZones, PowerRename, Text Extractor, Color Picker).",
            Category = PackageCategory.Utilities,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://github.com/microsoft/PowerToys/releases",
                GitHubOwner = "microsoft",
                GitHubRepo = "PowerToys",
                GitHubAssetPattern = @"^PowerToysSetup-.*-x64\.exe$"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Setup EXE", Architecture = ArchitectureType.X64, GitHubAssetPatternOverride = @"^PowerToysSetup-.*-x64\.exe$" },
                new PackageVariant { VariantId = "arm64", DisplayLabel = "ARM64 Setup EXE", Architecture = ArchitectureType.Arm64, GitHubAssetPatternOverride = @"^PowerToysSetup-.*-arm64\.exe$" }
            },
            ExpectedSignaturePublisher = "Microsoft Corporation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "--silent --norestart", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "MIT (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/microsoft/PowerToys/blob/main/LICENSE"
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "PowerToys" } }
        },
        new PackageManifest
        {
            Id = "windows-terminal",
            Name = "Windows Terminal",
            Publisher = "Microsoft Corporation",
            Version = "Latest",
            Description = "Modern tabbed terminal for PowerShell, Command Prompt, and SSH.",
            Category = PackageCategory.Utilities,
            PackageType = PackageType.MsixPackage,
            Source = new SourceSpec
            {
                Adapter = "GitHubRelease",
                OfficialPageUrl = "https://github.com/microsoft/terminal/releases",
                GitHubOwner = "microsoft",
                GitHubRepo = "terminal",
                GitHubAssetPattern = @"^Microsoft\.WindowsTerminal_.*_8wekyb3d8bbwe\.msixbundle$"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "msix", DisplayLabel = "MSIX Bundle (x64/ARM64)", Architecture = ArchitectureType.Any, GitHubAssetPatternOverride = @"^Microsoft\.WindowsTerminal_.*\.msixbundle$" },
                new PackageVariant { VariantId = "portable-x64", DisplayLabel = "Portable ZIP (x64)", Architecture = ArchitectureType.X64, GitHubAssetPatternOverride = @"^Microsoft\.WindowsTerminal_.*_x64\.zip$" }
            },
            ExpectedSignaturePublisher = "Microsoft Corporation",
            InstallCommand = new InstallCommandSpec { RequiresElevation = false, PortableEntryExecutable = "WindowsTerminal.exe" },
            License = new LicenseInfo
            {
                LicenseType = "MIT (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/microsoft/terminal/blob/main/LICENSE"
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "Windows Terminal" } }
        },

        // E. Download Managers
        new PackageManifest
        {
            Id = "idm",
            Name = "Internet Download Manager (IDM)",
            Publisher = "Tonec Inc.",
            Version = "Latest Official",
            Description = "Official legitimate Internet Download Manager installer. Commercial software requiring a valid paid license after trial.",
            Category = PackageCategory.DownloadManagers,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://www.internetdownloadmanager.com/",
                DirectDownloadUrl = "https://download.internetdownloadmanager.com/idman642build25.exe",
                ImportGuidance = "Downloads the official Tonec installer or import a newer official installer from internetdownloadmanager.com. Never use cracks or patches."
            },
            Variants = new() { new PackageVariant { VariantId = "x86-x64", DisplayLabel = "Official Windows Installer", Architecture = ArchitectureType.Any, ExpectedFileName = "idman_setup.exe" } },
            ExpectedSignaturePublisher = "Tonec",
            RequiresOnlineActivation = true,
            ActivationRequirements = "30-day trial; requires valid commercial license registration for ongoing use.",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/skipdlgs", SupportsSilentInstall = true, RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "Commercial Shareware",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                PersonalUsePermitted = false,
                CommercialUsePermitted = false,
                RedistributionPermitted = false,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.internetdownloadmanager.com/register/new_faq/register1.html",
                Notes = "Commercial software. Valid paid license required per computer. Nepi Deploy never includes cracks, patches, or license bypasses."
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "Internet Download Manager" },
                ExecutablePaths = new() { @"%ProgramFiles(x86)%\Internet Download Manager\IDMan.exe" }
            }
        },
        new PackageManifest
        {
            Id = "fdm",
            Name = "Free Download Manager (FDM)",
            Publisher = "Softdeluxe",
            Version = "Latest",
            Description = "Full-featured download manager and accelerator supporting HTTP, HTTPS, and resumable transfers.",
            Category = PackageCategory.DownloadManagers,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://www.freedownloadmanager.org/",
                DirectDownloadUrl = "https://files2.freedownloadmanager.org/6/latest/fdm_x64_setup.exe"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Setup EXE", Architecture = ArchitectureType.X64, DownloadUrlOverride = "https://files2.freedownloadmanager.org/6/latest/fdm_x64_setup.exe", ExpectedFileName = "fdm_x64_setup.exe" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit Setup EXE", Architecture = ArchitectureType.X86, DownloadUrlOverride = "https://files2.freedownloadmanager.org/6/latest/fdm_x86_setup.exe", ExpectedFileName = "fdm_x86_setup.exe" }
            },
            ExpectedSignaturePublisher = "Softdeluxe",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/VERYSILENT /NORESTART", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "Freeware (Proprietary)",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://www.freedownloadmanager.org/terms.htm",
                Notes = "Review Softdeluxe terms for organizational deployment."
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "Free Download Manager" },
                ExecutablePaths = new() { @"%ProgramFiles%\Softdeluxe\Free Download Manager\fdm.exe" }
            }
        },

        // F. Windows Runtimes & Dependencies
        new PackageManifest
        {
            Id = "vcredist-2015-2022",
            Name = "Microsoft Visual C++ 2015–2022 Redistributable",
            Publisher = "Microsoft Corporation",
            Version = "Latest Supported (v14)",
            Description = "Official Microsoft VC++ runtime required by C/C++ Windows applications and games.",
            Category = PackageCategory.Runtimes,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist/",
                DirectDownloadUrl = "https://aka.ms/vs/17/release/vc_redist.x64.exe"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit (x64)", Architecture = ArchitectureType.X64, DownloadUrlOverride = "https://aka.ms/vs/17/release/vc_redist.x64.exe", ExpectedFileName = "vc_redist.x64.exe" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit (x86)", Architecture = ArchitectureType.X86, DownloadUrlOverride = "https://aka.ms/vs/17/release/vc_redist.x86.exe", ExpectedFileName = "vc_redist.x86.exe" },
                new PackageVariant { VariantId = "arm64", DisplayLabel = "ARM64", Architecture = ArchitectureType.Arm64, DownloadUrlOverride = "https://aka.ms/vs/17/release/vc_redist.arm64.exe", ExpectedFileName = "vc_redist.arm64.exe" }
            },
            ExpectedSignaturePublisher = "Microsoft Corporation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/install /quiet /norestart", RequiresElevation = true, MayRequireReboot = true },
            License = new LicenseInfo
            {
                LicenseType = "Microsoft Redistributable License",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist/"
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "Microsoft Visual C++ 2015-2022 Redistributable", "Microsoft Visual C++ 2022" } }
        },
        new PackageManifest
        {
            Id = "dotnet-desktop-runtime-8",
            Name = ".NET 8.0 Desktop Runtime (LTS)",
            Publisher = "Microsoft Corporation",
            Version = "8.0 LTS",
            Description = "Long-Term Support .NET 8.0 Desktop Runtime (Windows Forms & WPF).",
            Category = PackageCategory.Runtimes,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "DotNetRuntimeOfficial",
                OfficialPageUrl = "https://dotnet.microsoft.com/download/dotnet/8.0",
                AdapterParameter = "8.0"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Desktop Runtime", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit Desktop Runtime", Architecture = ArchitectureType.X86 },
                new PackageVariant { VariantId = "arm64", DisplayLabel = "ARM64 Desktop Runtime", Architecture = ArchitectureType.Arm64 }
            },
            ExpectedSignaturePublisher = "Microsoft Corporation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/install /quiet /norestart", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "MIT (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/dotnet/runtime/blob/main/LICENSE.TXT"
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "Microsoft Windows Desktop Runtime - 8.0" } }
        },
        new PackageManifest
        {
            Id = "directx-enduser-runtime",
            Name = "DirectX End-User Runtimes (June 2010 Offline)",
            Publisher = "Microsoft Corporation",
            Version = "9.29.1974",
            Description = "Legacy DirectX 9.0c / D3DX offline redistributable for older engineering, educational, and 3D software.",
            Category = PackageCategory.Runtimes,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://www.microsoft.com/en-us/download/details.aspx?id=8109",
                DirectDownloadUrl = "https://download.microsoft.com/download/8/4/A/84A35BF1-DAFE-4AE8-82AF-AD2AE20B6B14/directx_Jun2010_redist.exe"
            },
            Variants = new() { new PackageVariant { VariantId = "any", DisplayLabel = "Full Offline Redistributable", Architecture = ArchitectureType.Any, ExpectedFileName = "directx_Jun2010_redist.exe" } },
            ExpectedSignaturePublisher = "Microsoft Corporation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/Q /T:\"%TEMP%\\dxredist\"", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "Microsoft Redistributable License",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://www.microsoft.com/en-us/download/details.aspx?id=8109"
            },
            Verification = new VerificationRule { ExecutablePaths = new() { @"%SystemRoot%\System32\d3dx9_43.dll" } }
        },
        new PackageManifest
        {
            Id = "java-temurin-21",
            Name = "Eclipse Temurin Java 21 LTS (JRE)",
            Publisher = "Eclipse Adoptium",
            Version = "21 LTS",
            Description = "Open-source production-ready OpenJDK 21 LTS Windows MSI with authoritative SHA-256 verification via Adoptium API.",
            Category = PackageCategory.Runtimes,
            PackageType = PackageType.MsiInstaller,
            Source = new SourceSpec
            {
                Adapter = "AdoptiumTemurin",
                OfficialPageUrl = "https://adoptium.net/",
                AdapterParameter = "21|jre"
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit MSI (x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit MSI (x86)", Architecture = ArchitectureType.X86 }
            },
            ExpectedSignaturePublisher = "Eclipse.org Foundation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/qn /norestart ADDLOCAL=FeatureMain,FeatureEnvironment,FeatureJarFileRunWith", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "GPLv2 with Classpath Exception",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://adoptium.net/about/"
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "Eclipse Temurin JRE" } }
        }
    };
}
