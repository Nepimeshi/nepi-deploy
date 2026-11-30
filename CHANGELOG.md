# Changelog

All notable changes to **Nepi Deploy** are documented in this file.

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
