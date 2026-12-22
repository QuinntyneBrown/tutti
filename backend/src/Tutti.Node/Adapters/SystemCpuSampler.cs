using System.Runtime.InteropServices;
using Tutti.Node.Seams;

namespace Tutti.Node.Adapters;

/// <summary>
/// Reads host CPU utilization (0–100) without spawning child processes (L2-039 AC6):
/// <c>GetSystemTimes</c> on Windows, <c>/proc/stat</c> on Linux and <c>host_statistics</c> on macOS.
/// The first reading establishes the baseline and returns null; later calls return the utilization
/// since the previous sample.
/// </summary>
public sealed class SystemCpuSampler : ICpuSampler
{
    private readonly Lock _gate = new();
    private (ulong Idle, ulong Total)? _previous;
    private int? _lastPercent;

    public int? ReadPercent()
    {
        RealWorldGuard.Check("CPU sampler");
        if (!TryReadTicks(out var idle, out var total)) return _lastPercent;

        lock (_gate)
        {
            if (_previous is not { } prev)
            {
                _previous = (idle, total);
                return null;
            }
            if (total <= prev.Total || idle < prev.Idle) return _lastPercent;
            var dTotal = total - prev.Total;
            var dIdle = idle - prev.Idle;
            _previous = (idle, total);
            if (dTotal == 0) return _lastPercent;
            var busy = dTotal > dIdle ? dTotal - dIdle : 0UL;
            _lastPercent = (int)Math.Clamp(Math.Round(100.0 * busy / dTotal), 0, 100);
            return _lastPercent;
        }
    }

    private static bool TryReadTicks(out ulong idle, out ulong total)
    {
        try
        {
            if (OperatingSystem.IsWindows()) return TryReadWindows(out idle, out total);
            if (OperatingSystem.IsLinux()) return TryReadLinux(out idle, out total);
            if (OperatingSystem.IsMacOS()) return TryReadMacOs(out idle, out total);
        }
        catch
        {
            // OS counters may be unavailable in restricted sandboxes; degrade gracefully to null.
        }
        idle = 0;
        total = 0;
        return false;
    }

    private static bool TryReadWindows(out ulong idle, out ulong total)
    {
        if (!GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
        {
            idle = 0;
            total = 0;
            return false;
        }
        idle = idleFt.Value;
        // On Windows, kernelTime includes idleTime.
        total = kernelFt.Value + userFt.Value;
        return true;
    }

    private static bool TryReadLinux(out ulong idle, out ulong total)
    {
        var first = File.ReadLines("/proc/stat").FirstOrDefault();
        if (first is null || !first.StartsWith("cpu ", StringComparison.Ordinal))
        {
            idle = 0;
            total = 0;
            return false;
        }
        var parts = first.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 5)
        {
            idle = 0;
            total = 0;
            return false;
        }
        ulong sum = 0;
        for (var i = 1; i < parts.Length; i++)
        {
            if (ulong.TryParse(parts[i], out var v)) sum += v;
        }
        var idleVal = ulong.TryParse(parts[4], out var id) ? id : 0UL;
        var iowait = parts.Length > 5 && ulong.TryParse(parts[5], out var io) ? io : 0UL;
        idle = idleVal + iowait;
        total = sum;
        return total > 0;
    }

    private static bool TryReadMacOs(out ulong idle, out ulong total)
    {
        const int HostCpuLoadInfo = 3;
        var info = new int[4];
        var count = (uint)info.Length;
        if (host_statistics(mach_host_self(), HostCpuLoadInfo, info, ref count) != 0 || count < 4)
        {
            idle = 0;
            total = 0;
            return false;
        }
        var user = (uint)info[0];
        var sys = (uint)info[1];
        var id = (uint)info[2];
        var nice = (uint)info[3];
        idle = id;
        total = (ulong)user + sys + id + nice;
        return total > 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
        public readonly ulong Value => ((ulong)High << 32) | Low;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern uint mach_host_self();

    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern int host_statistics(uint host, int flavor, [Out] int[] hostInfoOut, ref uint hostInfoOutCnt);
}
