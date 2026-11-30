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

namespace NepiDeploy.Tests;

public sealed class NepiDeployTests : IDisposable
{
    private readonly string _tempRoot;

    public NepiDeployTests()
    {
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
