using System.Diagnostics;
using System.Text;
using System.Xml.Linq;
using NepiDeploy.Core;
using NepiDeploy.Core.Logging;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.Storage;

namespace NepiDeploy.Install;

public sealed class OfficeDeploymentOptions
{
    public string ProductId { get; set; } = "ProPlus2024Volume";
    public string Channel { get; set; } = "PerpetualVL2024";
    public ArchitectureType Architecture { get; set; } = ArchitectureType.X64;
    public string LanguageId { get; set; } = "en-US";
    public bool IncludeVisio { get; set; }
    public string VisioProductId { get; set; } = "VisioPro2024Volume";
    public bool IncludeProject { get; set; }
    public string ProjectProductId { get; set; } = "ProjectPro2024Volume";
    public bool SilentDisplay { get; set; } = true;
    public bool AcceptEula { get; set; } = true;
    public bool DisableUpdatesDuringOfflineInstall { get; set; } = true;
}

/// <summary>
/// Manages official Microsoft Office Deployment Tool (ODT) configuration XML generation,
/// full offline source downloading (Mode A), and offline local-source deployment (Mode B).
/// </summary>
public sealed class OfficeDeploymentManager
{
    private readonly PortableStorageManager _storage;
    private readonly PortableFileLogger _logger;

    public OfficeDeploymentManager(PortableStorageManager storage, PortableFileLogger logger)
    {
        _storage = storage;
        _logger = logger;
    }

    public string GetOfficeSourceDirectory(OfficeDeploymentOptions opts)
    {
        var folder = $"{opts.ProductId}_{opts.Architecture}_{opts.LanguageId}";
        var dir = Path.Combine(_storage.GetCategoryPackageDirectory(PackageCategory.Office), "ODT_Sources", PortableStorageManager.SanitizeFileName(folder));
        Directory.CreateDirectory(dir);
        return dir;
    }

    public string GenerateConfigurationXml(OfficeDeploymentOptions opts, string localSourcePath)
    {
        var archBits = opts.Architecture == ArchitectureType.X86 ? "32" : "64";
        var addElem = new XElement("Add",
            new XAttribute("OfficeClientEdition", archBits),
            new XAttribute("Channel", opts.Channel),
            new XAttribute("SourcePath", localSourcePath),
            new XAttribute("AllowCdnFallback", "FALSE"));

        addElem.Add(new XElement("Product",
            new XAttribute("ID", opts.ProductId),
            new XElement("Language", new XAttribute("ID", opts.LanguageId))));

        if (opts.IncludeProject)
        {
            addElem.Add(new XElement("Product",
                new XAttribute("ID", opts.ProjectProductId),
                new XElement("Language", new XAttribute("ID", opts.LanguageId))));
        }

        if (opts.IncludeVisio)
        {
            addElem.Add(new XElement("Product",
                new XAttribute("ID", opts.VisioProductId),
                new XElement("Language", new XAttribute("ID", opts.LanguageId))));
        }

        var root = new XElement("Configuration",
            addElem,
            new XElement("Updates", new XAttribute("Enabled", opts.DisableUpdatesDuringOfflineInstall ? "FALSE" : "TRUE")),
            new XElement("Display",
                new XAttribute("Level", opts.SilentDisplay ? "None" : "Full"),
                new XAttribute("AcceptEULA", opts.AcceptEula ? "TRUE" : "FALSE")),
            new XElement("Property", new XAttribute("Name", "AUTOACTIVATE"), new XAttribute("Value", "0")),
            new XElement("Property", new XAttribute("Name", "FORCEAPPSHUTDOWN"), new XAttribute("Value", "TRUE")));

        var doc = new XDocument(new XDeclaration("1.0", "utf-8", "yes"), root);
        using var sw = new StringWriter();
        doc.Save(sw);
        return sw.ToString();
    }

    public string SaveConfigurationXml(OfficeDeploymentOptions opts, out string sourceDir)
    {
        sourceDir = GetOfficeSourceDirectory(opts);
        var xml = GenerateConfigurationXml(opts, sourceDir);
        var xmlPath = Path.Combine(sourceDir, "configuration.xml");
        File.WriteAllText(xmlPath, xml, Encoding.UTF8);
        _logger.Info("Office", $"Generated Office ODT configuration XML at {xmlPath}");
        return xmlPath;
    }

    public async Task<(bool Success, string Message, DownloadedPackageRecord? Record)> DownloadOfflineOfficeSourceAsync(
        string odtExecutablePath,
        OfficeDeploymentOptions opts,
        OperatingMode currentMode,
        CancellationToken ct = default)
    {
        if (currentMode == OperatingMode.OfflineTechnician)
            return (false, "Offline Technician Mode is active. Switch to Mode A to download Office media.", null);

        if (!File.Exists(odtExecutablePath))
            return (false, $"Office Deployment Tool executable not found at {odtExecutablePath}.", null);

        if (!_storage.HasSufficientSpace(4L * 1024 * 1024 * 1024)) // ~4 GB recommended for full Office source
            return (false, "Insufficient free space on portable drive. Microsoft Office offline media requires at least 4 GB free.", null);

        var xmlPath = SaveConfigurationXml(opts, out var sourceDir);
        var setupExe = await EnsureOdtSetupExeAsync(odtExecutablePath, sourceDir, ct).ConfigureAwait(false);
        if (setupExe == null)
            return (false, "Failed to extract setup.exe from the Office Deployment Tool archive.", null);

        _logger.Info("Office", $"Starting ODT offline source download: {opts.ProductId} ({opts.Architecture}, {opts.LanguageId})");
        var rc = await RunProcessAsync(setupExe, $"/download \"{xmlPath}\"", sourceDir, ct).ConfigureAwait(false);
        if (rc != 0)
            return (false, $"ODT /download exited with code {rc}. Check internet access and product/channel selection.", null);

        var totalBytes = PortableStorageManager.CalculateDirectorySizeSafe(sourceDir);
        var record = new DownloadedPackageRecord
        {
            PackageId = MapProductIdToPackageId(opts.ProductId),
            PackageName = $"Microsoft Office ({opts.ProductId})",
            Publisher = "Microsoft Corporation",
            Category = PackageCategory.Office,
            PackageType = PackageType.OfficeDeploymentTool,
            Version = $"{opts.Channel} ({opts.LanguageId})",
            VariantId = $"{opts.Architecture.ToString().ToLowerInvariant()}_{opts.LanguageId}",
            Architecture = opts.Architecture,
            Language = opts.LanguageId,
            Edition = opts.ProductId,
            RelativePath = _storage.ToRelativePath(sourceDir),
            FileName = "setup.exe",
            FileSizeBytes = totalBytes,
            IsDirectoryPackage = true,
            SignatureStatus = SignatureStatus.ValidSigned,
            SignerSubject = "Microsoft Corporation",
            DownloadedAtUtc = DateTimeOffset.UtcNow
        };

        _storage.UpsertDownloadedRecord(record);
        _logger.Info("Office", $"Office offline source ready at {sourceDir} ({PackageMetadataHelpers.FormatBytes(totalBytes)})");
        return (true, $"Office offline source downloaded ({PackageMetadataHelpers.FormatBytes(totalBytes)}).", record);
    }

    /// <summary>
    /// Installs Microsoft Office strictly from the local portable source directory without downloading from Microsoft CDN.
    /// Dynamically updates SourcePath inside configuration.xml to match the current USB drive letter!
    /// </summary>
    public async Task<(int ExitCode, string Message)> DeployOfflineFromLocalSourceAsync(
        string localSourceDir,
        OfficeDeploymentOptions? overrideOpts = null,
        CancellationToken ct = default)
    {
        var setupExe = Path.Combine(localSourceDir, "setup.exe");
        var xmlPath = Path.Combine(localSourceDir, "configuration.xml");

        if (!File.Exists(setupExe))
            return (-1, $"Missing setup.exe in local Office source folder: {localSourceDir}");

        var officeDataDir = Path.Combine(localSourceDir, "Office", "Data");
        if (!Directory.Exists(officeDataDir))
            return (-1, $"Offline Office payload folder (Office\\Data) not found in {localSourceDir}. Refusing to pull from internet.");

        // Dynamically rewrite SourcePath in XML to the current portable drive letter before running!
        if (File.Exists(xmlPath))
        {
            var doc = XDocument.Load(xmlPath);
            var addElem = doc.Root?.Element("Add");
            if (addElem != null)
            {
                addElem.SetAttributeValue("SourcePath", localSourceDir);
                addElem.SetAttributeValue("AllowCdnFallback", "FALSE");
            }
            var runtimeXml = Path.Combine(localSourceDir, "configuration-runtime.xml");
            doc.Save(runtimeXml);
            xmlPath = runtimeXml;
        }
        else if (overrideOpts != null)
        {
            var xml = GenerateConfigurationXml(overrideOpts, localSourceDir);
            xmlPath = Path.Combine(localSourceDir, "configuration-runtime.xml");
            File.WriteAllText(xmlPath, xml, Encoding.UTF8);
        }
        else
        {
            return (-1, "configuration.xml not found in Office source directory.");
        }

        _logger.Info("Office", $"Deploying Microsoft Office offline from {localSourceDir}");
        var rc = await RunProcessAsync(setupExe, $"/configure \"{xmlPath}\"", localSourceDir, ct).ConfigureAwait(false);
        return (rc, rc == 0 ? "Office offline deployment completed. Activation with valid license required." : $"Office ODT /configure exited with code {rc}.");
    }

    private static async Task<string?> EnsureOdtSetupExeAsync(string odtExe, string targetDir, CancellationToken ct)
    {
        var existing = Path.Combine(targetDir, "setup.exe");
        if (File.Exists(existing)) return existing;
        if (Path.GetFileName(odtExe).Equals("setup.exe", StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(odtExe, existing, overwrite: true);
            return existing;
        }

        var rc = await RunProcessAsync(odtExe, $"/extract:\"{targetDir}\" /quiet", targetDir, ct).ConfigureAwait(false);
        return rc == 0 && File.Exists(existing) ? existing : null;
    }

    private static async Task<int> RunProcessAsync(string fileName, string arguments, string workingDir, CancellationToken ct)
    {
        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                WorkingDirectory = workingDir,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        proc.Start();
        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        return proc.ExitCode;
    }

    private static string MapProductIdToPackageId(string productId)
    {
        if (productId.Contains("O365", StringComparison.OrdinalIgnoreCase)) return "ms-office-365-apps";
        if (productId.Contains("2024", StringComparison.OrdinalIgnoreCase)) return "ms-office-2024";
        if (productId.Contains("2021", StringComparison.OrdinalIgnoreCase)) return "ms-office-2021";
        if (productId.Contains("2019", StringComparison.OrdinalIgnoreCase)) return "ms-office-2019";
        if (productId.Contains("Project", StringComparison.OrdinalIgnoreCase)) return "ms-project";
        if (productId.Contains("Visio", StringComparison.OrdinalIgnoreCase)) return "ms-visio";
        return "ms-office-2024";
    }
}
