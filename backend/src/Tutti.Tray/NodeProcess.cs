using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Tutti.Service;

namespace Tutti.Tray;

/// <summary>
/// Tutti.Node started without a window, inside a job object that ends it if the tray itself ends, so a node is never left
/// running without its tray. A stop request sets the named event the node listens on (<c>Tutti:Service:StopEvent</c>).
/// </summary>
internal sealed class NodeProcess : INodeProcess
{
    private readonly Process _process;
    private readonly EventWaitHandle _stop;

    private NodeProcess(Process process, EventWaitHandle stop)
    {
        _process = process;
        _stop = stop;
        Exited = WaitAsync();
    }

    public static INodeProcess Start(string executable, string stopEvent, WindowsJob job)
    {
        var stop = new EventWaitHandle(false, EventResetMode.ManualReset, stopEvent);
        stop.Reset();
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
        };
        info.ArgumentList.Add($"--Tutti:Service:StopEvent={stopEvent}");
        var process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {executable}");
        job.Add(process);
        return new NodeProcess(process, stop);
    }

    public Task<int> Exited { get; }

    private async Task<int> WaitAsync()
    {
        await _process.WaitForExitAsync();
        return _process.ExitCode;
    }

    public void RequestStop() => _stop.Set();

    public void Kill()
    {
        try { _process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { } // already ended
    }

    public void Dispose()
    {
        _process.Dispose();
        _stop.Dispose();
    }
}

/// <summary>Keep the node and its descendants unattended and end the tree when the tray closes.</summary>
internal sealed class WindowsJob : IDisposable
{
    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;
    private const uint JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION = 0x0400;
    private readonly SafeFileHandle _handle;
    private readonly Action<string> _log;

    public WindowsJob(Action<string> log)
    {
        _log = log;
        _handle = CreateJobObject(IntPtr.Zero, null);
        if (_handle.IsInvalid)
        {
            log($"Could not create the Windows job (error {Marshal.GetLastWin32Error()})");
            return;
        }
        // CreateNoWindow hides consoles, but a fault in an agent's tool can still prompt the owner to debug it.
        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            BasicLimitInformation = { LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE | JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION }
        };
        if (!SetInformationJobObject(_handle, 9 /* JobObjectExtendedLimitInformation */, in info, (uint)Marshal.SizeOf(info)))
            log($"Could not apply the Windows job crash and shutdown policies (error {Marshal.GetLastWin32Error()})");
    }

    public void Add(Process process)
    {
        if (!_handle.IsInvalid && !AssignProcessToJobObject(_handle, process.SafeHandle))
            _log($"Could not add Tutti.Node to the Windows job (error {Marshal.GetLastWin32Error()})");
    }

    public void Dispose() => _handle.Dispose();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateJobObject(IntPtr attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(SafeFileHandle job, int infoClass, in JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, uint length);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }
}
