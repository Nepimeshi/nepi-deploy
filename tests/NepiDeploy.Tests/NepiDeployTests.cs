using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using NepiDeploy.Catalog;
using NepiDeploy.Core;
using NepiDeploy.Core.Logging;
using NepiDeploy.Core.Models;
using NepiDeploy.Core.Security;
using NepiDeploy.Core.Storage;
using NepiDeploy.Core.SystemInfo;
using NepiDeploy.Download;
using NepiDeploy.Hardware;
using NepiDeploy.Install;
using NepiDeploy.Reporting;
using Xunit;
using Xunit.Abstractions;

namespace NepiDeploy.Tests;

public sealed class NepiDeployTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly ITestOutputHelper _output;

    public NepiDeployTests(ITestOutputHelper output)
    {
        _output = output;
        _tempRoot = Path.Combine(Path.GetTempPath(), "NepiDeployTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); } catch { }
    }

    [Fact]
    public void PortableStorage_CreatesCompleteHierarchy_AndSurvivesDirectoryRelocation()
    {
        var dirA = Path.Combine(_tempRoot, "DriveE_NepiDeploy");
        var storageA = new PortableStorageManager(dirA);
        storageA.EnsureDirectoryStructure();

        // Verify all 15 category directories exist
        foreach (PackageCategory cat in Enum.GetValues<PackageCategory>())
        {
            Assert.True(Directory.Exists(storageA.GetCategoryPackageDirectory(cat)));
        }

        // Simulate downloaded file promoted atomically from Temp -> Packages
        var partFile = storageA.GetTempDownloadFilePath("7zip", "24.08", "7z2408-x64.exe");
        File.WriteAllText(partFile, "dummy-installer-payload");
        var promoted = storageA.PromoteTempFileToPackage(partFile, PackageCategory.Utilities, "7zip", "24.08", "x64", "7z2408-x64.exe");
        Assert.False(File.Exists(partFile));
        Assert.True(File.Exists(promoted));

        storageA.UpsertDownloadedRecord(new DownloadedPackageRecord
        {
            PackageId = "7zip",
            PackageName = "7-Zip",
            Category = PackageCategory.Utilities,
            Version = "24.08",
            VariantId = "x64",
            RelativePath = storageA.ToRelativePath(promoted),
            FileName = "7z2408-x64.exe",
            FileSizeBytes = new FileInfo(promoted).Length
        });

        // Move entire portable folder to simulate plugging USB into another PC under a different drive letter!
        var dirB = Path.Combine(_tempRoot, "DriveG_Relocated_NepiDeploy");
        Directory.Move(dirA, dirB);

        var storageB = new PortableStorageManager(dirB);
        var loaded = storageB.LoadDownloadedLibrary();
        Assert.Single(loaded);
        Assert.True(File.Exists(storageB.ResolveRelativePath(loaded[0].RelativePath)));
    }

    [Fact]
    public void Catalog_CoversAll15Categories_TypeActions_AndLicenseRules()
    {
        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();
        var catalog = new CatalogRepository(storage);
        var all = catalog.GetAll();

        foreach (PackageCategory cat in Enum.GetValues<PackageCategory>())
        {
            Assert.Contains(all, m => m.Category == cat);
        }

        // Verify Office 2024 and Microsoft 365 (2026 builds) are distinct — no fake Office 2026 perpetual
        Assert.NotNull(catalog.GetById("ms-office-2024"));
        Assert.NotNull(catalog.GetById("ms-office-365-apps"));
        Assert.DoesNotContain(all, m => m.Name.Contains("Office 2026", StringComparison.OrdinalIgnoreCase));

        // Verify Nepi DNS non-commercial license & GitHub release asset pattern
        var nepiDns = catalog.GetById("nepi-dns")!;
        Assert.Equal(LicenseClassification.NonCommercialOnly, nepiDns.License.Classification);
        Assert.False(nepiDns.License.CommercialUsePermitted);
        Assert.Contains("Nepi\\.DNS\\.Setup", nepiDns.Source.GitHubAssetPattern);

        // Verify PdaNet+ Windows and Android APK are separate packages with distinct PackageTypes
        var pdaWin = catalog.GetById("pdanet-windows")!;
        var pdaApk = catalog.GetById("pdanet-android-apk")!;
        Assert.Equal(PackageType.ExeInstaller, pdaWin.PackageType);
        Assert.Equal(PackageType.AndroidApk, pdaApk.PackageType);
        Assert.NotEqual("Install", PackageMetadataHelpers.ActionButtonLabel(pdaApk.PackageType));
        Assert.NotEqual("Install", PackageMetadataHelpers.ActionButtonLabel(PackageType.BootableIso));
        Assert.NotEqual("Install", PackageMetadataHelpers.ActionButtonLabel(PackageType.DiagnosticBenchmark));
        Assert.NotEqual("Install", PackageMetadataHelpers.ActionButtonLabel(PackageType.PortableZip));

        // Verify IDM commercial warning
        var idm = catalog.GetById("idm")!;
        Assert.Equal(LicenseClassification.PaidCommercialLicenseRequired, idm.License.Classification);
        Assert.True(idm.License.RequiresCommercialWarning);
    }

    [Fact]
    public void OfflineMode_StrictlyBlocksDownloadAttempts()
    {
        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();
        var catalog = new CatalogRepository(storage);
        var logger = new PortableFileLogger(storage.LogsDirectory);
        var settings = new AppSettings { Mode = OperatingMode.OfflineTechnician };

        using var dm = new DownloadManagerService(storage, catalog, logger, () => settings);
        var pkg = catalog.GetById("7zip")!;
        var ex = Assert.Throws<InvalidOperationException>(() => dm.EnqueueDownload(pkg, pkg.GetDefaultVariant()));
        Assert.Contains("Offline Technician Mode", ex.Message);
    }

    [Fact]
    public async Task DownloadManager_SupportsRangeResume_Sha256Verification_AndAtomicPromotion()
    {
        var payload = Encoding.UTF8.GetBytes(new string('N', 128 * 1024));
        var expectedSha = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();

        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();
        var catalog = new CatalogRepository(storage);
        var logger = new PortableFileLogger(storage.LogsDirectory);
        var settings = new AppSettings { Mode = OperatingMode.PrepareAndDownload, VerifyAuthenticodeSignatures = false };

        var testManifest = new PackageManifest
        {
            Id = "unit-test-pkg",
            Name = "Unit Test Package",
            Publisher = "Nepi Test",
            Version = "1.2.3",
            Category = PackageCategory.Utilities,
            PackageType = PackageType.PortableExe,
            ExpectAuthenticodeSignature = false,
            Source = new SourceSpec { Adapter = "DirectUrl", DirectDownloadUrl = "https://official.example/test.bin" },
            Variants = new()
            {
                new PackageVariant
                {
                    VariantId = "x64",
                    Architecture = ArchitectureType.X64,
                    ExpectedFileName = "test.bin",
                    ExpectedSha256 = expectedSha
                }
            }
        };
        catalog.SaveManifest(testManifest);

        // Pre-seed a partial .part file representing an interrupted download at 50%
        var partPath = storage.GetTempDownloadFilePath("unit-test-pkg", "1.2.3", "test.bin");
        await File.WriteAllBytesAsync(partPath, payload[..(payload.Length / 2)]);

        var handler = new RangeMockHttpHandler(payload);
        using var dm = new DownloadManagerService(storage, catalog, logger, () => settings, handler);

        var tcs = new TaskCompletionSource<DownloadQueueItem>();
        dm.ItemUpdated += (_, item) =>
        {
            if (item.Status is DownloadStatus.Completed or DownloadStatus.Failed)
                tcs.TrySetResult(item);
        };

        dm.EnqueueDownload(testManifest, testManifest.Variants[0]);
        var finalItem = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(DownloadStatus.Completed, finalItem.Status);
        Assert.True(handler.SawRangeResumeHeader);
        Assert.NotNull(finalItem.CompletedRecord);
        Assert.Equal(expectedSha, finalItem.CompletedRecord!.Sha256);
        Assert.True(finalItem.CompletedRecord.Sha256MatchedAuthoritative);
        Assert.False(File.Exists(partPath));
        Assert.True(File.Exists(storage.ResolveRelativePath(finalItem.CompletedRecord.RelativePath)));
    }

    [Fact]
    public void OfficeOdt_GeneratesOfflineXml_WithAllowCdnFallbackFalse()
    {
        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();
        var logger = new PortableFileLogger(storage.LogsDirectory);
        var office = new OfficeDeploymentManager(storage, logger);

        var opts = new OfficeDeploymentOptions
        {
            ProductId = "ProPlus2024Volume",
            Channel = "PerpetualVL2024",
            Architecture = ArchitectureType.X64,
            LanguageId = "es-ES",
            IncludeProject = true,
            IncludeVisio = true
        };

        var xmlPath = office.SaveConfigurationXml(opts, out var sourceDir);
        var xml = File.ReadAllText(xmlPath);

        Assert.Contains("ProPlus2024Volume", xml);
        Assert.Contains("ProjectPro2024Volume", xml);
        Assert.Contains("VisioPro2024Volume", xml);
        Assert.Contains("es-ES", xml);
        Assert.Contains("AllowCdnFallback=\"FALSE\"", xml);
        Assert.Contains(sourceDir, xml);
    }

    [Fact]
    public void DriverCompatibility_BlocksMismatchedGpuVendorAndArchitecture()
    {
        var hwService = new HardwareDetectionService();
        var fakeHw = new HardwareSnapshot
        {
            Gpus = new()
            {
                new GpuInfo { Vendor = GpuVendor.Intel, Model = "Intel UHD Graphics 630", HardwareId = "PCI\\VEN_8086&DEV_3E92" }
            }
        };

        var nvidiaManifest = new PackageManifest { Id = "nvidia-geforce-game-ready", Name = "NVIDIA Driver", DriverGpuVendor = GpuVendor.NVIDIA };
        var intelManifest = new PackageManifest { Id = "intel-arc-iris-graphics", Name = "Intel Driver", DriverGpuVendor = GpuVendor.Intel };

        var nvidiaResult = hwService.AssessDriverCompatibility(nvidiaManifest, ArchitectureType.X64, fakeHw);
        Assert.False(nvidiaResult.IsCompatible);
        Assert.Contains("Hardware mismatch", nvidiaResult.Summary);

        var intelResult = hwService.AssessDriverCompatibility(intelManifest, ArchitectureType.X64, fakeHw);
        Assert.True(intelResult.IsCompatible);

        var wrongArchResult = hwService.AssessDriverCompatibility(intelManifest, ArchitectureType.Arm64, fakeHw);
        Assert.False(wrongArchResult.IsCompatible);
    }

    [Fact]
    public void SequentialQueue_BlocksUnsafeTypes_AndPersistsAcrossRestart()
    {
        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();
        var catalog = new CatalogRepository(storage);
        var logger = new PortableFileLogger(storage.LogsDirectory);
        var hw = new HardwareDetectionService();
        var verifier = new InstallationVerifier(hw);
        var office = new OfficeDeploymentManager(storage, logger);
        var router = new PackageExecutionRouter(storage, verifier, office, hw, logger);
        var settings = new AppSettings();

        var queue1 = new SequentialInstallEngine(storage, catalog, router, verifier, logger, () => settings);

        // Safety guards
        var (okFur, _) = queue1.Enqueue(catalog.GetById("furmark")!, new DownloadedPackageRecord());
        var (okDdu, _) = queue1.Enqueue(catalog.GetById("ddu")!, new DownloadedPackageRecord());
        var (okIso, _) = queue1.Enqueue(catalog.GetById("rescuezilla-iso")!, new DownloadedPackageRecord());
        var (okApk, _) = queue1.Enqueue(catalog.GetById("pdanet-android-apk")!, new DownloadedPackageRecord());
        Assert.False(okFur);
        Assert.False(okDdu);
        Assert.False(okIso);
        Assert.False(okApk);

        // Valid EXE installer persists across restart
        var (ok7z, _) = queue1.Enqueue(catalog.GetById("7zip")!, new DownloadedPackageRecord { RecordId = "r1", Version = "24.08" });
        Assert.True(ok7z);

        var queue2 = new SequentialInstallEngine(storage, catalog, router, verifier, logger, () => settings);
        Assert.Single(queue2.GetQueueSnapshot());
        Assert.Equal("7zip", queue2.GetQueueSnapshot()[0].PackageId);
    }

    [Fact]
    public async Task HardwareDetection_AndReports_AndAuthenticodeVerification_WorkOnLiveWindows()
    {
        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();

        var hwSvc = new HardwareDetectionService();
        var snap = await hwSvc.CollectAsync();
        Assert.False(string.IsNullOrWhiteSpace(snap.Cpu.Model));
        Assert.True(snap.Ram.TotalPhysicalBytes > 0);
        Assert.NotEmpty(snap.StorageDrives);

        var reporting = new ReportingAndHistoryService(storage);
        var hwTxt = reporting.ExportHardwareReportTxt(snap);
        var hwHtml = reporting.ExportHardwareReportHtml(snap);
        Assert.True(File.Exists(hwTxt));
        Assert.True(File.Exists(hwHtml));
        Assert.Contains("DATA OBTAINED DIRECTLY FROM WINDOWS", File.ReadAllText(hwTxt));
        Assert.Contains("INFORMATION THAT COULD NOT BE DETECTED", File.ReadAllText(hwTxt));

        reporting.RecordInstall(new InstallQueueItem
        {
            PackageId = "7zip",
            PackageName = "7-Zip",
            Version = "24.08",
            Status = InstallStatus.InstalledAndVerified,
            ResultMessage = "Verified via Uninstall Registry"
        });
        var hist = reporting.LoadInstallHistory();
        Assert.True(File.Exists(reporting.ExportInstallationReportTxt(hist)));
        Assert.True(File.Exists(reporting.ExportInstallationReportHtml(hist)));
        Assert.True(File.Exists(reporting.ExportInstallationReportCsv(hist)));

        // Verify real embedded Authenticode signature on signed Microsoft executable
        var signedExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
        if (!File.Exists(signedExe)) signedExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dotnet", "dotnet.exe");
        var sigRes = await FileVerificationService.VerifyFileAsync(signedExe, expectedPublisherHint: ".NET", checkAuthenticode: true, offlineMode: true);
        Assert.Equal(64, sigRes.Sha256.Length);
        Assert.Equal(SignatureStatus.ValidSigned, sigRes.SignatureStatus);
        Assert.False(string.IsNullOrWhiteSpace(sigRes.SignerSubject));

        // Verify MemoryProfileManager
        var mem = MemoryProfileManager.Evaluate();
        Assert.True(mem.TotalPhysicalGb > 1.0);
        Assert.True(mem.ProcessWorkingSetBytes > 0);
    }

    [Fact]
    public async Task LiveAdapters_ResolveNepiDnsGitHubRelease_AndPdaNetOfficialLinks()
    {
        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();
        var catalog = new CatalogRepository(storage);
        var logger = new PortableFileLogger(storage.LogsDirectory);
        var settings = new AppSettings { Mode = OperatingMode.PrepareAndDownload };
        using var dm = new DownloadManagerService(storage, catalog, logger, () => settings);

        // Test #20: Nepi DNS GitHub Release detection
        var nepi = catalog.GetById("nepi-dns")!;
        var nepiRes = await dm.CheckLatestReleaseOnlineAsync(nepi, nepi.GetDefaultVariant(), "en-US");
        Assert.True(nepiRes.CanAutoDownload);
        Assert.Contains("Nepi.DNS.Setup.exe", nepiRes.FileName, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("github.com/Nepimeshi/nepi-dns/releases/download/", nepiRes.DownloadUrl);

        // Test #21: PdaNet+ Windows & Android companion packages resolved separately from pdanet.co
        var pdaWin = catalog.GetById("pdanet-windows")!;
        var pdaApk = catalog.GetById("pdanet-android-apk")!;
        var winRes = await dm.CheckLatestReleaseOnlineAsync(pdaWin, pdaWin.GetDefaultVariant(), "en-US");
        var apkRes = await dm.CheckLatestReleaseOnlineAsync(pdaApk, pdaApk.GetDefaultVariant(), "en-US");
        Assert.True(winRes.CanAutoDownload);
        Assert.EndsWith(".exe", winRes.FileName, StringComparison.OrdinalIgnoreCase);
        Assert.True(apkRes.CanAutoDownload);
        Assert.EndsWith(".apk", apkRes.FileName, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("https://pdanet.co/", apkRes.DownloadUrl, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UnifiedLibraryState_PersistsSelectionsFailuresAndStatusesAcrossRestarts()
    {
        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();

        var store1 = new UnifiedLibraryStateStore(storage.SettingsDirectory);
        var state = store1.Load();
        state.SelectedPackageIds.Add("google-chrome-enterprise");
        state.SelectedPackageIds.Add("7zip");
        state.CollapsedCategories.Add("ISO");
        state.FailedDownloadReasons["vlc"] = "Connection reset";
        state.VerificationFailedPackages["idm"] = true;
        state.LastRecordedInstallStatuses["7zip"] = InstallStatus.InstalledAndVerified;
        store1.Save(state);

        // Reload in a fresh store instance (simulating app restart)
        var store2 = new UnifiedLibraryStateStore(storage.SettingsDirectory);
        var reloaded = store2.Load();
        Assert.Contains("google-chrome-enterprise", reloaded.SelectedPackageIds);
        Assert.Contains("7zip", reloaded.SelectedPackageIds);
        Assert.Contains("ISO", reloaded.CollapsedCategories);
        Assert.Equal("Connection reset", reloaded.FailedDownloadReasons["vlc"]);
        Assert.True(reloaded.VerificationFailedPackages["idm"]);
        Assert.Equal(InstallStatus.InstalledAndVerified, reloaded.LastRecordedInstallStatuses["7zip"]);
    }

    [Fact]
    public void CategoryOverlapDetector_FlagsMultipleOfficeAndPdfSelections()
    {
        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();
        var catalog = new CatalogRepository(storage);
        var all = catalog.GetAll();

        var office2024 = catalog.GetById("ms-office-2024")!;
        var office2021 = catalog.GetById("ms-office-2021")!;
        var adobe = catalog.GetById("adobe-acrobat-reader")!;
        var sumatra = catalog.GetById("sumatrapdf")!;

        // Selecting Office 2021 when Office 2024 is already selected must flag Office 2024
        var existingOffice = CategoryOverlapDetector.FindExistingInSameCategory(office2021, new[] { office2024.Id }, all);
        Assert.Single(existingOffice);
        Assert.Equal("ms-office-2024", existingOffice[0].Id);

        // Pre-install overlap check flags both Office and PDF duplicates
        var overlaps = CategoryOverlapDetector.FindAllCategoryOverlaps(new[] { office2024, office2021, adobe, sumatra });
        Assert.Equal(2, overlaps.Count);
        Assert.All(overlaps, o => Assert.True(o.IsHighConflictRisk));
    }

    [Fact]
    public async Task DownloadManager_RejectsHtmlErrorPages_AndPreservesBinaryIntegrity()
    {
        var htmlBytes = Encoding.UTF8.GetBytes("<!DOCTYPE html><html><head><title>404</title></head><body>Not found</body></html>");
        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();
        var catalog = new CatalogRepository(storage);
        var logger = new PortableFileLogger(storage.LogsDirectory);
        var settings = new AppSettings { Mode = OperatingMode.PrepareAndDownload, VerifyAuthenticodeSignatures = false };

        var manifest = new PackageManifest
        {
            Id = "html-trap-pkg",
            Name = "HTML Trap Test",
            Publisher = "Test",
            Version = "1.0",
            Category = PackageCategory.Utilities,
            PackageType = PackageType.ExeInstaller,
            ExpectAuthenticodeSignature = false,
            Source = new SourceSpec { Adapter = "DirectUrl", DirectDownloadUrl = "https://official.example/fake-setup.exe" },
            Variants = new() { new PackageVariant { VariantId = "x64", Architecture = ArchitectureType.X64, ExpectedFileName = "fake-setup.exe" } }
        };
        catalog.SaveManifest(manifest);

        var handler = new HtmlTrapMockHandler(htmlBytes);
        using var dm = new DownloadManagerService(storage, catalog, logger, () => settings, handler);

        var tcs = new TaskCompletionSource<DownloadQueueItem>();
        dm.ItemUpdated += (_, item) =>
        {
            if (item.Status is DownloadStatus.Completed or DownloadStatus.Failed)
                tcs.TrySetResult(item);
        };

        dm.EnqueueDownload(manifest, manifest.Variants[0]);
        var finalItem = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(DownloadStatus.Failed, finalItem.Status);
        Assert.Contains("HTML", finalItem.ErrorMessage ?? "", StringComparison.OrdinalIgnoreCase);
        Assert.Empty(storage.LoadDownloadedLibrary());
    }

    [Fact]
    public void CatalogRepository_UpgradesStaleBuiltInManifests_WhilePreservingCustomUserManifests()
    {
        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();

        // Simulate an older portable install with stale broken CrystalDiskInfo JSON + a custom user JSON
        File.WriteAllText(Path.Combine(storage.CatalogDirectory, "crystaldiskinfo.json"),
            """{"Id":"crystaldiskinfo","Name":"Old CDI","Source":{"Adapter":"GitHubRelease","GitHubOwner":"hiyohiyo","GitHubRepo":"CrystalDiskInfo"}}""");
        File.WriteAllText(Path.Combine(storage.CatalogDirectory, "custom-user-tool.json"),
            """{"Id":"custom-user-tool","Name":"My Custom Tool","Category":"Utilities","PackageType":"PortableExe","Source":{"Adapter":"DirectUrl","DirectDownloadUrl":"https://example.com/tool.exe"}}""");

        var catalog = new CatalogRepository(storage);
        var cdi = catalog.GetById("crystaldiskinfo")!;
        var custom = catalog.GetById("custom-user-tool");

        Assert.Equal("CrystalMarkOfficial", cdi.Source.Adapter);
        Assert.Equal(2, cdi.Variants.Count);
        Assert.NotNull(custom);
        Assert.Equal("My Custom Tool", custom!.Name);
    }

    [Fact]
    public async Task LiveAudit_AllAutomatedCatalogPackages_ResolveAndPassHeaderValidation()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("NEPI_RUN_LIVE_AUDIT"), "1", StringComparison.Ordinal))
            return;

        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();
        var catalog = new CatalogRepository(storage);
        var logger = new PortableFileLogger(storage.LogsDirectory);
        var settings = new AppSettings { Mode = OperatingMode.PrepareAndDownload };
        using var dm = new DownloadManagerService(storage, catalog, logger, () => settings);

        var all = catalog.GetAll();
        var failures = new List<string>();
        int autoChecked = 0;
        int manualCount = 0;

        foreach (var manifest in all)
        {
            bool isManual = manifest.Source.Adapter is "OfficialWebManual" or "NvidiaDriver" or "AmdDriver" or "IntelDriver" || manifest.Source.ImportOnly;
            if (isManual)
            {
                manualCount++;
                _output.WriteLine($"[MANUAL] {manifest.Id,-28} | {manifest.Source.Adapter,-18} | {manifest.Source.ImportGuidance}");
                continue;
            }

            // Check default variant, plus secondary variants for key multi-variant packages
            var variantsToCheck = manifest.Id is "sharex" or "crystaldiskinfo" or "crystaldiskmark" or "furmark" or "memtest86" or "cpu-z" or "hwmonitor" or "hwinfo64"
                ? manifest.Variants
                : new List<PackageVariant> { manifest.GetDefaultVariant(ArchitectureType.X64) };

            foreach (var variant in variantsToCheck)
            {
                autoChecked++;
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(25));
                    var resolved = await dm.CheckLatestReleaseOnlineAsync(manifest, variant, "en-US", cts.Token);
                    if (!resolved.CanAutoDownload || string.IsNullOrWhiteSpace(resolved.DownloadUrl))
                    {
                        var msg = $"[FAIL-RESOLVE] {manifest.Id} ({variant.VariantId}) via {manifest.Source.Adapter}: {resolved.GuidanceMessage}";
                        failures.Add(msg);
                        _output.WriteLine(msg);
                        continue;
                    }

                    var hdr = await dm.ValidateResolvedAssetHeadersAsync(resolved, cts.Token);
                    if (!hdr.Ok)
                    {
                        var msg = $"[FAIL-HEADER] {manifest.Id} ({variant.VariantId}) via {manifest.Source.Adapter} -> {resolved.DownloadUrl}: {hdr.Message}";
                        failures.Add(msg);
                        _output.WriteLine(msg);
                        continue;
                    }

                    var sizeStr = hdr.ContentLength.HasValue ? PackageMetadataHelpers.FormatBytes(hdr.ContentLength.Value) : "chunked";
                    var shaTag = string.IsNullOrWhiteSpace(resolved.AuthoritativeSha256) ? "no-sha" : "SHA256";
                    _output.WriteLine($"[OK]     {manifest.Id,-28} ({variant.VariantId,-13}) | {manifest.Source.Adapter,-22} | v={resolved.Version,-16} | {sizeStr,-10} | {shaTag,-6} | {resolved.FileName}");
                }
                catch (Exception ex)
                {
                    var msg = $"[FAIL-EX] {manifest.Id} ({variant.VariantId}) via {manifest.Source.Adapter}: {ex.Message}";
                    failures.Add(msg);
                    _output.WriteLine(msg);
                }
            }
        }

        _output.WriteLine($"SUMMARY: {autoChecked} automated package/variant checks, {manualCount} manual-only vendor portals, {failures.Count} failures.");
        Assert.True(failures.Count == 0, "Catalog download integration failures:\n" + string.Join("\n", failures));
    }

    [Fact]
    public async Task LiveDownloadE2E_FixedPackages_DownloadVerifyAndPersistAcrossRestart()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("NEPI_RUN_LIVE_E2E"), "1", StringComparison.Ordinal))
            return;

        var storage = new PortableStorageManager(_tempRoot);
        storage.EnsureDirectoryStructure();
        var catalog = new CatalogRepository(storage);
        var logger = new PortableFileLogger(storage.LogsDirectory);
        var settings = new AppSettings
        {
            Mode = OperatingMode.PrepareAndDownload,
            VerifySha256WhenAvailable = true,
            VerifyAuthenticodeSignatures = true,
            MaxConcurrentDownloads = 2
        };

        // End-to-end real download tests for all 6 user-flagged packages + Memtest86+ + DDU + CPU-Z
        var targets = new (string Id, string VariantId)[]
        {
            ("crystaldiskinfo", "portable"),
            ("crystaldiskmark", "portable"),
            ("gpu-z", "portable"),
            ("furmark", "portable-x64"),
            ("memtest86", "uefi-usb"),
            ("memtest86-plus", "iso-x64"),
            ("cpu-z", "portable"),
            ("ddu", "portable"),
            ("sharex", "x64")
        };

        using (var dm = new DownloadManagerService(storage, catalog, logger, () => settings))
        {
            foreach (var (pkgId, variantId) in targets)
            {
                var manifest = catalog.GetById(pkgId)!;
                var variant = manifest.Variants.First(v => v.VariantId.Equals(variantId, StringComparison.OrdinalIgnoreCase));

                var tcs = new TaskCompletionSource<DownloadQueueItem>(TaskCreationOptions.RunContinuationsAsynchronously);
                void OnUpdate(object? s, DownloadQueueItem item)
                {
                    if (item.PackageId.Equals(pkgId, StringComparison.OrdinalIgnoreCase) &&
                        item.Status is DownloadStatus.Completed or DownloadStatus.Failed)
                    {
                        tcs.TrySetResult(item);
                    }
                }

                dm.ItemUpdated += OnUpdate;
                try
                {
                    dm.EnqueueDownload(manifest, variant, "en-US");
                    var finished = await tcs.Task.WaitAsync(TimeSpan.FromMinutes(4));
                    Assert.True(finished.Status == DownloadStatus.Completed,
                        $"E2E download failed for {pkgId} ({variantId}): {finished.ErrorMessage}");
                    Assert.NotNull(finished.CompletedRecord);

                    var rec = finished.CompletedRecord!;
                    var fullPath = storage.ResolveRelativePath(rec.RelativePath);
                    Assert.True(File.Exists(fullPath), $"Downloaded file missing on disk: {fullPath}");
                    Assert.True(rec.FileSizeBytes > 50_000, $"Unexpectedly small package for {pkgId}: {rec.FileSizeBytes} B");
                    Assert.Equal(64, rec.Sha256.Length);

                    // GPU-Z and DDU have authoritative SHA-256 hashes — confirm strict match!
                    if (pkgId is "gpu-z" or "ddu")
                    {
                        Assert.True(rec.Sha256MatchedAuthoritative, $"{pkgId} must pass authoritative SHA-256 verification.");
                    }

                    // Signed EXEs must validate Authenticode
                    if (pkgId is "gpu-z" or "sharex")
                    {
                        Assert.NotEqual(SignatureStatus.InvalidOrTampered, rec.SignatureStatus);
                    }

                    _output.WriteLine($"[E2E OK] {pkgId,-18} | v={rec.Version,-12} | {rec.FileName,-34} | {PackageMetadataHelpers.FormatBytes(rec.FileSizeBytes),-10} | SHA256Match={rec.Sha256MatchedAuthoritative,-5} | Sig={rec.SignatureStatus} ({rec.SignerSubject})");
                }
                finally
                {
                    dm.ItemUpdated -= OnUpdate;
                }
            }
        }

        // Verify persistence after restarting Nepi Deploy (fresh PortableStorageManager instance)
        var restartedStorage = new PortableStorageManager(_tempRoot);
        var reloaded = restartedStorage.LoadDownloadedLibrary();
        Assert.Equal(targets.Length, reloaded.Count);
        foreach (var (pkgId, _) in targets)
        {
            var found = reloaded.FirstOrDefault(r => r.PackageId.Equals(pkgId, StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(found);
            Assert.True(File.Exists(restartedStorage.ResolveRelativePath(found!.RelativePath)));
        }
        _output.WriteLine($"[RESTART OK] All {reloaded.Count}/{targets.Length} downloaded packages recognized cleanly after simulated restart.");
    }

    private sealed class HtmlTrapMockHandler : HttpMessageHandler
    {
        private readonly byte[] _html;
        public HtmlTrapMockHandler(byte[] html) => _html = html;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var resp = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(_html)
            };
            resp.Content.Headers.ContentType = new MediaTypeHeaderValue("text/html");
            resp.Content.Headers.ContentLength = _html.Length;
            return Task.FromResult(resp);
        }
    }

    private sealed class RangeMockHttpHandler : HttpMessageHandler
    {
        private readonly byte[] _data;
        public bool SawRangeResumeHeader { get; private set; }

        public RangeMockHttpHandler(byte[] data) => _data = data;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Headers.Range?.Ranges.FirstOrDefault() is { From: long from })
            {
                SawRangeResumeHeader = true;
                var slice = _data[(int)from..];
                var resp = new HttpResponseMessage(HttpStatusCode.PartialContent)
                {
                    Content = new ByteArrayContent(slice)
                };
                resp.Content.Headers.ContentLength = slice.Length;
                resp.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, _data.Length - 1, _data.Length);
                return Task.FromResult(resp);
            }

            var full = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_data) };
            full.Content.Headers.ContentLength = _data.Length;
            return Task.FromResult(full);
        }
    }
}
