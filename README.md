# Nepi Deploy

**Portable Offline Software Deployment Manager & PC Technician Toolkit for Windows**

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20(x64)-0078D6?style=flat-square&logo=windows)](https://github.com/Nepimeshi/nepi-deploy/releases)
[![Framework](https://img.shields.io/badge/.NET%208.0-Native%20WinForms-512BD4?style=flat-square)](https://dotnet.microsoft.com/)
[![Portable](https://img.shields.io/badge/Deployment-Single--File%20Portable-2EA043?style=flat-square)](https://github.com/Nepimeshi/nepi-deploy/releases)
[![License](https://img.shields.io/badge/License-MIT-blue?style=flat-square)](LICENSE)

**Nepi Deploy** is a lightweight, self-contained Windows desktop application built for field IT technicians, repair shops, and systems administrators servicing schools, offices, companies, and air-gapped computers.

Download your full offline software installers, Microsoft Office deployment media, graphics drivers, portable diagnostic utilities, bootable ISOs, and Android companion packages **once** onto a USB flash drive or external HDD/SSD — then plug into any customer computer and deploy everything **completely offline**.

---

## Key Highlights

- **Two Strict Operating Modes**
  - **Mode A — Prepare & Download (Online):** Resolve official publisher releases, download full offline installers via a resumable multi-download queue, verify SHA-256 checksums and Authenticode digital signatures, and retain previous versions.
  - **Mode B — Offline Technician Mode (Air-Gapped):** Strictly blocks 100% of outbound network calls. Deploys sequentially from your portable USB/SSD library, launches portable tools directly, and generates local installation & hardware reports.
- **Truly Portable & Drive-Letter Independent**
  - Single-file self-contained `NepiDeploy.exe` — **no runtime installation required** on target PCs.
  - All package paths are stored relative to the portable folder; move between `E:\`, `F:\`, `G:\`, or different machines with zero broken references.
  - Event-driven USB connect/disconnect detection (`WM_DEVICECHANGE`) — never silently falls back to `C:\`.
- **Ultra-Lightweight Native Performance (Built for 4 GB–8 GB DDR3/DDR4 PCs)**
  - Native C# Windows Forms UI — **no Electron, no Chromium, no WebView2 bloat**.
  - Measured cold startup: **~160 ms** | Idle working set: **~36 MB** | Minimized working set: **< 5 MB**.
  - Automatic RAM inspection with **Low-Memory (`≤ 4 GB`)**, **Balanced (`8 GB`)**, and **Performance (`> 8 GB`)** profiles.
- **Package-Type-Aware Actions & Commercial License Transparency**
  - Distinguishes EXE/MSI/MSIX installers, Portable ZIP/EXE tools, Microsoft Office ODT local sources, Graphics Drivers, Bootable ISOs, Android APKs, and Stress Benchmarks — never shows an "Install" button for ISOs, APKs, or portable tools.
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

### 2. Mode A — Prepare Your Offline Library (On Your Own PC With Internet)

1. Run `NepiDeploy.exe` from your external drive. On first launch it creates the portable folder hierarchy (`Data/`, `Logs/`, `History/`, `Reports/`, `Settings/`, `PortableApps/`).
2. Confirm **Mode A — Prepare & Download** is active in the top/bottom status bar.
3. Open **Software Catalog**:
   - Browse all 15 categories, filter by architecture (`x64` / `x86` / `ARM64` / `Android`), language, or commercial-safe license.
   - Select packages and click **Download Selected** (supports pause, HTTP Range resume, SHA-256 verification, and Authenticode signature checks).
   - For vendor-gated packages (NVIDIA/AMD/Intel drivers, Adobe Reader Enterprise, HWiNFO Portable, legacy Office), click **Open Official Publisher Page** to obtain the official offline installer, then click **Import Local** to verify and store it in your library.
4. *(Optional)* Click **Office ODT Builder** to generate an official Microsoft Office `configuration.xml` and pull the complete offline Office source (`Office 2024 / LTSC`, `2021`, `Microsoft 365`, `Project`, `Visio`) directly onto your USB drive.

### 3. Mode B — Deploy Offline at a School or Company (No Internet Required)

1. Connect your USB drive / external SSD to the customer's Windows 10/11 PC.
2. Launch `NepiDeploy.exe` — click **Restart as Administrator** on the Dashboard when performing system-wide software or driver installations.
3. Switch to **Mode B — Offline Technician Mode** (network access is strictly disabled).
4. Use the technician toolkit:
   - **Software Catalog → Add Selected to Queue → Installation Queue:** Install selected offline packages sequentially one-by-one with independent post-install verification (Uninstall Registry, MSI ProductCode, executable version, Office Click-to-Run).
   - **Driver Manager:** Inspect detected NVIDIA/AMD/Intel GPUs, verify hardware & architecture compatibility, optionally create a System Restore Point, and install verified offline drivers (blocks mismatched hardware; DDU requires explicit Safe Mode confirmation).
   - **Hardware Information:** Collect live CPU, GPU, RAM (DDR3/DDR4/DDR5 modules), Motherboard/BIOS, Storage/SMART, and Windows OS/Activation data and export **HTML** or **TXT** diagnostic reports.
   - **Diagnostics & Benchmarks:** Launch portable HWiNFO64, CPU-Z, GPU-Z, CrystalDiskInfo, Sysinternals, or manual stress tests (FurMark, OCCT, Prime95, Cinebench) with explicit thermal/stability warnings.
   - **Installed History:** Export deployment reports in **TXT**, **HTML**, and **CSV**.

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
├── Settings/             # Portable settings.json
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
| **H** | **Benchmarks & Stress Tests** | FurMark 2, OCCT, Unigine Superposition, 3DMark, Cinebench, Prime95, MemTest86, Memtest86+, CrystalDiskMark |
| **I** | **Graphics Drivers** | NVIDIA Game Ready & Studio, AMD Radeon Adrenalin & PRO, Intel Arc & Iris Xe / UHD |
| **J** | **GPU Tuning & Cleanup** | MSI Afterburner, Display Driver Uninstaller (DDU — manual Safe Mode warning workflow) |
| **K** | **Network Diagnostics** | Advanced IP Scanner, Angry IP Scanner, Wireshark, Nmap, WinMTR, PuTTY, iPerf3 |
| **L** | **ISO & Bootable Media** | Ventoy, Rufus, Rescuezilla ISO, WinCDEmu, AnyBurn, PowerISO |
| **M** | **Technician Tools** | Microsoft Sysinternals Suite, Autoruns, Process Explorer, BlueScreenView, Revo Uninstaller, WizTree, TreeSize Free, WinDirStat |
| **N** | **Nepi Applications** | **Nepi DNS** (live GitHub Releases discovery for `Nepi.DNS.Setup.exe`, Non-Commercial license preserved) |
| **O** | **Phone Connectivity** | **PdaNet+** — Windows Desktop Client and Official Android Companion APK stored separately with version-sync warnings & USB/Wi-Fi Direct setup guides |

---

## Building From Source

### Prerequisites
- Windows 10 / 11 (x64)
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Build, Test & Package

```powershell
# Run all unit & integration tests + publish self-contained single-file portable NepiDeploy.exe
.\scripts\build-release.ps1
```

Or manually via `dotnet`:

```powershell
dotnet test NepiDeploy.sln -c Release
dotnet publish src\NepiDeploy.App\NepiDeploy.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o release\NepiDeploy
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
- Every third-party application downloaded or imported via Nepi Deploy remains subject to its respective publisher's license terms. Technicians are responsible for verifying commercial-use licensing compliance before deploying software in paid business environments.

## License

Nepi Deploy is released under the [MIT License](LICENSE).
