using System.Diagnostics;
using System.IO.Compression;
using NepiDeploy.Core;
using NepiDeploy.Core.Logging;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.Security;
using NepiDeploy.Core.Storage;
using NepiDeploy.Hardware;

namespace NepiDeploy.Install;

public sealed class ExecutionResult
{
    public InstallStatus Status { get; set; }
    public int? ExitCode { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? VerificationEvidence { get; set; }
    public string? DetectedVersion { get; set; }
}

/// <summary>
/// Package-type-specific execution handlers (never treats all package types as generic EXE installers).
/// </summary>
public sealed class PackageExecutionRouter
{
    private readonly PortableStorageManager _storage;
    private readonly InstallationVerifier _verifier;
    private readonly OfficeDeploymentManager _office;
    private readonly HardwareDetectionService _hardware;
    private readonly PortableFileLogger _logger;

    public PackageExecutionRouter(
        PortableStorageManager storage,
        InstallationVerifier verifier,
        OfficeDeploymentManager office,
        HardwareDetectionService hardware,
        PortableFileLogger logger)
    {
        _storage = storage;
        _verifier = verifier;
        _office = office;
        _hardware = hardware;
        _logger = logger;
    }

    public async Task<ExecutionResult> ExecuteAsync(
        PackageManifest manifest,
        DownloadedPackageRecord record,
        bool silent,
        bool createRestorePointForDrivers,
        bool safetyConfirmed,
        CancellationToken ct = default)
    {
        var fullPath = _storage.ResolveRelativePath(record.RelativePath);
        bool exists = record.IsDirectoryPackage ? Directory.Exists(fullPath) : File.Exists(fullPath);
        if (!exists)
        {
            return new ExecutionResult
            {
                Status = InstallStatus.Failed,
                Message = $"Offline package missing on portable storage: {fullPath}. Offline engine will not fetch from internet."
            };
        }

        if (manifest.RequiresSafetyConfirmation && !safetyConfirmed)
        {
            return new ExecutionResult
            {
                Status = InstallStatus.ManualActionRequired,
                Message = $"Explicit technician safety confirmation required before running {manifest.Name}."
            };
        }

        return manifest.PackageType switch
        {
            PackageType.ExeInstaller => await ExecuteExeInstallerAsync(manifest, fullPath, silent, ct).ConfigureAwait(false),
            PackageType.MsiInstaller => await ExecuteMsiInstallerAsync(manifest, fullPath, silent, ct).ConfigureAwait(false),
            PackageType.MsixPackage => await ExecuteMsixAsync(manifest, fullPath, ct).ConfigureAwait(false),
            PackageType.PortableZip => ExecutePortableZip(manifest, record, fullPath),
            PackageType.PortableExe => ExecutePortableExe(manifest, fullPath),
            PackageType.OfficeDeploymentTool => await ExecuteOfficeOfflineAsync(manifest, fullPath, ct).ConfigureAwait(false),
            PackageType.GraphicsDriver => await ExecuteGraphicsDriverAsync(manifest, record, fullPath, silent, createRestorePointForDrivers, ct).ConfigureAwait(false),
            PackageType.BootableIso => HandleIsoAction(fullPath),
            PackageType.AndroidApk => HandleAndroidApkAction(manifest, fullPath),
            PackageType.DiagnosticBenchmark => ExecuteBenchmarkManually(manifest, record, fullPath, safetyConfirmed),
            _ => new ExecutionResult { Status = InstallStatus.ManualActionRequired, Message = "Unsupported package type." }
        };
    }

    private async Task<ExecutionResult> ExecuteExeInstallerAsync(PackageManifest manifest, string exePath, bool silent, CancellationToken ct)
    {
        if (manifest.InstallCommand.RequiresElevation && !FileVerificationService.IsRunningAsAdministrator())
        {
            return new ExecutionResult
            {
                Status = InstallStatus.ManualActionRequired,
                Message = $"Administrator privileges required to install {manifest.Name}. Restart Nepi Deploy as Administrator."
            };
        }

        var args = silent && manifest.InstallCommand.SupportsSilentInstall
            ? manifest.InstallCommand.SilentArgs
            : manifest.InstallCommand.InteractiveArgs;

        _logger.Info("Install", $"Running EXE installer: {exePath} {args}");
        var rc = await RunProcessAndWaitAsync(exePath, args, Path.GetDirectoryName(exePath)!, ct).ConfigureAwait(false);
        return InterpretInstallerOutcome(manifest, rc);
    }

    private async Task<ExecutionResult> ExecuteMsiInstallerAsync(PackageManifest manifest, string msiPath, bool silent, CancellationToken ct)
    {
        if (manifest.InstallCommand.RequiresElevation && !FileVerificationService.IsRunningAsAdministrator())
        {
            return new ExecutionResult
            {
                Status = InstallStatus.ManualActionRequired,
                Message = $"Administrator privileges required to install MSI package {manifest.Name}."
            };
        }

        var logPath = Path.Combine(_storage.LogsDirectory, $"msi-{PortableStorageManager.SanitizeFileName(manifest.Id)}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        var extraArgs = silent ? (string.IsNullOrWhiteSpace(manifest.InstallCommand.SilentArgs) ? "/qn /norestart" : manifest.InstallCommand.SilentArgs) : "/qb";
        var fullArgs = $"/i \"{msiPath}\" {extraArgs} /L*v \"{logPath}\"";

        _logger.Info("Install", $"Running MSI installer: msiexec.exe {fullArgs}");
        var rc = await RunProcessAndWaitAsync("msiexec.exe", fullArgs, Path.GetDirectoryName(msiPath)!, ct).ConfigureAwait(false);
        return InterpretInstallerOutcome(manifest, rc);
    }

    private async Task<ExecutionResult> ExecuteMsixAsync(PackageManifest manifest, string msixPath, CancellationToken ct)
    {
        _logger.Info("Install", $"Installing MSIX package offline: {msixPath}");
        var args = $"-NoProfile -ExecutionPolicy Bypass -Command \"Add-AppxPackage -Path '{msixPath.Replace("'", "''")}'\"";
        var rc = await RunProcessAndWaitAsync("powershell.exe", args, Path.GetDirectoryName(msixPath)!, ct).ConfigureAwait(false);
        return InterpretInstallerOutcome(manifest, rc);
    }

    public ExecutionResult ExecutePortableZip(PackageManifest manifest, DownloadedPackageRecord record, string zipPath)
    {
        var extractDir = Path.Combine(
            _storage.PortableAppsDirectory,
            $"{PortableStorageManager.SanitizeFileName(manifest.Id)}_{PortableStorageManager.SanitizeFileName(record.Version)}");

        if (!Directory.Exists(extractDir) || !Directory.EnumerateFileSystemEntries(extractDir).Any())
        {
            Directory.CreateDirectory(extractDir);
            ZipFile.ExtractToDirectory(zipPath, extractDir, overwriteFiles: true);
            _logger.Info("Portable", $"Extracted portable ZIP {manifest.Name} to {extractDir}");
        }

        var exe = FindPortableEntryExecutable(extractDir, manifest.InstallCommand.PortableEntryExecutable);
        if (exe == null)
        {
            OpenFolderInExplorer(extractDir);
            return new ExecutionResult
            {
                Status = InstallStatus.ManualActionRequired,
                Message = $"Extracted portable files to {extractDir}. Launch the required tool from the opened folder."
            };
        }

        return LaunchDetachedProcess(exe, extractDir, manifest.Name);
    }

    public ExecutionResult ExecutePortableExe(PackageManifest manifest, string exePath)
    {
        if (exePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return ExecutePortableZip(manifest, new DownloadedPackageRecord { Version = manifest.Version }, exePath);
        }
        return LaunchDetachedProcess(exePath, Path.GetDirectoryName(exePath)!, manifest.Name);
    }

    private async Task<ExecutionResult> ExecuteOfficeOfflineAsync(PackageManifest manifest, string localPath, CancellationToken ct)
    {
        if (!FileVerificationService.IsRunningAsAdministrator())
        {
            return new ExecutionResult
            {
                Status = InstallStatus.ManualActionRequired,
                Message = "Administrator privileges required for Microsoft Office offline deployment."
            };
        }

        if (Directory.Exists(localPath))
        {
            var (rc, msg) = await _office.DeployOfflineFromLocalSourceAsync(localPath, null, ct).ConfigureAwait(false);
            if (rc != 0)
                return new ExecutionResult { Status = InstallStatus.Failed, ExitCode = rc, Message = msg };

            var verify = _verifier.Verify(manifest, postInstallCheck: true);
            return new ExecutionResult
            {
                Status = verify.SuggestedStatus,
                ExitCode = rc,
                Message = msg,
                DetectedVersion = verify.DetectedVersion,
                VerificationEvidence = verify.Evidence
            };
        }

        return new ExecutionResult
        {
            Status = InstallStatus.ManualActionRequired,
            Message = "Downloaded file is the ODT bootstrapper. Use the Office Offline Source Builder to download full Office content to your portable drive first."
        };
    }

    private async Task<ExecutionResult> ExecuteGraphicsDriverAsync(
        PackageManifest manifest,
        DownloadedPackageRecord record,
        string driverPath,
        bool silent,
        bool createRestorePoint,
        CancellationToken ct)
    {
        if (!FileVerificationService.IsRunningAsAdministrator())
        {
            return new ExecutionResult
            {
                Status = InstallStatus.ManualActionRequired,
                Message = "Administrator privileges required to install graphics drivers."
            };
        }

        // Step 1: Mandatory hardware & architecture compatibility check — NEVER install incompatible driver!
        var hw = await _hardware.CollectAsync(ct).ConfigureAwait(false);
        var compat = _hardware.AssessDriverCompatibility(manifest, record.Architecture, hw);
        if (!compat.IsCompatible)
        {
            _logger.Warn("Driver", $"Blocked incompatible driver {manifest.Name}: {compat.Summary}");
            return new ExecutionResult
            {
                Status = InstallStatus.Failed,
                Message = $"BLOCKED — Incompatible driver: {compat.Summary}"
            };
        }

        // Step 2: Check digital signature
        var sig = await FileVerificationService.VerifyFileAsync(driverPath, null, manifest.ExpectedSignaturePublisher, true, true, ct).ConfigureAwait(false);
        if (sig.SignatureStatus is SignatureStatus.InvalidOrTampered)
        {
            return new ExecutionResult
            {
                Status = InstallStatus.Failed,
                Message = $"BLOCKED — Graphics driver package signature is invalid or tampered: {sig.Summary}"
            };
        }

        // Step 3: Optional System Restore Point
        if (createRestorePoint)
        {
            var rp = HardwareDetectionService.TryCreateSystemRestorePoint($"Nepi Deploy before {manifest.Name}");
            _logger.Info("Driver", rp.Message);
        }

        // Step 4: Launch official driver installer
        var args = silent ? manifest.InstallCommand.SilentArgs : manifest.InstallCommand.InteractiveArgs;
        _logger.Info("Driver", $"Launching compatible graphics driver: {driverPath} {args}");
        var rc = await RunProcessAndWaitAsync(driverPath, args, Path.GetDirectoryName(driverPath)!, ct).ConfigureAwait(false);

        var verify = _verifier.Verify(manifest, postInstallCheck: true);
        return new ExecutionResult
        {
            Status = rc is 0 or 3010 ? (rc == 3010 ? InstallStatus.RebootRequired : verify.SuggestedStatus) : InstallStatus.Failed,
            ExitCode = rc,
            DetectedVersion = verify.DetectedVersion,
            VerificationEvidence = verify.Evidence,
            Message = rc == 3010
                ? "Graphics driver installed — system reboot required to complete activation."
                : rc == 0
                    ? $"Graphics driver installation completed ({verify.Evidence})."
                    : $"Graphics driver installer exited with code {rc}."
        };
    }

    public ExecutionResult HandleIsoAction(string isoPath)
    {
        OpenFolderInExplorer(Path.GetDirectoryName(isoPath)!);
        return new ExecutionResult
        {
            Status = InstallStatus.ManualActionRequired,
            Message = $"Bootable ISO stored at {isoPath}. Use 'Mount ISO' (safe read-only) or Rufus/Ventoy (explicit USB write confirmation required)."
        };
    }

    public async Task<(bool Success, string Message)> MountIsoReadOnlyAsync(string isoPath, CancellationToken ct = default)
    {
        if (!File.Exists(isoPath)) return (false, "ISO file not found.");
        var args = $"-NoProfile -Command \"Mount-DiskImage -ImagePath '{isoPath.Replace("'", "''")}' -Access ReadOnly\"";
        var rc = await RunProcessAndWaitAsync("powershell.exe", args, Path.GetDirectoryName(isoPath)!, ct).ConfigureAwait(false);
        return rc == 0
            ? (true, $"Mounted ISO image read-only: {Path.GetFileName(isoPath)}")
            : (false, $"Failed to mount ISO (PowerShell exit code {rc}).");
    }

    public ExecutionResult HandleAndroidApkAction(PackageManifest manifest, string apkPath)
    {
        // Strictly NEVER execute an APK as a Windows app or auto-push to phone!
        OpenFolderInExplorer(Path.GetDirectoryName(apkPath)!);
        return new ExecutionResult
        {
            Status = InstallStatus.ManualActionRequired,
            Message = $"Android APK located at {apkPath}. Copy manually to the Android phone or install via Google Play. Never executed as a Windows installer."
        };
    }

    private ExecutionResult ExecuteBenchmarkManually(PackageManifest manifest, DownloadedPackageRecord record, string path, bool safetyConfirmed)
    {
        if (!safetyConfirmed)
        {
            return new ExecutionResult
            {
                Status = InstallStatus.ManualActionRequired,
                Message = "Benchmarks and stress tests require explicit manual technician confirmation and never run automatically."
            };
        }

        if (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            return ExecutePortableZip(manifest, record, path);

        return LaunchDetachedProcess(path, Path.GetDirectoryName(path)!, manifest.Name);
    }

    private ExecutionResult InterpretInstallerOutcome(PackageManifest manifest, int exitCode)
    {
        manifest.InstallCommand.ExitCodeMappings.TryGetValue(exitCode, out var mapped);

        if (exitCode == 1602)
            return new ExecutionResult { Status = InstallStatus.Cancelled, ExitCode = exitCode, Message = mapped ?? "Cancelled by user." };

        bool successCode = exitCode is 0 or 3010 or 1641;
        if (!successCode)
        {
            return new ExecutionResult
            {
                Status = InstallStatus.Failed,
                ExitCode = exitCode,
                Message = $"Installer exited with code {exitCode}{(mapped != null ? $" ({mapped})" : "")}."
            };
        }

        var verify = _verifier.Verify(manifest, postInstallCheck: true);
        var finalStatus = exitCode is 3010 or 1641
            ? InstallStatus.RebootRequired
            : verify.SuggestedStatus;

        return new ExecutionResult
        {
            Status = finalStatus,
            ExitCode = exitCode,
            DetectedVersion = verify.DetectedVersion,
            VerificationEvidence = verify.Evidence,
            Message = finalStatus switch
            {
                InstallStatus.InstalledAndVerified => $"Installed and verified via {verify.VerificationMethod}: {verify.Evidence}",
                InstallStatus.ActivationRequired => $"Installed and verified ({verify.Evidence}). Valid license/sign-in activation required.",
                InstallStatus.RebootRequired => $"Installed (exit code {exitCode}). System reboot required.",
                _ => $"Installer returned success (0), but independent verification was inconclusive ({verify.Evidence})."
            }
        };
    }

    private ExecutionResult LaunchDetachedProcess(string exePath, string workDir, string displayName)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = workDir,
                UseShellExecute = true
            });
            _logger.Info("Launch", $"Launched {displayName}: {exePath}");
            return new ExecutionResult
            {
                Status = InstallStatus.InstalledAndVerified,
                Message = $"Launched {displayName} directly from portable storage."
            };
        }
        catch (Exception ex)
        {
            return new ExecutionResult
            {
                Status = InstallStatus.Failed,
                Message = $"Failed to launch {displayName}: {ex.Message}"
            };
        }
    }

    private static string? FindPortableEntryExecutable(string dir, string? preferredPattern)
    {
        if (!string.IsNullOrWhiteSpace(preferredPattern))
        {
            var matches = Directory.GetFiles(dir, preferredPattern, SearchOption.AllDirectories);
            if (matches.Length > 0) return matches[0];
        }

        var exes = Directory.GetFiles(dir, "*.exe", SearchOption.AllDirectories)
            .Where(f => !Path.GetFileName(f).Contains("unins", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.Length)
            .ToArray();
        return exes.FirstOrDefault();
    }

    private static void OpenFolderInExplorer(string folderPath)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{folderPath}\"",
                UseShellExecute = true
            });
        }
        catch { }
    }

    private static async Task<int> RunProcessAndWaitAsync(string fileName, string arguments, string workDir, CancellationToken ct)
    {
        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                WorkingDirectory = workDir,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        proc.Start();
        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        return proc.ExitCode;
    }
}
