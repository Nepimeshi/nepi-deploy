# Nepi Deploy — Troubleshooting Guide

## 1. "Administrator privileges required" during installation or driver updates
- Nepi Deploy launches as a standard user (`asInvoker`) so browsing, downloading, and hardware reporting work without UAC friction.
- Before deploying system-wide software or graphics drivers, click **Restart as Administrator** on the Dashboard (or right-click `NepiDeploy.exe` → *Run as administrator*).

## 2. "Offline Technician Mode is active" when trying to download
- Mode B intentionally blocks 100% of network calls to guarantee air-gapped safety on customer machines.
- Click **Switch to Mode A (Online)** on the Dashboard or change Operating Mode under **Settings** when preparing your USB library.

## 3. External USB drive disconnected mid-session
- Nepi Deploy listens to Windows `WM_DEVICECHANGE` events and displays a disconnect warning without silently falling back to `C:\`.
- Reconnect the USB drive and click **Refresh Status**; all relative paths resolve automatically even if Windows assigns a different drive letter.

## 4. Vendor package requires "Import Local Installer" (NVIDIA / AMD / Intel / HWiNFO / Adobe / Legacy Office)
- Some publishers (e.g., AMD Adrenalin, NVIDIA GPU selector, Adobe Enterprise, commercial AIDA64/Office 2013–2016) block automated scraping or require choosing hardware/edition on their portal.
- Click **Open Official Publisher Page**, download the official full offline installer, then click **Import Local** in Nepi Deploy. Nepi Deploy copies the file into portable storage, computes SHA-256, verifies Authenticode, and marks it Offline-Ready.

## 5. SMART attributes or RAM DIMM details show "Unable to detect"
- Some OEM motherboards, NVMe RAID controllers, VMs, or non-elevated sessions restrict WMI `MSStorageDriver_FailurePredictStatus` or SMBIOS tables.
- Nepi Deploy explicitly lists those fields under *Information That Could Not Be Detected* in Hardware Reports. Run **CrystalDiskInfo** or **HWiNFO64** (as Administrator) from *Diagnostics & Benchmarks* for deep controller-level telemetry.

## 6. Microsoft Office offline deployment fails with missing Office\Data
- Ensure you first ran **Download Full Offline Source (Mode A)** inside the **Office Offline Builder (ODT)** so `Office\Data` CAB/DAT files exist inside `Data\Packages\Office\ODT_Sources\...`.
- Nepi Deploy sets `AllowCdnFallback="FALSE"` to prevent Office from silently pulling gigabytes over a customer's network.

## 7. PdaNet+ USB tethering does not connect
- Verify **USB Debugging** is enabled in Android Developer Options and use a verified **data-capable** USB cable (charge-only cables fail silently).
- Check that the Windows Client version and Android Companion APK version match (Nepi Deploy displays a version mismatch warning in the Catalog inspector).
