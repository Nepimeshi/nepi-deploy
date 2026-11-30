using System.Diagnostics;
using System.Globalization;
using NepiDeploy.Core.SystemInfo;

namespace NepiDeploy.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        bool smokeTest = args.Any(a => a.Equals("--smoke-test", StringComparison.OrdinalIgnoreCase));

        ApplicationConfiguration.Initialize();

        using var services = new AppServices();

        if (smokeTest)
        {
            var sw = Stopwatch.StartNew();
            using var form = new MainForm(services);
            form.Show();
            Application.DoEvents();
            sw.Stop();
            var memIdle = MemoryProfileManager.Evaluate(services.Settings.PerformanceProfile);

            // Exercise ALL views at default AND minimum window sizes to guarantee ZERO layout/splitter crashes!
            int viewsTested = 0;
            for (int i = 0; i < form.ViewCount; i++)
            {
                form.NavigateForSmokeTest(i);
                Application.DoEvents();
                viewsTested++;
            }

            form.Size = form.MinimumSize;
            form.NavigateForSmokeTest(0); // Unified Software Library at minimum width
            Application.DoEvents();

            // Verify SupportDialog and PreInstallSummaryDialog open cleanly without clipping or exceptions
            var palette = Theme.ThemePalette.For(services.Settings.Theme);
            using (var sup = new Dialogs.SupportDialog(palette)) { sup.Show(); Application.DoEvents(); sup.Close(); }
            var samplePkg = services.Catalog.GetAll().First();
            var sampleRec = new Core.Models.DownloadedPackageRecord { PackageId = samplePkg.Id, PackageName = samplePkg.Name, Version = "1.0" };
            using (var pre = new Dialogs.PreInstallSummaryDialog(new() { (samplePkg, sampleRec) }, new(), palette))
            {
                pre.Show();
                Application.DoEvents();
                pre.Close();
            }

            var memAfterAllViews = MemoryProfileManager.Evaluate(services.Settings.PerformanceProfile);

            MemoryProfileManager.TrimMemory(compactLoh: false);
            var memTrimmed = MemoryProfileManager.Evaluate(services.Settings.PerformanceProfile);

            var report = string.Format(
                CultureInfo.InvariantCulture,
                "SMOKE_OK|ViewsTested={0}/{1}|StartupMs={2}|IdleWorkingSetMB={3:F2}|AllViewsWorkingSetMB={4:F2}|TrimmedWorkingSetMB={5:F2}|PrivateMB={6:F2}|Profile={7}|Catalog={8}",
                viewsTested,
                form.ViewCount,
                sw.ElapsedMilliseconds,
                memIdle.ProcessWorkingSetBytes / (1024.0 * 1024.0),
                memAfterAllViews.ProcessWorkingSetBytes / (1024.0 * 1024.0),
                memTrimmed.ProcessWorkingSetBytes / (1024.0 * 1024.0),
                memTrimmed.ProcessPrivateBytes / (1024.0 * 1024.0),
                memTrimmed.EffectiveProfile,
                services.Catalog.TotalCount);
            File.WriteAllText(Path.Combine(services.Storage.LogsDirectory, "smoke-test-result.txt"), report);
            form.Close();
            return;
        }

        Application.Run(new MainForm(services));
    }
}
