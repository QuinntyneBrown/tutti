using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Tutti.Node.Seams;

namespace Tutti.Node.Adapters;

/// <summary>
/// Prevents idle sleep, never display sleep (L2-280): <c>caffeinate -i</c> on macOS, <c>systemd-inhibit --what=idle</c> on Linux and
/// <c>SetThreadExecutionState</c> on Windows. The two helpers watch this process and end with it, and Windows drops a
/// thread's request when the thread ends, so a crash leaves no hold behind.
/// </summary>
public sealed class SystemSleepBlocker(ILogger<SystemSleepBlocker> logger) : ISleepBlocker, IDisposable
{
    private readonly Lock _gate = new();
    private Process? _helper;
    private ManualResetEventSlim? _release;
    private bool _warned;

    public bool Hold()
    {
        RealWorldGuard.Check("a sleep blocker");
        lock (_gate)
        {
            if (OperatingSystem.IsWindows()) return _release is not null || HoldThread();
            if (_helper is { HasExited: false }) return true;
            _helper?.Dispose();
            _helper = null;
            var (file, arguments) = Helper(OperatingSystem.IsMacOS(), Environment.ProcessId);
            try
            {
                var start = new ProcessStartInfo(file, arguments) { RedirectStandardError = true, RedirectStandardOutput = true, RedirectStandardInput = true };
                _helper = Process.Start(start);
                // A refusal, for example a Linux without logind, ends the helper at once.
                if (_helper is not null && !_helper.WaitForExit(200)) return true;
                Warn(_helper is null ? "it did not start" : $"exit code {_helper.ExitCode}: {_helper.StandardError.ReadToEnd().Trim()}", file);
            }
            catch (Win32Exception ex) { Warn(ex.Message, file); }
            return false;
        }
    }

    public static (string File, string[] Arguments) Helper(bool mac, int process) => mac
        ? ("caffeinate", ["-i", "-w", process.ToString(CultureInfo.InvariantCulture)])
        : ("systemd-inhibit", ["--what=idle", "--mode=block", "--who=Tutti", "--why=Jobs are running", "tail", $"--pid={process}", "-f", "/dev/null"]);

    private void Warn(string why, string file)
    {
        if (_warned) return;
        _warned = true;
        logger.LogWarning("{Helper} can't hold sleep on this computer: {Why}", file, why);
    }

    /// <summary>The request belongs to the thread that makes it, so one thread stays alive while it is held.</summary>
    private bool HoldThread()
    {
        using var asked = new ManualResetEventSlim();
        var release = new ManualResetEventSlim();
        var held = false;
        new Thread(() =>
        {
            held = SetThreadExecutionState(Continuous | SystemRequired) != 0;
            asked.Set();
            if (held) release.Wait();
            SetThreadExecutionState(Continuous);
        }) { IsBackground = true, Name = "Stay awake" }.Start();
        asked.Wait();
        if (held) _release = release;
        else Warn("the request was refused", "SetThreadExecutionState");
        return held;
    }

    public void Release()
    {
        lock (_gate)
        {
            _release?.Set();
            _release = null;
            if (_helper is not { } helper) return;
            _helper = null;
            try { helper.Kill(entireProcessTree: true); }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { } // it already ended
            helper.Dispose();
        }
    }

    public void Dispose() => Release();

    private const uint Continuous = 0x80000000, SystemRequired = 0x00000001;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
}

/// <summary>Reads the battery: <c>GetSystemPowerStatus</c>, <c>/sys/class/power_supply</c> or <c>pmset -g batt</c>. Unknown reads as mains power.</summary>
public sealed partial class SystemPowerSource : IPowerSource
{
    public PowerReading Read()
    {
        RealWorldGuard.Check("the power source");
        try
        {
            if (OperatingSystem.IsWindows())
                return GetSystemPowerStatus(out var s) ? new(s.AcLine == 0, s.Percent <= 100 ? s.Percent : null) : default;
            if (OperatingSystem.IsMacOS())
            {
                using var p = Process.Start(new ProcessStartInfo("pmset", ["-g", "batt"]) { RedirectStandardOutput = true });
                if (p is null) return default;
                var text = p.StandardOutput.ReadToEnd();
                p.WaitForExit(2000);
                return ParsePmset(text);
            }
            return ReadLinux("/sys/class/power_supply");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception) { return default; }
    }

    public static PowerReading ParsePmset(string text) =>
        new(text.Contains("'Battery Power'", StringComparison.Ordinal),
            Percent().Match(text) is { Success: true } m ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : null);

    [GeneratedRegex(@"(\d{1,3})%;")]
    private static partial Regex Percent();

    public static PowerReading ReadLinux(string root)
    {
        if (!Directory.Exists(root)) return default;
        string? Text(string dir, string file) => File.Exists(Path.Combine(dir, file)) ? File.ReadAllText(Path.Combine(dir, file)).Trim() : null;
        int? charge = null;
        bool discharging = false, mains = false;
        foreach (var dir in Directory.GetDirectories(root))
        {
            if (Text(dir, "type") != "Battery") mains |= Text(dir, "online") == "1";
            else if (Text(dir, "scope") != "Device" && int.TryParse(Text(dir, "capacity"), out var c)) // not a mouse or a headset
            {
                charge = Math.Min(c, charge ?? 100);
                discharging |= Text(dir, "status") == "Discharging";
            }
        }
        return new(discharging && !mains, charge);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus { public byte AcLine, Flag, Percent, Saver; public int Life, FullLife; }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out PowerStatus status);
}
