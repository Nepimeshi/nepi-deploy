# Nepi Deploy — Architecture & Security Reference

## Modular Assembly Separation

| Assembly | Responsibility |
|---|---|
| `NepiDeploy.Core` | Enums, structured manifest models, `PortableStorageManager`, Win32 `FileVerificationService` (SHA-256 + `WinVerifyTrust`), `MemoryProfileManager` (`GlobalMemoryStatusEx` + `EmptyWorkingSet`), streaming `PortableFileLogger`. |
| `NepiDeploy.Catalog` | Lazy-loaded JSON manifest repository (`Data/Catalog/*.json`), 15 built-in categories (A–O), search/filter/architecture/language/license queries. |
| `NepiDeploy.Download` | Resumable HTTP Range streaming engine, `.part` temp staging, atomic promotion after verification, modular `ISourceAdapter` registry (GitHub Releases, Mozilla, Adoptium, Microsoft ODT/Edge/.NET, PdaNet+, 7-Zip, VLC, SumatraPDF, LibreOffice, Everything, DirectUrl, Manual/Import). |
| `NepiDeploy.Hardware` | WMI/CIM & Registry hardware inspection (CPU, GPU + Hardware ID + Registry 64-bit VRAM, RAM SMBIOS DDR type/modules, Motherboard/BIOS, Storage + MSFT_PhysicalDisk + WMI SMART, OS + Activation), GPU compatibility checker, System Restore Point helper. |
| `NepiDeploy.Install` | Independent `InstallationVerifier` (Uninstall Registry, MSI ProductCode, Executable FileVersion, Office Click-to-Run, GPU Driver), `OfficeDeploymentManager` (ODT XML generator + local offline source deployer), `PackageExecutionRouter` (10 distinct `PackageType` handlers), persistent `SequentialInstallEngine`. |
| `NepiDeploy.Reporting` | Persistent install & diagnostic history (`History/*.json`), offline TXT / HTML / CSV report exporters (`Reports/`). |
| `NepiDeploy.App` | Native WinForms (.NET 8.0) Dark & Light UI, 10 views, Win32 dark title bar, `WM_DEVICECHANGE` USB monitor, zero background polling. |

## Adding Custom Packages via JSON Manifests

Drop any `.json` file into `Data/Catalog/` matching the `PackageManifest` schema (see any seeded file in `Data/Catalog/`, e.g. `nepi-dns.json` or `7zip.json`). Nepi Deploy automatically loads custom JSON manifests on startup without recompiling.

## Security & Licensing Guarantees

1. **Zero Unauthorized Activation / Cracks**: Never includes Office cracks, KMS emulators, IDM patches, or license bypasses.
2. **Zero Customer Data Collection**: Never stores customer passwords, activation keys, or recovery keys; never uploads reports or telemetry.
3. **Commercial License Clarity**: Explicitly flags Personal-Use-Only (HWiNFO Free, OCCT Personal, Revo Free, WizTree Free, MemTest86 Free), Non-Commercial-Only (Nepi DNS), and Paid Commercial Software (Microsoft Office, IDM, AIDA64, 3DMark, PowerISO).
4. **Offline Mode Isolation**: Mode B refuses all outbound HTTP requests and passes `WTD_CACHE_ONLY_URL_RETRIEVAL` to `WinVerifyTrust`.
5. **Destructive & Thermal Safeguards**: Benchmarks, DDU, ISO USB writers, and graphics drivers require explicit manual confirmation and never run automatically inside a software batch.
