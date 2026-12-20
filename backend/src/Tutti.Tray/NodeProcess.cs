using System.Diagnostics;
using System.Runtime.InteropServices;
using Tutti.Service;

namespace Tutti.Tray;

/// <summary>
/// Tutti.Node started without a window, inside a job object that ends it if the tray itself ends, so a node is never left
/// running without its tray. A stop request sets the named event the node listens on (<c>Tutti:Service:StopEvent</c>).
/// </summary>
internal sealed class NodeProcess : INodeProcess
{
    private static readonly WindowsJob Job = new();
    private readonly Process _process;
    private readonly EventWaitHandle _stop;

    private NodeProcess(Process process, EventWaitHandle stop)
    {
        _process = process;
        _stop = stop;
        Exited = WaitAsync();
    }

    public static INodeProcess Start(string executable, string stopEvent)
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
        Job.Add(process);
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

/// <summary>A job object with <c>JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE</c>: its processes end when the tray's handle closes.</summary>
internal sealed partial class WindowsJob
{
    private readonly IntPtr _handle;

    public WindowsJob()
    {
        _handle = CreateJobObject(IntPtr.Zero, null);
        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION { BasicLimitInformation = { LimitFlags = 0x2000 } };
        var size = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
        var pointer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(info, pointer, false);
            SetInformationJobObject(_handle, 9 /* JobObjectExtendedLimitInformation */, pointer, (uint)size);
        }
        finally { Marshal.FreeHGlobal(pointer); }
    }

    public void Add(Process process) => AssignProcessToJobObject(_handle, process.Handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

    [DllImport("kernel32.dll")]
    private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length);

    [DllImport("kernel32.dll")]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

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
