using System.Runtime.InteropServices;
using System.Diagnostics;

namespace Tutti.Node.Telemetry;

internal static class ProcessIo
{
    // Darwin rusage_info_v2 ends with two byte counters after a UUID and 16 uint64s.
    [StructLayout(LayoutKind.Explicit, Size = 160)]
    struct Usage
    {
        [FieldOffset(144)] public long Read;
        [FieldOffset(152)] public long Written;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Counters
    {
        public long Reads, Writes, Other, ReadBytes, WriteBytes, OtherBytes;
    }

    [DllImport("/usr/lib/libproc.dylib", EntryPoint = "proc_pid_rusage")]
    static extern int ReadUsage(int pid, int flavor, out Usage result);

    [DllImport("kernel32.dll")]
    static extern bool GetProcessIoCounters(IntPtr process, out Counters result);

    public static (long? Read, long? Written) Read(Process process)
    {
        try
        {
            if (OperatingSystem.IsMacOS() && ReadUsage(process.Id, 2, out var usage) == 0)
                return (usage.Read, usage.Written);
            if (OperatingSystem.IsWindows() && GetProcessIoCounters(process.Handle, out var counters))
                return (counters.ReadBytes, counters.WriteBytes);
            if (OperatingSystem.IsLinux())
            {
                var values = File.ReadLines("/proc/self/io").Select(line => line.Split(':'))
                    .ToDictionary(parts => parts[0], parts => long.Parse(parts[1]));
                return (values["read_bytes"], values["write_bytes"]);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DllNotFoundException
            or EntryPointNotFoundException or FormatException or KeyNotFoundException or OverflowException) { }
        return (null, null);
    }
}
