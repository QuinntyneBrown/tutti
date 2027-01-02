using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Tutti.Node.Adapters;

/// <summary>
/// Everything that one run of a job's process starts, even what outlives its parent (L2-353). On Windows it is a job
/// object, which the system also ends when the node crashes. Elsewhere each process inherits a variable named after the job.
/// </summary>
public sealed partial class ProcessScope : IDisposable
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);
    private readonly Guid _scope;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly SafeFileHandle? _job;

    public ProcessScope(Guid scope, TimeProvider time, ILogger logger)
    {
        (_scope, _time, _logger) = (scope, time, logger);
        if (!OperatingSystem.IsWindows()) return;
        _job = CreateJobObjectW(IntPtr.Zero, null);
        var limits = new ExtendedLimits { Flags = KillOnJobClose };
        if (_job.IsInvalid || !SetInformationJobObject(_job, 9, in limits, (uint)Marshal.SizeOf<ExtendedLimits>()))
            logger.LogWarning("Could not prepare a Windows job for a run (error {Error})", Marshal.GetLastPInvokeError());
    }

    public static string VariableFor(Guid scope) => $"TUTTI_RUN_{scope:N}";

    /// <summary>Marks a process before it starts.</summary>
    public void Mark(ProcessStartInfo info) => info.Environment[VariableFor(_scope)] = "1";

    /// <summary>Takes in a process that has just started; its children follow it.</summary>
    public void Add(Process process)
    {
        if (_job is not { IsInvalid: false }) return;
        try
        {
            if (!AssignProcessToJobObject(_job, process.SafeHandle) && !process.HasExited)
                _logger.LogWarning("Could not add a process to its Windows job (error {Error})", Marshal.GetLastPInvokeError());
        }
        catch (InvalidOperationException) { } // it has already ended
    }

    /// <summary>Stops what still runs.</summary>
    public async Task StopAsync()
    {
        if (!OperatingSystem.IsWindows()) { await StopMarkedAsync(_scope, _time, _logger); return; }
        if (_job is not { IsInvalid: false } || Active() == 0) return;
        _logger.LogInformation("Stopping {Count} process(es) that a run left behind", Active());
        TerminateJobObject(_job, 1);
        if (!await UntilAsync(() => Active() == 0, ProcessRunner.StopGrace, _time))
            _logger.LogWarning("{Count} process(es) that a run left behind are still ending", Active());
    }

    /// <summary>Linux and macOS: asks the marked processes to stop, then stops them after the grace period.</summary>
    public static async Task StopMarkedAsync(Guid scope, TimeProvider time, ILogger logger)
    {
        if (OperatingSystem.IsWindows()) return; // the system ended them with their job
        var left = Marked(scope);
        if (left.Count == 0) return;
        logger.LogInformation("Stopping {Count} process(es) that a run left behind", left.Count);
        foreach (var id in left) _ = Kill(id, 15);
        if (await UntilAsync(() => Marked(scope).Count == 0, ProcessRunner.StopGrace, time)) return;
        foreach (var id in Marked(scope)) _ = Kill(id, 9);
        if (!await UntilAsync(() => Marked(scope).Count == 0, TimeSpan.FromSeconds(2), time))
            logger.LogWarning("Could not stop every process that a run left behind");
    }

    public void Dispose() => _job?.Dispose();

    private static async Task<bool> UntilAsync(Func<bool> done, TimeSpan limit, TimeProvider time)
    {
        for (var start = time.GetTimestamp(); !done();)
        {
            if (time.GetElapsedTime(start) >= limit) return false;
            await Task.Delay(Poll, time);
        }
        return true;
    }

    private static List<int> Marked(Guid scope)
    {
        var mark = VariableFor(scope) + "=1";
        var found = OperatingSystem.IsLinux() ? MarkedInProc(mark) : MarkedInPs(mark);
        found.Remove(Environment.ProcessId);
        return found;
    }

    private static List<int> MarkedInProc(string mark)
    {
        var found = new List<int>();
        var wanted = Encoding.ASCII.GetBytes(mark);
        foreach (var folder in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(folder), NumberStyles.None, CultureInfo.InvariantCulture, out var id)) continue;
            try { if (File.ReadAllBytes(Path.Combine(folder, "environ")).AsSpan().IndexOf(wanted) >= 0) found.Add(id); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // another user's, or gone
        }
        return found;
    }

    // The output holds other processes' variables: it is only searched, never logged.
    private static List<int> MarkedInPs(string mark)
    {
        var found = new List<int>();
        try
        {
            using var ps = Process.Start(new ProcessStartInfo("/bin/ps", ["-Eww", "-ax", "-o", "pid=,command="]) { UseShellExecute = false, RedirectStandardOutput = true })!;
            while (ps.StandardOutput.ReadLine() is { } line)
                if (line.Contains(mark, StringComparison.Ordinal)
                    && int.TryParse(line.TrimStart().Split(' ', 2)[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id)) found.Add(id);
            ps.WaitForExit();
        }
        catch (System.ComponentModel.Win32Exception) { }
        return found;
    }

    private uint Active() => QueryInformationJobObject(_job!, 1, out var counts, (uint)Marshal.SizeOf<Accounting>(), IntPtr.Zero) ? counts.Active : 0;

    private const uint KillOnJobClose = 0x2000;

    /// <summary>JOBOBJECT_BASIC_ACCOUNTING_INFORMATION.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Accounting
    {
        public long UserTime, KernelTime, PeriodUserTime, PeriodKernelTime;
        public uint PageFaults, Total, Active, Terminated;
    }

    /// <summary>JOBOBJECT_EXTENDED_LIMIT_INFORMATION; only the flags are used.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimits
    {
        public long ProcessTime, JobTime;
        public uint Flags;
        public nuint MinimumWorkingSet, MaximumWorkingSet;
        public uint ActiveProcesses;
        public nuint Affinity;
        public uint Priority, Scheduling;
        public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
        public nuint ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
    }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateJobObjectW(IntPtr attributes, string? name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(SafeFileHandle job, int kind, in ExtendedLimits info, uint length);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryInformationJobObject(SafeFileHandle job, int kind, out Accounting info, uint length, IntPtr written);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateJobObject(SafeFileHandle job, uint exitCode);

    [LibraryImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static partial int Kill(int pid, int signal);
}
