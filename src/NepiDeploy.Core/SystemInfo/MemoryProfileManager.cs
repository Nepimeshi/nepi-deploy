using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NepiDeploy.Core.SystemInfo;

public sealed class MemoryProfileSnapshot
{
    public long TotalPhysicalBytes { get; set; }
    public long AvailablePhysicalBytes { get; set; }
    public double TotalPhysicalGb => TotalPhysicalBytes / (1024.0 * 1024.0 * 1024.0);
    public double AvailablePhysicalGb => AvailablePhysicalBytes / (1024.0 * 1024.0 * 1024.0);
    public PerformanceProfile DetectedProfile { get; set; }
    public PerformanceProfile EffectiveProfile { get; set; }
    public int RecommendedMaxConcurrentDownloads { get; set; }
    public int RecommendedIconCacheLimit { get; set; }
    public int RecommendedCatalogBatchSize { get; set; }
    public bool AggressiveResourceCleanup { get; set; }
    public long ProcessWorkingSetBytes { get; set; }
    public long ProcessPrivateBytes { get; set; }
}

/// <summary>
/// Inspects system RAM via Win32 GlobalMemoryStatusEx and manages Low-Memory (<=4GB), Balanced (<=8GB),
/// and Performance (>8GB) operating profiles without continuous polling.
/// </summary>
public static class MemoryProfileManager
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    public static MemoryProfileSnapshot Evaluate(PerformanceProfile configuredOverride = PerformanceProfile.Auto)
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        GlobalMemoryStatusEx(ref mem);

        double totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
        var detected = totalGb <= 4.5
            ? PerformanceProfile.LowMemory
            : totalGb <= 8.5
                ? PerformanceProfile.Balanced
                : PerformanceProfile.Performance;

        var effective = configuredOverride == PerformanceProfile.Auto ? detected : configuredOverride;

        using var proc = Process.GetCurrentProcess();
        proc.Refresh();

        return new MemoryProfileSnapshot
        {
            TotalPhysicalBytes = (long)mem.ullTotalPhys,
            AvailablePhysicalBytes = (long)mem.ullAvailPhys,
            DetectedProfile = detected,
            EffectiveProfile = effective,
            RecommendedMaxConcurrentDownloads = effective switch
            {
                PerformanceProfile.LowMemory => 1,
                PerformanceProfile.Balanced => 2,
                _ => 4
            },
            RecommendedIconCacheLimit = effective switch
            {
                PerformanceProfile.LowMemory => 24,
                PerformanceProfile.Balanced => 64,
                _ => 128
            },
            RecommendedCatalogBatchSize = effective switch
            {
                PerformanceProfile.LowMemory => 25,
                PerformanceProfile.Balanced => 50,
                _ => 100
            },
            AggressiveResourceCleanup = effective == PerformanceProfile.LowMemory,
            ProcessWorkingSetBytes = proc.WorkingSet64,
            ProcessPrivateBytes = proc.PrivateMemorySize64
        };
    }

    /// <summary>
    /// Releases unused GC memory and trims working set (used on minimize or Low-Memory screen transitions).
    /// </summary>
    public static void TrimMemory(bool compactLoh = false)
    {
        try
        {
            if (compactLoh)
            {
                System.Runtime.GCSettings.LargeObjectHeapCompactionMode =
                    System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
            }
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false);
            using var proc = Process.GetCurrentProcess();
            EmptyWorkingSet(proc.Handle);
        }
        catch
        {
            // Best effort
        }
    }
}
