# Changelog

All notable changes to **Nepi Deploy** are documented in this file.

## [1.0.0] — 2026-11-30

### Added
- **Portable Architecture:** Self-contained single-file `NepiDeploy.exe` (.NET 8.0 WinForms) with drive-letter-independent relative storage (`Data/`, `Logs/`, `History/`, `Reports/`, `Settings/`, `PortableApps/`) and Win32 `WM_DEVICECHANGE` USB connect/disconnect handling.
- **Dual Operating Modes:** Mode A (Prepare & Download) and Mode B (Offline Technician Mode with strict network blocking).
- **Complete 15-Category Software Catalog (75 Packages):** Office 2013–2024/LTSC & Microsoft 365 (2026 builds), Browsers, PDF, Essential Utilities, Download Managers, Runtimes, Hardware Monitoring, Benchmarks, GPU Drivers (NVIDIA/AMD/Intel), MSI Afterburner & DDU, Network Diagnostics, ISO & Bootable Media, Technician Tools, Nepi DNS (GitHub Releases adapter), and PdaNet+ (separate Windows client + Android APK).
- **Resumable Download Manager:** Multi-download queue, HTTP `Range` resume, 64 KB streaming to `Data/Temp/*.part`, SHA-256 verification, native Win32 `WinVerifyTrust` Authenticode checks, version retention, and Local Installer Importer.
- **Sequential Installation Engine & Verification:** Persistent queue across restarts, 10 package-type handlers, Office ODT XML builder & local offline deployer (`AllowCdnFallback="FALSE"`), independent Uninstall Registry / MSI ProductCode / FileVersion / Office C2R / GPU driver verification.
- **Hardware Detection & Reports:** WMI/Win32 CPU, GPU (with PCI HWID & 64-bit VRAM), RAM (SMBIOS DDR type & DIMM slots), Motherboard/BIOS, Storage & SMART health, Windows OS & Activation, GPU driver compatibility blocker, optional System Restore Point helper, and TXT/HTML/CSV report exporters.
- **Low-Memory Native Performance:** Dark & Light themes, virtualized catalog view, Low-Memory (`≤ 4 GB`), Balanced (`8 GB`), and Performance (`> 8 GB`) profiles, and working-set trimming (~36 MB idle, < 5 MB minimized).
- **Support Dialog:** Optional offline-safe cryptocurrency support dialog with one-click copy.
