using System.Diagnostics;
using NepiDeploy.Core;
using NepiDeploy.Core.SystemInfo;

namespace NepiDeploy.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Support automated headless smoke-test & memory benchmark flag for verification!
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
            var memBefore = MemoryProfileManager.Evaluate(services.Settings.PerformanceProfile);
            MemoryProfileManager.TrimMemory(compactLoh: false);
            var memAfter = MemoryProfileManager.Evaluate(services.Settings.PerformanceProfile);
            var report = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "SMOKE_OK|StartupMs={0}|WorkingSetMB={1:F2}|TrimmedWorkingSetMB={2:F2}|PrivateMB={3:F2}|Profile={4}|Catalog={5}",
                sw.ElapsedMilliseconds,
                memBefore.ProcessWorkingSetBytes / (1024.0 * 1024.0),
                memAfter.ProcessWorkingSetBytes / (1024.0 * 1024.0),
                memAfter.ProcessPrivateBytes / (1024.0 * 1024.0),
                memAfter.EffectiveProfile,
                services.Catalog.TotalCount);
            File.WriteAllText(Path.Combine(services.Storage.LogsDirectory, "smoke-test-result.txt"), report);
            form.Close();
            return;
        }

        Application.Run(new MainForm(services));
    }
}
