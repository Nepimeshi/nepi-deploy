# Changelog

All notable changes to **Nepi Deploy** are documented in this file.

## [1.2.0] — 2026-12-01

### Added
- **Custom Application & Brand Icon:** Embedded transparent multi-resolution `NepiDeploy.ico` (`256px`–`16px`) and `NepiDeploy.png` across the Windows executable, taskbar, window titlebar, and top-left `NEPI DEPLOY` header.
- **Source-Specific Official Download Adapters:** Added dedicated official adapters covering **67 / 75 catalog packages** with automatic `Download` buttons:
  - `CrystalMarkOfficialAdapter`: Parses `crystalmark.info/en/download/` and follows official `redirect.php` → SourceForge direct mirrors for **CrystalDiskInfo** (`9.9.5`) and **CrystalDiskMark** (`9.0.3`), keeping Portable ZIP and Installer EXE variants separate.
  - `TechPowerUpGpuZAdapter`: Resolves **GPU-Z** (`2.72.0`) Standard Version directly from TechPowerUp with official published SHA-256 verification and manual import fallback.
  - `FurMarkOfficialAdapter`: Resolves **FurMark 2** (`2.11.0`) Windows x64 Portable ZIP and Setup EXE directly from Geeks3D with automatic Winget fallback.
  - `MemTest86OfficialAdapter` & `Memtest86PlusOfficialAdapter`: Automatically downloads official **MemTest86** (`11.7` UEFI USB ZIP + `4.3.7` Legacy BIOS V4 variants under Bootable Diagnostics with explicit UEFI warning) and **Memtest86+** (`9.00` from `memtest.org`).
  - `WingetManifestAdapter` & `RegexOfficialPageAdapter`: Added automated official downloads for Adobe Acrobat Reader DC (x64 MUI + SHA-256), HWiNFO64, CPU-Z (`3.02`), HWMonitor (`1.68`), AIDA64, OCCT, Unigine Superposition, Cinebench R23, Prime95, MSI Afterburner, DDU, IDM, Advanced IP Scanner, Wireshark, Nmap, AnyBurn, PowerISO, Revo Uninstaller, WizTree, TreeSize Free, and Microsoft ODT (`16.0.20527.20150` + SHA-256).
- **Automatic Built-In Catalog Refresh:** Added `BuiltInCatalogRevision` tracking (`.catalog-revision`) so existing portable installs seamlessly upgrade built-in catalog definitions while preserving user-added custom JSON manifests and downloaded packages.

### Fixed
- **ShareX Asset Matching (`GitHubReleaseAdapter`):** Architecture-aware matching resolves `ShareX-22.5.0-setup-x64.exe` and `ShareX-22.5.0-portable-x64.zip` independently with SHA-256 verification.
- **Zero-Quota GitHub Rate-Limit Fallback:** Both `GitHubReleaseAdapter` and `WingetManifestAdapter` automatically fall back to official GitHub web release/tree endpoints if unauthenticated REST API quota (`403`/`429`) is exhausted.
- **LibreOffice & 7-Zip Upstream Links:** Fixed LibreOffice `Win_x86-64.msi` hyphenated filename (`26.8.3` + SHA-256) and upgraded 7-Zip resolution to `26.06`.
- **HTML Error-Page & Binary Integrity Guard:** `DownloadManagerService` now rejects `text/html` error pages and validates binary headers (`.exe`, `.msi`, `.zip`, `.apk`, `.msixbundle`) before marking any package Downloaded.

## [1.1.1] — 2026-11-30

### Fixed
- **High-DPI Layout & Dialog Clipping (`125%` / `150%` / `175%` DPI):** Added dynamic `DeviceDpi` scaling across `MainForm`, `UnifiedLibraryView` custom-painted cards, pills, and progress bars, `SupportDialog`, `PreInstallSummaryDialog`, `MissingPackagesDialog`, `FinalInstallReportDialog`, `PackageDetailsDialog`, `OfficeDeploymentDialog`, `DriverManagerView`, and `SettingsView`.
- **Pre-Installation Summary Buttons Always Visible:** Rebuilt all workflow dialogs with `DockStyle.Bottom` pinned action bars and resizable borders so **Confirm & Install** and **Cancel** are never pushed off-screen.
- **Download Progress Bar Caption Clipping:** Increased active progress row height and vertical centering so `Downloading MB / MB • speed • ETA` text renders cleanly without vertical clipping.
- **Support Dialog Alignment:** Upgraded Support dialog to a spacious dark-themed `DataGridView` showing all 5 cryptocurrency assets, networks, full addresses, and working **Copy** buttons without truncation.
- **Authenticode Verification on `.part` Downloads:** Passed the logical target filename (`.exe`/`.msi`) into `FileVerificationService` so downloaded installers receive full Win32 `WinVerifyTrust` signature verification prior to atomic promotion.

## [1.1.0] — 2026-11-30

### Changed & Added
- **Unified Modern Rounded-Card Interface:** Replaced separate Online/Offline modes and old-school ListView tables with a single modern dark-charcoal & mint rounded-card Software Library rendered on a lightweight double-buffered GDI+ canvas (~46 MB idle working set, < 2 MB minimized).
- **Merged Library & Downloads:** Integrated all download controls (`Download`, `Pause`, `Resume`, `Retry`, `Cancel`), `Active Downloads` filter pill, and `Download Selected` footer button directly into the unified Library.
- **Per-Package MB / GB Size Badges:** Every application displays its exact downloaded/resolved size or approximate estimate in MB/GB, plus combined selected size in the footer.
- **Color-Coded Inline Progress Bars:** Distinct horizontal progress bars render directly under active package rows (**Blue** = Downloading with live MB/MB, speed & ETA; **Amber** = Paused; **Purple** = Verifying SHA-256 & Authenticode; **Mint Green** = Installing & verifying; **Red** = Failed).
- **Inline Same-Category Overlap Warnings:** Selecting 2+ competing applications in overlapping categories (Office suites, PDF apps, Browsers, Download Managers, Graphics Drivers, ISO tools) shows non-intrusive red warning text directly above the category card and in the Pre-Installation Summary.
- **Persistent Selections & Statuses:** Selections, collapsed categories, failed downloads, and install outcomes persist across restarts in `Settings/library-state.json`.
- **Full `Install on Device` Guided Workflow:** Undownloaded package guard, Pre-Installation Summary with confirmation, sequential verified installation, and Final Installation Report (TXT/HTML/CSV export).

## [1.0.0] — 2026-11-30

### Added
- Initial portable release with 15 categories (75 packages), Office ODT offline builder, GPU driver manager + DDU Safe Mode workflow, WMI hardware diagnostics, resumable HTTP Range downloader, SHA-256 & Authenticode verification, Nepi DNS GitHub Releases adapter, PdaNet+ Windows + Android APK separation, and optional Support dialog.
