using NepiDeploy.Core;
using NepiDeploy.Core.Models;

namespace NepiDeploy.Catalog;

/// <summary>
/// Complete built-in software catalog covering Categories A through O from the Nepi Deploy specification.
/// Every package has validated official sources, explicit licensing classification, and type-appropriate actions.
/// </summary>
public static partial class BuiltInCatalogDefinitions
{
    public static List<PackageManifest> BuildAll()
    {
        var list = new List<PackageManifest>();
        list.AddRange(BuildOfficeAndProductivity());
        list.AddRange(BuildBrowsersAndPdf());
        list.AddRange(BuildUtilitiesDownloadManagersAndRuntimes());
        list.AddRange(BuildHardwareMonitoringAndBenchmarks());
        list.AddRange(BuildDriversNetworkIsoTechnicianNepiPhone());
        return list;
    }

    private static List<PackageManifest> BuildOfficeAndProductivity() => new()
    {
        new PackageManifest
        {
            Id = "ms-office-365-apps",
            Name = "Microsoft 365 Apps (Current 2026 Channel)",
            Publisher = "Microsoft Corporation",
            Version = "Current Channel (2026 Builds)",
            Description = "Official Click-to-Run Microsoft 365 Apps deployed offline via Microsoft Office Deployment Tool (ODT). Separate from Office 2024 perpetual.",
            Category = PackageCategory.Office,
            PackageType = PackageType.OfficeDeploymentTool,
            Source = new SourceSpec
            {
                Adapter = "MicrosoftOdt",
                OfficialPageUrl = "https://www.microsoft.com/en-us/download/details.aspx?id=49117",
                AdapterParameter = "O365ProPlusRetail|Current"
            },
            AvailableLanguages = new() { "en-US", "es-ES", "fr-FR", "de-DE", "pt-BR", "ar-SA", "tr-TR", "ja-JP", "zh-CN" },
            AvailableEditions = new() { "O365ProPlusRetail", "O365BusinessRetail", "O365HomePremRetail" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit (x64)", Architecture = ArchitectureType.X64, Edition = "O365ProPlusRetail" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit (x86)", Architecture = ArchitectureType.X86, Edition = "O365ProPlusRetail" }
            },
            ExpectedSignaturePublisher = "Microsoft Corporation",
            RequiresOnlineActivation = true,
            ActivationRequirements = "Valid Microsoft 365 subscription sign-in required after offline deployment.",
            OfflineLimitationsNote = "Installs completely offline from local ODT source; user account sign-in is required later for subscription activation.",
            License = new LicenseInfo
            {
                LicenseType = "Commercial Subscription",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                SubscriptionRequired = true,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.microsoft.com/en-us/microsoft-365/business/compare-all-microsoft-365-business-products",
                Notes = "Requires valid organizational or personal Microsoft 365 subscription."
            },
            Verification = new VerificationRule { CheckOfficeClickToRun = true, OfficeProductId = "O365ProPlusRetail" }
        },
        new PackageManifest
        {
            Id = "ms-office-2024",
            Name = "Microsoft Office 2024 / LTSC 2024",
            Publisher = "Microsoft Corporation",
            Version = "2024 (Perpetual / LTSC)",
            Description = "Official Microsoft Office 2024 & Office LTSC 2024 Click-to-Run offline deployment via Microsoft Office Deployment Tool.",
            Category = PackageCategory.Office,
            PackageType = PackageType.OfficeDeploymentTool,
            Source = new SourceSpec
            {
                Adapter = "MicrosoftOdt",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/microsoft-365-apps/deploy/office-deployment-tool-configuration-options",
                AdapterParameter = "ProPlus2024Volume|PerpetualVL2024"
            },
            AvailableLanguages = new() { "en-US", "es-ES", "fr-FR", "de-DE", "pt-BR", "ar-SA", "tr-TR", "ja-JP", "zh-CN" },
            AvailableEditions = new() { "ProPlus2024Volume", "Standard2024Volume", "HomeBusiness2024Retail", "Home2024Retail" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit (x64)", Architecture = ArchitectureType.X64, Edition = "ProPlus2024Volume" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit (x86)", Architecture = ArchitectureType.X86, Edition = "ProPlus2024Volume" }
            },
            ExpectedSignaturePublisher = "Microsoft Corporation",
            RequiresOnlineActivation = true,
            ActivationRequirements = "Valid MAK/KMS volume license or retail Microsoft license required.",
            OfflineLimitationsNote = "Complete offline installation from local ODT content; legitimate license activation required separately.",
            License = new LicenseInfo
            {
                LicenseType = "Commercial Perpetual / Volume License",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.microsoft.com/licensing/terms",
                Notes = "Authorized volume or retail license required. Never use unauthorized KMS emulators or cracks."
            },
            Verification = new VerificationRule { CheckOfficeClickToRun = true, OfficeProductId = "ProPlus2024Volume" }
        },
        new PackageManifest
        {
            Id = "ms-office-2021",
            Name = "Microsoft Office 2021 / LTSC 2021",
            Publisher = "Microsoft Corporation",
            Version = "2021 (LTSC / Retail)",
            Description = "Microsoft Office 2021 and Office LTSC 2021 offline deployment via official Microsoft ODT.",
            Category = PackageCategory.Office,
            PackageType = PackageType.OfficeDeploymentTool,
            Source = new SourceSpec
            {
                Adapter = "MicrosoftOdt",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/microsoft-365-apps/deploy/office-deployment-tool-configuration-options",
                AdapterParameter = "ProPlus2021Volume|PerpetualVL2021"
            },
            AvailableLanguages = new() { "en-US", "es-ES", "fr-FR", "de-DE", "pt-BR", "ar-SA", "tr-TR" },
            AvailableEditions = new() { "ProPlus2021Volume", "Standard2021Volume", "HomeBusiness2021Retail" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit (x64)", Architecture = ArchitectureType.X64, Edition = "ProPlus2021Volume" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit (x86)", Architecture = ArchitectureType.X86, Edition = "ProPlus2021Volume" }
            },
            ExpectedSignaturePublisher = "Microsoft Corporation",
            RequiresOnlineActivation = true,
            ActivationRequirements = "Valid Microsoft Office 2021 retail or volume license required.",
            License = new LicenseInfo
            {
                LicenseType = "Commercial Perpetual / Volume License",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.microsoft.com/licensing/terms"
            },
            Verification = new VerificationRule { CheckOfficeClickToRun = true, OfficeProductId = "ProPlus2021Volume" }
        },
        new PackageManifest
        {
            Id = "ms-office-2019",
            Name = "Microsoft Office 2019 (End of Support — Oct 2025)",
            Publisher = "Microsoft Corporation",
            Version = "2019 (EOL)",
            Description = "Legacy Office 2019 deployment via ODT or Import Existing Authorized Installer. Security support ended October 2025.",
            Category = PackageCategory.Office,
            PackageType = PackageType.OfficeDeploymentTool,
            IsUnsupportedLegacy = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Microsoft Office 2019 reached End of Support in October 2025 and no longer receives security updates. Recommend Office 2024 LTSC or LibreOffice.",
            Source = new SourceSpec
            {
                Adapter = "MicrosoftOdt",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/lifecycle/products/microsoft-office-2019",
                AdapterParameter = "ProPlus2019Volume|PerpetualVL2019",
                ImportGuidance = "Use ODT or import existing authorized VLSC/retail media."
            },
            AvailableLanguages = new() { "en-US", "es-ES", "fr-FR", "de-DE" },
            AvailableEditions = new() { "ProPlus2019Volume", "Standard2019Volume", "HomeBusiness2019Retail" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit (x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit (x86)", Architecture = ArchitectureType.X86 }
            },
            RequiresOnlineActivation = true,
            ActivationRequirements = "Valid existing Office 2019 license required.",
            License = new LicenseInfo
            {
                LicenseType = "Legacy Commercial License (EOL)",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                PaidActivationRequired = true,
                LicenseUrl = "https://learn.microsoft.com/en-us/lifecycle/products/microsoft-office-2019",
                Notes = "Unsupported legacy product — security risk on internet-connected systems."
            },
            Verification = new VerificationRule { CheckOfficeClickToRun = true, OfficeProductId = "ProPlus2019Volume" }
        },
        new PackageManifest
        {
            Id = "ms-office-2016",
            Name = "Microsoft Office 2016 (End of Support — Import Only)",
            Publisher = "Microsoft Corporation",
            Version = "2016 (EOL)",
            Description = "Legacy Office 2016 (End of Support Oct 2025). Import your organization's existing official installation media.",
            Category = PackageCategory.Office,
            PackageType = PackageType.OfficeDeploymentTool,
            IsUnsupportedLegacy = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Microsoft Office 2016 is End of Support and receives no security updates. Import only from verified organizational media.",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/lifecycle/products/microsoft-office-2016",
                ImportOnly = true,
                ImportGuidance = "Historical release not served via current public CDN. Click 'Import Local Installer' to load your organization's official ISO/setup media."
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit (x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit (x86)", Architecture = ArchitectureType.X86 }
            },
            RequiresOnlineActivation = true,
            ActivationRequirements = "Valid existing Office 2016 license required.",
            License = new LicenseInfo
            {
                LicenseType = "Legacy Commercial License (EOL)",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                PaidActivationRequired = true,
                LicenseUrl = "https://learn.microsoft.com/en-us/lifecycle/products/microsoft-office-2016",
                Notes = "End of Support. No security updates."
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "Microsoft Office Professional Plus 2016", "Microsoft Office Standard 2016" } }
        },
        new PackageManifest
        {
            Id = "ms-office-2013",
            Name = "Microsoft Office 2013 (End of Support — Import Only)",
            Publisher = "Microsoft Corporation",
            Version = "2013 (EOL)",
            Description = "Historical Office 2013 (End of Support April 2023). Supported strictly via Import Existing Authorized Installer.",
            Category = PackageCategory.Office,
            PackageType = PackageType.OfficeDeploymentTool,
            IsUnsupportedLegacy = true,
            RequiresSafetyConfirmation = true,
            SafetyWarningMessage = "Microsoft Office 2013 reached End of Support in April 2023 and has unpatched security vulnerabilities.",
            Source = new SourceSpec
            {
                Adapter = "OfficialWebManual",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/lifecycle/products/microsoft-office-2013",
                ImportOnly = true,
                ImportGuidance = "Not available from official Microsoft public channels. Use 'Import Local Installer' with legitimate archived media."
            },
            Variants = new()
            {
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit (x86)", Architecture = ArchitectureType.X86 },
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit (x64)", Architecture = ArchitectureType.X64 }
            },
            RequiresOnlineActivation = true,
            ActivationRequirements = "Valid existing Office 2013 license required.",
            License = new LicenseInfo
            {
                LicenseType = "Legacy Commercial License (EOL)",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                PaidActivationRequired = true,
                LicenseUrl = "https://learn.microsoft.com/en-us/lifecycle/products/microsoft-office-2013",
                Notes = "End of Support since April 2023."
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "Microsoft Office Professional Plus 2013", "Microsoft Office Standard 2013" } }
        },
        new PackageManifest
        {
            Id = "ms-project",
            Name = "Microsoft Project (2024 / 2021 / Online Desktop)",
            Publisher = "Microsoft Corporation",
            Version = "2024 LTSC / 2021",
            Description = "Microsoft Project Professional/Standard deployed offline using Microsoft Office Deployment Tool.",
            Category = PackageCategory.Office,
            PackageType = PackageType.OfficeDeploymentTool,
            Source = new SourceSpec
            {
                Adapter = "MicrosoftOdt",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/microsoft-365-apps/deploy/office-deployment-tool-configuration-options",
                AdapterParameter = "ProjectPro2024Volume|PerpetualVL2024"
            },
            AvailableEditions = new() { "ProjectPro2024Volume", "ProjectStd2024Volume", "ProjectPro2021Volume", "ProjectProRetail" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit (x64)", Architecture = ArchitectureType.X64, Edition = "ProjectPro2024Volume" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit (x86)", Architecture = ArchitectureType.X86, Edition = "ProjectPro2024Volume" }
            },
            RequiresOnlineActivation = true,
            ActivationRequirements = "Valid Microsoft Project license required.",
            License = new LicenseInfo
            {
                LicenseType = "Commercial License",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                CommercialUsePermitted = true,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.microsoft.com/licensing/terms"
            },
            Verification = new VerificationRule { CheckOfficeClickToRun = true, OfficeProductId = "ProjectPro2024Volume" }
        },
        new PackageManifest
        {
            Id = "ms-visio",
            Name = "Microsoft Visio (2024 / 2021 / Plan 2)",
            Publisher = "Microsoft Corporation",
            Version = "2024 LTSC / 2021",
            Description = "Microsoft Visio Professional/Standard deployed offline using Microsoft Office Deployment Tool.",
            Category = PackageCategory.Office,
            PackageType = PackageType.OfficeDeploymentTool,
            Source = new SourceSpec
            {
                Adapter = "MicrosoftOdt",
                OfficialPageUrl = "https://learn.microsoft.com/en-us/microsoft-365-apps/deploy/office-deployment-tool-configuration-options",
                AdapterParameter = "VisioPro2024Volume|PerpetualVL2024"
            },
            AvailableEditions = new() { "VisioPro2024Volume", "VisioStd2024Volume", "VisioPro2021Volume", "VisioProRetail" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit (x64)", Architecture = ArchitectureType.X64, Edition = "VisioPro2024Volume" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit (x86)", Architecture = ArchitectureType.X86, Edition = "VisioPro2024Volume" }
            },
            RequiresOnlineActivation = true,
            ActivationRequirements = "Valid Microsoft Visio license required.",
            License = new LicenseInfo
            {
                LicenseType = "Commercial License",
                Classification = LicenseClassification.PaidCommercialLicenseRequired,
                CommercialUsePermitted = true,
                PaidActivationRequired = true,
                LicenseUrl = "https://www.microsoft.com/licensing/terms"
            },
            Verification = new VerificationRule { CheckOfficeClickToRun = true, OfficeProductId = "VisioPro2024Volume" }
        },
        new PackageManifest
        {
            Id = "libreoffice",
            Name = "LibreOffice",
            Publisher = "The Document Foundation",
            Version = "Latest Stable",
            Description = "Full offline open-source office suite (Writer, Calc, Impress, Draw, Base) — zero activation required.",
            Category = PackageCategory.Office,
            PackageType = PackageType.MsiInstaller,
            Source = new SourceSpec
            {
                Adapter = "LibreOfficeOfficial",
                OfficialPageUrl = "https://www.libreoffice.org/download/download-libreoffice/"
            },
            AvailableLanguages = new() { "Multi" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit MSI (x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit MSI (x86)", Architecture = ArchitectureType.X86 }
            },
            ExpectedSignaturePublisher = "The Document Foundation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/qn /norestart ALLUSERS=1", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "MPL-2.0 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://www.libreoffice.org/about-us/licenses/"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "LibreOffice" },
                ExecutablePaths = new() { @"%ProgramFiles%\LibreOffice\program\soffice.exe" }
            }
        }
    };

    private static List<PackageManifest> BuildBrowsersAndPdf() => new()
    {
        new PackageManifest
        {
            Id = "google-chrome-enterprise",
            Name = "Google Chrome Enterprise (Offline MSI)",
            Publisher = "Google LLC",
            Version = "Latest Enterprise",
            Description = "Full offline Google Chrome Enterprise standalone MSI installer for school and corporate deployment.",
            Category = PackageCategory.Browsers,
            PackageType = PackageType.MsiInstaller,
            Source = new SourceSpec
            {
                Adapter = "DirectUrl",
                OfficialPageUrl = "https://chromeenterprise.google/download/",
                DirectDownloadUrl = "https://dl.google.com/dl/chrome/install/googlechromestandaloneenterprise64.msi"
            },
            AvailableLanguages = new() { "Multi" },
            Variants = new()
            {
                new PackageVariant
                {
                    VariantId = "x64",
                    DisplayLabel = "Enterprise MSI (x64)",
                    Architecture = ArchitectureType.X64,
                    DownloadUrlOverride = "https://dl.google.com/dl/chrome/install/googlechromestandaloneenterprise64.msi",
                    ExpectedFileName = "GoogleChromeStandaloneEnterprise64.msi"
                },
                new PackageVariant
                {
                    VariantId = "x86",
                    DisplayLabel = "Enterprise MSI (x86)",
                    Architecture = ArchitectureType.X86,
                    DownloadUrlOverride = "https://dl.google.com/dl/chrome/install/googlechromestandaloneenterprise.msi",
                    ExpectedFileName = "GoogleChromeStandaloneEnterprise.msi"
                }
            },
            ExpectedSignaturePublisher = "Google LLC",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/qn /norestart", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "Google Chrome Enterprise Terms (Freeware)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://www.google.com/chrome/terms/"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "Google Chrome" },
                ExecutablePaths = new() { @"%ProgramFiles%\Google\Chrome\Application\chrome.exe", @"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe" }
            }
        },
        new PackageManifest
        {
            Id = "mozilla-firefox",
            Name = "Mozilla Firefox (Full Offline Installer)",
            Publisher = "Mozilla Corporation",
            Version = "Latest Release",
            Description = "Full offline Firefox installer resolved dynamically from Mozilla Product Details API.",
            Category = PackageCategory.Browsers,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "MozillaFirefox",
                OfficialPageUrl = "https://www.mozilla.org/firefox/all/",
                AdapterParameter = "release"
            },
            AvailableLanguages = new() { "en-US", "es-ES", "fr", "de", "pt-BR", "ar", "tr", "ja" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Offline EXE (x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit Offline EXE (x86)", Architecture = ArchitectureType.X86 },
                new PackageVariant { VariantId = "arm64", DisplayLabel = "ARM64 Offline EXE", Architecture = ArchitectureType.Arm64 }
            },
            ExpectedSignaturePublisher = "Mozilla Corporation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/S", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "MPL-2.0 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://www.mozilla.org/en-US/MPL/2.0/"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "Mozilla Firefox" },
                ExecutablePaths = new() { @"%ProgramFiles%\Mozilla Firefox\firefox.exe" }
            }
        },
        new PackageManifest
        {
            Id = "mozilla-firefox-esr",
            Name = "Mozilla Firefox ESR (Extended Support Release)",
            Publisher = "Mozilla Corporation",
            Version = "Latest ESR",
            Description = "Long-term stability Extended Support Release designed for schools, labs, and organizations.",
            Category = PackageCategory.Browsers,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "MozillaFirefox",
                OfficialPageUrl = "https://www.mozilla.org/firefox/all/#product-desktop-esr",
                AdapterParameter = "esr"
            },
            AvailableLanguages = new() { "en-US", "es-ES", "fr", "de", "pt-BR", "ar", "tr" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit ESR Offline EXE", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit ESR Offline EXE", Architecture = ArchitectureType.X86 }
            },
            ExpectedSignaturePublisher = "Mozilla Corporation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/S", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "MPL-2.0 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://www.mozilla.org/en-US/MPL/2.0/"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "Mozilla Firefox" },
                ExecutablePaths = new() { @"%ProgramFiles%\Mozilla Firefox\firefox.exe" }
            }
        },
        new PackageManifest
        {
            Id = "microsoft-edge-enterprise",
            Name = "Microsoft Edge Enterprise (Offline MSI)",
            Publisher = "Microsoft Corporation",
            Version = "Latest Stable",
            Description = "Official Microsoft Edge for Business full offline MSI package.",
            Category = PackageCategory.Browsers,
            PackageType = PackageType.MsiInstaller,
            Source = new SourceSpec
            {
                Adapter = "MicrosoftEdgeEnterprise",
                OfficialPageUrl = "https://www.microsoft.com/en-us/edge/business/download"
            },
            AvailableLanguages = new() { "Multi" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "Enterprise MSI (x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x86", DisplayLabel = "Enterprise MSI (x86)", Architecture = ArchitectureType.X86 },
                new PackageVariant { VariantId = "arm64", DisplayLabel = "Enterprise MSI (ARM64)", Architecture = ArchitectureType.Arm64 }
            },
            ExpectedSignaturePublisher = "Microsoft Corporation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/qn /norestart", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "Microsoft Software License Terms",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                LicenseUrl = "https://www.microsoft.com/en-us/edge/business"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "Microsoft Edge" },
                ExecutablePaths = new() { @"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe" }
            }
        },
        new PackageManifest
        {
            Id = "adobe-acrobat-reader",
            Name = "Adobe Acrobat Reader DC (Offline)",
            Publisher = "Adobe Inc.",
            Version = "Continuous Track",
            Description = "Official Adobe Acrobat Reader DC full offline MUI installer resolved via Microsoft winget-pkgs from Adobe's official CDN (ardownload3.adobe.com) with authoritative SHA-256 verification.",
            Category = PackageCategory.PDF,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "WingetManifest",
                OfficialPageUrl = "https://www.adobe.com/devnet-docs/acrobatetk/tools/ReleaseNotes/",
                AdapterParameter = "manifests/a/Adobe/Acrobat/Reader/64-bit",
                ImportGuidance = "Automatically fetches the full offline Adobe Acrobat Reader installer from Adobe's CDN with SHA-256 verification. Manual import also remains available."
            },
            AvailableLanguages = new() { "en-US", "Multi" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit Offline MUI Installer", Architecture = ArchitectureType.X64, DownloadUrlOverride = "manifests/a/Adobe/Acrobat/Reader/64-bit" },
                new PackageVariant { VariantId = "x86", DisplayLabel = "32-bit Offline MUI Installer", Architecture = ArchitectureType.X86, DownloadUrlOverride = "manifests/a/Adobe/Acrobat/Reader/32-bit" }
            },
            ExpectedSignaturePublisher = "Adobe Inc.",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/sAll /rs /rps /msi EULA_ACCEPT=YES", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "Adobe Freeware / Redistribution License",
                Classification = LicenseClassification.FreeWithRestrictions,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = false,
                LicenseUrl = "https://www.adobe.com/legal/licenses-terms.html",
                Notes = "Free to use in business; external redistribution requires Adobe's free distribution agreement."
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "Adobe Acrobat", "Adobe Acrobat Reader" },
                ExecutablePaths = new() { @"%ProgramFiles%\Adobe\Acrobat DC\Acrobat\Acrobat.exe", @"%ProgramFiles(x86)%\Adobe\Acrobat Reader DC\Reader\AcroRd32.exe" }
            }
        },
        new PackageManifest
        {
            Id = "sumatrapdf",
            Name = "SumatraPDF",
            Publisher = "Krzysztof Kowalczyk",
            Version = "Latest Stable",
            Description = "Ultra-lightweight, fast PDF, eBook, DjVu, and XPS viewer ideal for older DDR3/4GB school PCs.",
            Category = PackageCategory.PDF,
            PackageType = PackageType.ExeInstaller,
            Source = new SourceSpec
            {
                Adapter = "SumatraPdfOfficial",
                OfficialPageUrl = "https://www.sumatrapdfreader.org/download-free-pdf-viewer"
            },
            AvailableLanguages = new() { "Multi" },
            Variants = new()
            {
                new PackageVariant { VariantId = "x64-installer", DisplayLabel = "64-bit Installer (x64)", Architecture = ArchitectureType.X64 },
                new PackageVariant { VariantId = "x64-portable", DisplayLabel = "64-bit Portable ZIP", Architecture = ArchitectureType.X64 }
            },
            ExpectedSignaturePublisher = "Krzysztof Kowalczyk",
            InstallCommand = new InstallCommandSpec { SilentArgs = "-s -all-users", RequiresElevation = true, PortableEntryExecutable = "SumatraPDF*.exe" },
            License = new LicenseInfo
            {
                LicenseType = "GPLv3 (Open Source)",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://github.com/sumatrapdfreader/sumatrapdf/blob/master/COPYING"
            },
            Verification = new VerificationRule
            {
                UninstallDisplayNames = new() { "SumatraPDF" },
                ExecutablePaths = new() { @"%ProgramFiles%\SumatraPDF\SumatraPDF.exe" }
            }
        },
        new PackageManifest
        {
            Id = "libreoffice-pdf-doc",
            Name = "LibreOffice (Document & PDF Suite)",
            Publisher = "The Document Foundation",
            Version = "Latest Stable",
            Description = "Full offline document editing, PDF export, and LibreOffice Draw PDF annotation.",
            Category = PackageCategory.PDF,
            PackageType = PackageType.MsiInstaller,
            Source = new SourceSpec
            {
                Adapter = "LibreOfficeOfficial",
                OfficialPageUrl = "https://www.libreoffice.org/download/"
            },
            Variants = new() { new PackageVariant { VariantId = "x64", DisplayLabel = "64-bit MSI", Architecture = ArchitectureType.X64 } },
            ExpectedSignaturePublisher = "The Document Foundation",
            InstallCommand = new InstallCommandSpec { SilentArgs = "/qn /norestart ALLUSERS=1", RequiresElevation = true },
            License = new LicenseInfo
            {
                LicenseType = "MPL-2.0",
                Classification = LicenseClassification.FreeForCommercialUse,
                PersonalUsePermitted = true,
                CommercialUsePermitted = true,
                RedistributionPermitted = true,
                LicenseUrl = "https://www.libreoffice.org/about-us/licenses/"
            },
            Verification = new VerificationRule { UninstallDisplayNames = new() { "LibreOffice" } }
        }
    };
}
