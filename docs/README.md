# Nepi Deploy — Portable Offline Software Deployment Manager & PC Technician Toolkit

**Nepi Deploy** is a native, lightweight, self-contained Windows desktop application (C# .NET 8.0 WinForms) engineered for IT technicians servicing schools, offices, companies, and air-gapped machines.

Prepare your entire software library once on a USB drive, external HDD, or SSD in **Mode A (Prepare & Download)**, then plug into any customer Windows PC in **Mode B (Offline Technician Mode)** to deploy applications, Microsoft Office, verified graphics drivers, portable diagnostics, and hardware reports with **zero internet access required**.

## Key Features

- **Two Strict Operating Modes**:
  - **Mode A — Prepare & Download**: Downloads real offline installers, portable archives, official Microsoft ODT media, GitHub releases, ISOs, and Android companion APKs into portable storage with pause/resume, SHA-256 checksums, and Authenticode signature verification.
  - **Mode B — Offline Technician Mode**: Strictly disables all network access in the download and verification engines; deploys exclusively from verified local files on your portable drive.
- **Portable Architecture (Drive-Letter Independent)**:
  - Stores all package paths relative to the application root (`Data/Packages/<Category>/<PkgId>/<Version>_<Variant>/`).
  - Move `NepiDeploy/` between `E:\`, `F:\`, `G:\`, or different PCs with zero broken references.
  - Event-driven USB connect/disconnect detection via Win32 `WM_DEVICECHANGE` (zero CPU polling).
- **Complete 15-Category Catalog (A–O)**:
  - Office & Productivity (Office 2013–2024, LTSC, Microsoft 365 2026 channel builds, Project, Visio, LibreOffice)
  - Browsers (Chrome Enterprise MSI, Firefox, Firefox ESR, Edge Enterprise MSI)
  - PDF & Documents (Adobe Acrobat Reader, SumatraPDF, LibreOffice)
  - Essential Utilities (7-Zip, VLC, Notepad++, Everything, ShareX, PowerToys, Windows Terminal)
  - Download Managers (IDM commercial official, FDM)
  - Windows Runtimes (VC++ 2015–2022, .NET 8 Desktop Runtime, DirectX June 2010, Temurin Java 21)
  - Hardware Monitoring (HWiNFO64, CPU-Z, GPU-Z, HWMonitor, CrystalDiskInfo, AIDA64)
  - Benchmarks & Stress Testing (FurMark, OCCT, Unigine Superposition, 3DMark, Cinebench, Prime95, MemTest86, Memtest86+, CrystalDiskMark)
  - Graphics Drivers (NVIDIA Game Ready/Studio, AMD Adrenalin/PRO, Intel Arc/Iris/UHD) + MSI Afterburner & DDU (Safe Mode warning workflow)
  - Network Diagnostics (Advanced IP Scanner, Angry IP Scanner, Wireshark, Nmap, WinMTR, PuTTY, iPerf3)
  - ISO & Bootable Media (Ventoy, Rufus, Rescuezilla ISO, WinCDEmu, AnyBurn, PowerISO)
  - Technician Tools (Sysinternals Suite, Autoruns, Process Explorer, BlueScreenView, Revo Uninstaller, WizTree, TreeSize, WinDirStat)
  - **Nepi Applications**: Live GitHub Releases discovery for **Nepi DNS** (`Nepi.DNS.Setup.exe`, Non-Commercial license preserved)
  - **Phone Connectivity**: Separate **PdaNet+ Windows Desktop Client** and **PdaNet+ Android Companion APK** packages with version-sync warnings and USB/Wi-Fi Direct setup instructions.
- **Ultra-Lightweight Native Performance**:
  - Native WinForms UI (zero Electron, zero Chromium, zero WebView2).
  - Automatic RAM inspection (`Low-Memory <=4 GB`, `Balanced 8 GB`, `Performance >8 GB`).
  - Virtualized catalog list, streaming 64 KB disk downloads, aggressive memory trimming on minimize.

## Building & Running

```powershell
# Run full test suite and publish self-contained single-file portable NepiDeploy.exe
.\scripts\build-release.ps1
```

Output is created in `release\NepiDeploy\NepiDeploy.exe`. Copy the `release\NepiDeploy\` folder directly to your USB flash drive or external SSD.
