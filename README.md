<p align="center">
  <img src="assets/icon.png" alt="Nepi Deploy Icon" width="112" height="112" />
</p>

# Nepi Deploy

**Unified Portable Offline Software Library & PC Technician Toolkit for Windows**

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-0078D6?style=flat-square&logo=windows)](https://github.com/Nepimeshi/nepi-deploy/releases)
[![Framework](https://img.shields.io/badge/.NET%208.0-Native%20WinForms-512BD4?style=flat-square)](https://dotnet.microsoft.com/)
[![Portable](https://img.shields.io/badge/Deployment-Single--File%20Portable-2EA043?style=flat-square)](https://github.com/Nepimeshi/nepi-deploy/releases)
[![License](https://img.shields.io/badge/License-MIT-blue?style=flat-square)](LICENSE)

**Nepi Deploy** is a lightweight, self-contained Windows desktop application built for field IT technicians, repair shops, and systems administrators servicing schools, offices, companies, and air-gapped computers.

Download your full offline software installers, Microsoft Office deployment media, graphics drivers, portable diagnostic utilities, bootable ISOs, and Android companion packages **once** onto a USB flash drive or external HDD/SSD — then plug into any customer computer and deploy everything **completely offline**.

---

## Key Highlights

- **One Unified Software Library (No Mode Switching)**
  - Open Nepi Deploy and immediately browse all **75 applications** across **15 expandable rounded category cards**.
  - Every application shows independent **Download Status** (`Download` / `Downloading %` / `Paused` / `Downloaded` / `Verify Failed` / `Update Ready`) and **Install Status** (`Not Installed` / `Installing` / `Installed` / `Failed` / `Reboot Req` / `Activate`), plus its **package size in MB / GB**.
  - **Color-Coded Inline Progress Bars** directly under every active package row:
    - **Blue:** Active download (`0–100%`, live `MB / MB`, speed, ETA) with inline `Pause` & `Cancel` controls
    - **Amber:** Paused download (partial `.part` file preserved for HTTP Range resume)
    - **Purple:** SHA-256 & Win32 Authenticode digital signature verification
    - **Mint Green:** Sequential on-device installation & independent verification
    - **Red:** Download, verification, or installation error
  - **Inline Same-Category Overlap Warnings:** Selecting 2+ competing apps in overlapping categories (e.g., two Office suites, two PDF viewers, two GPU drivers) displays a clear red warning directly above the category card and in the pre-installation summary.
- **Truly Portable & Drive-Letter Independent**
  - Single-file self-contained `NepiDeploy.exe` — **no runtime installation required** on target PCs.
  - All package paths are stored relative to the portable folder; move between `E:\`, `F:\`, `G:\`, or different machines with zero broken references.
  - Event-driven USB connect/disconnect detection (`WM_DEVICECHANGE`) — never silently falls back to `C:\`.
- **Ultra-Lightweight Native Performance (Built for 4 GB–8 GB DDR3/DDR4 PCs)**
  - Native C# Windows Forms + custom double-buffered GDI+ rounded-card canvas — **no Electron, no Chromium, no WebView2 bloat**.
  - Measured startup: **~320 ms** | Idle working set: **~46 MB** | Minimized working set: **< 2 MB**.
  - Automatic RAM inspection with **Low-Memory (`≤ 4 GB`)**, **Balanced (`8 GB`)**, and **Performance (`> 8 GB`)** profiles.
- **Package-Type-Aware Actions & Commercial License Transparency**
  - Distinguishes EXE/MSI/MSIX installers, Portable ZIP/EXE tools, Microsoft Office ODT local sources, Graphics Drivers, Bootable ISOs, Android APKs, and Stress Benchmarks.
  - Displays commercial-use licensing classifications (`Free for Commercial Use`, `Personal Use Only`, `Paid Commercial License Required`, `Non-Commercial Only`) on every package.

---

## Download & Quick Start Guide

### 1. Download

1. Go to the [**GitHub Releases**](https://github.com/Nepimeshi/nepi-deploy/releases) page.
2. Download `NepiDeploy.exe` (and optionally `SHA256SUMS.txt` to verify integrity).
3. Create a folder on your USB drive, external HDD, or SSD (for example `E:\NepiDeploy\`) and place `NepiDeploy.exe` inside it.

Optional SHA-256 verification in PowerShell:

```powershell
Get-FileHash .\NepiDeploy.exe -Algorithm SHA256
```

### 2. Workflow: Open → Browse → Download → Select → Install on Device

1. **Launch `NepiDeploy.exe`** from your USB/external drive. On first launch it creates the portable folder hierarchy (`Data/`, `Logs/`, `History/`, `Reports/`, `Settings/`, `PortableApps/`).
2. **Download What You Need (when online):**
   - Click any amber **`Download`** pill on a package row, click **`Get Missing`** on a category card, or select packages and click **`Download Selected`**.
   - Watch live blue progress bars, MB/GB progress, speed, and ETA directly under each package row; pause/resume/cancel inline.
   - For vendor-gated or legacy EOL packages (NVIDIA/AMD/Intel GPU driver pickers, commercial 3DMark, End-of-Support Office 2013/2016), click **`Details`** → **`Official Website`** to obtain the official offline installer, then click **`Import Local File`** to verify and store it. All other **67 packages** support one-click automated official downloading directly inside Nepi Deploy.
   - *(Optional)* Click **`Office ODT`** to generate an official Microsoft Office `configuration.xml` and pull the complete offline Office source (`Office 2024 / LTSC`, `2021`, `Microsoft 365`, `Project`, `Visio`) directly onto your USB drive.
3. **Deploy on Customer PCs (online or completely offline):**
   - Connect your USB drive to the customer's Windows 10/11 PC and launch `NepiDeploy.exe` (click **`Run as Admin`** when deploying system-wide software or drivers).
   - Select your downloaded applications using the circular check toggles (selections persist across restarts).
   - Click the green **`Install on Device`** button at the bottom:
     - Undownloaded selections are flagged cleanly (never silently downloaded).
     - Review the **Pre-Installation Summary** and click **Confirm & Install**.
     - Watch green install progress bars run sequentially with independent verification, followed by a **Final Installation Report** exportable to **HTML**, **TXT**, or **CSV**.
4. **Hardware, Drivers & Diagnostics:**
   - **Drivers:** Inspect detected NVIDIA/AMD/Intel GPUs, verify hardware & architecture compatibility, optionally create a System Restore Point, and install verified offline drivers (blocks mismatched hardware; DDU requires explicit Safe Mode confirmation).
   - **Hardware:** Collect live CPU, GPU, RAM (DDR3/DDR4/DDR5 modules), Motherboard/BIOS, Storage/SMART, and Windows OS/Activation data and export **HTML** or **TXT** reports.
   - **Diagnostics:** Manually launch portable HWiNFO64, CPU-Z, GPU-Z, CrystalDiskInfo, Sysinternals, or stress tests (FurMark, OCCT, Prime95, Cinebench) with explicit thermal/stability warnings.

---

## Portable Folder Structure

```text
NepiDeploy/
├── NepiDeploy.exe
├── Data/
│   ├── Catalog/          # Editable JSON package manifests (75 built-in)
│   ├── Packages/         # Permanent verified offline installers & archives (15 categories)
│   ├── Manifests/        # Relative-path offline library index
│   ├── Temp/             # Resumable .part downloads (promoted only after verification)
│   └── Cache/
├── Logs/                 # Daily rotating log files & MSI verbose logs
├── History/              # Persisted install queue, download/install/diagnostic history
├── Reports/              # Exported TXT, HTML, and CSV reports
├── Settings/             # Portable settings.json & library-state.json (saved selections)
└── PortableApps/         # Extracted portable tools launched without installing
```

---

## Complete 15-Category Catalog

| # | Category | Included Software & Tools |
|---|---|---|
| **A** | **Office & Productivity** | Microsoft 365 Apps (2026 Channel), Office 2024 / LTSC, Office 2021 / LTSC, Office 2019 (EOL), Office 2016/2013 (Import Only + EOL warning), Project, Visio, LibreOffice |
| **B** | **Browsers** | Google Chrome Enterprise (Offline MSI), Mozilla Firefox, Mozilla Firefox ESR, Microsoft Edge Enterprise (Offline MSI) |
| **C** | **PDF & Documents** | Adobe Acrobat Reader DC (Offline/Import), SumatraPDF (Installer & Portable), LibreOffice |
| **D** | **Essential Utilities** | 7-Zip, VLC Media Player, Notepad++, Everything Search, ShareX, Microsoft PowerToys, Windows Terminal |
| **E** | **Download Managers** | Internet Download Manager (official installer + commercial license warning), Free Download Manager |
| **F** | **Windows Runtimes** | Visual C++ 2015–2022 Redistributable (x64/x86/ARM64), .NET 8.0 Desktop Runtime LTS, DirectX End-User Runtime (June 2010), Eclipse Temurin Java 21 LTS |
| **G** | **Hardware Monitoring** | HWiNFO64, CPU-Z, GPU-Z, HWMonitor, CrystalDiskInfo, AIDA64 |
| **H** | **Benchmarks & Stress Testing** | FurMark 2, OCCT, Unigine Superposition, 3DMark, Cinebench, Prime95, MemTest86, Memtest86+, CrystalDiskMark |
| **I** | **Graphics Drivers** | NVIDIA Game Ready & Studio, AMD Radeon Adrenalin & PRO, Intel Arc & Iris Xe / UHD |
| **J** | **GPU Tuning** | MSI Afterburner, Display Driver Uninstaller (DDU — manual Safe Mode warning workflow) |
| **K** | **Network Diagnostics** | Advanced IP Scanner, Angry IP Scanner, Wireshark, Nmap, WinMTR, PuTTY, iPerf3 |
| **L** | **ISO & Bootable Tools** | Ventoy, Rufus, Rescuezilla ISO, WinCDEmu, AnyBurn, PowerISO |
| **M** | **Windows Maintenance** | Microsoft Sysinternals Suite, Autoruns, Process Explorer, BlueScreenView, Revo Uninstaller, WizTree, TreeSize Free, WinDirStat |
| **N** | **Nepi Applications** | **Nepi DNS** (live GitHub Releases discovery for `Nepi.DNS.Setup.exe`, Non-Commercial license preserved) |
| **O** | **Phone Connectivity** | **PdaNet+** — Windows Desktop Client and Official Android Companion APK stored separately with version-sync warnings & USB/Wi-Fi Direct setup guides |

---

## Building From Source

### Prerequisites
- Windows 10 / 11 (x64)
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Build, Test & Package

```powershell
.\scripts\build-release.ps1
```

---

## Documentation

- [Architecture & JSON Manifest Guide](docs/ARCHITECTURE.md)
- [Troubleshooting Guide](docs/TROUBLESHOOTING.md)
- [Security Policy](SECURITY.md)
- [Contributing Guide](CONTRIBUTING.md)
- [Support & Donations](SUPPORT.md)
- [Changelog](CHANGELOG.md)

---

## Support Nepi Deploy

If Nepi Deploy saves you time during on-site IT support or PC repair work, optional contributions are appreciated and help support ongoing development and testing.

> **Important:** Always verify the exact cryptocurrency **network** before sending.

| Cryptocurrency | Network | Receiving Address |
|---|---|---|
| **BTC** | Bitcoin | `bc1q94hhvl2el957z5z5y0tuh2umra5gze2p2uyz07` |
| **BNB** | BNB Smart Chain (BEP20) | `0xcef301F37CBE1a97C8c9130d8401AE24da1072A2` |
| **ETH** | Ethereum Mainnet (ERC20) | `0xcef301F37CBE1a97C8c9130d8401AE24da1072A2` |
| **USDT** | Ethereum Mainnet (ERC20) | `0xcef301F37CBE1a97C8c9130d8401AE24da1072A2` |
| **USDT** | TRON (TRC20) | `TUUsKYeifSGDW8LUXhm1CabfxGSYbmjLvR` |

---

## Security & Third-Party Licensing Disclaimer

- Nepi Deploy **never** bundles or distributes cracks, keygens, KMS emulators, unauthorized patches, or license bypasses.
- Nepi Deploy **never** collects customer passwords, product keys, or telemetry, and never uploads hardware or diagnostic reports to external servers.
- Every third-party application downloaded or imported via Nepi Deploy remains subject to its respective publisher's license terms.

## License

Nepi Deploy is released under the [MIT License](LICENSE).
