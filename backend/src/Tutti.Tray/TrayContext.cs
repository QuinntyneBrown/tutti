using System.Diagnostics;
using Tutti.Service;

namespace Tutti.Tray;

/// <summary>
/// The tray icon (L2-042: it shows the node's URL) and the supervisor that keeps Tutti.Node running (L2-041 AC1).
/// Quit, or the uninstaller setting <c>Local\Tutti.Tray.Quit</c>, runs the node's graceful stop before the tray exits.
/// </summary>
internal sealed class TrayContext : ApplicationContext
{
    public const string QuitEventName = @"Local\Tutti.Tray.Quit";

    private readonly GatewayConfig? _gateway = GatewayConfig.TryLoad(Path.Combine(AppContext.BaseDirectory, "gateway", GatewayConfig.FileName));
    private readonly string _address;
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _status = new() { Enabled = false };
    private readonly CancellationTokenSource _stop = new();
    private readonly EventWaitHandle _quit = new(false, EventResetMode.ManualReset, QuitEventName);
    private readonly RegisteredWaitHandle _quitWait;
    private readonly Control _ui = new();
    private readonly StreamWriter? _log = TrayLog.Open();
    private readonly WindowsJob _job;
    private readonly Task _run;
    private readonly Task _gatewayRun;

    public TrayContext()
    {
        _address = NodeAddress.DisplayAddress(Environment.GetEnvironmentVariable, _gateway);
        _ui.CreateControl();
        var open = new ToolStripMenuItem("Open Tutti", null, (_, _) => Open()) { Font = new Font(SystemFonts.MenuFont!, FontStyle.Bold) };
        var copy = new ToolStripMenuItem("Copy address", null, (_, _) => Clipboard.SetText(_address));
        var quit = new ToolStripMenuItem("Quit Tutti", null, (_, _) => Quit());
        _icon = new NotifyIcon
        {
            Icon = new Icon(typeof(TrayContext).Assembly.GetManifestResourceStream("Tutti.Tray.icon.ico")!, SystemInformation.SmallIconSize),
            ContextMenuStrip = new ContextMenuStrip { Items = { _status, new ToolStripSeparator(), open, copy, new ToolStripSeparator(), quit } },
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => Open();
        Show("Tutti is starting…");

        _quitWait = ThreadPool.RegisterWaitForSingleObject(_quit, (_, _) => _ui.BeginInvoke(Quit), null, Timeout.Infinite, true);
        var stopEvent = $@"Local\Tutti.Node.Stop.{Environment.ProcessId}";
        var node = Path.Combine(AppContext.BaseDirectory, "Tutti.Node.exe");
        _job = new WindowsJob(Log);
        var supervisor = new NodeSupervisor(() => NodeProcess.Start(node, stopEvent, _job), TimeProvider.System, Log);
        supervisor.StateChanged += state => _ui.BeginInvoke(() => Show(state switch
        {
            NodeState.Running => $"Tutti is running at {_address}",
            NodeState.Restarting => "Tutti stopped unexpectedly and is restarting…",
            _ => "Tutti has stopped",
        }));
        _run = Task.Run(() => supervisor.RunAsync(_stop.Token));
        if (_gateway is not null)
        {
            var gatewaySupervisor = new NodeSupervisor(() => GatewayProcess.Start(_gateway, _job, Log), TimeProvider.System, Log, "Tutti gateway");
            _gatewayRun = Task.Run(() => gatewaySupervisor.RunAsync(_stop.Token));
            Log($"Tray started; supervising {node} and gateway {_gateway.PublicUrl}");
        }
        else
        {
            _gatewayRun = Task.CompletedTask;
            Log($"Tray started; supervising {node}");
        }
    }

    private void Show(string text)
    {
        _status.Text = text;
        _icon.Text = text.Length > 127 ? text[..127] : text;
    }

    private void Open() => Process.Start(new ProcessStartInfo(_address) { UseShellExecute = true });

    private async void Quit()
    {
        if (_stop.IsCancellationRequested) return;
        Show("Tutti is stopping…");
        _icon.ContextMenuStrip!.Enabled = false;
        _stop.Cancel();
        await Task.WhenAll(_run, _gatewayRun);
        Log("Tray stopped");
        _icon.Visible = false;
        ExitThread();
    }

    private void Log(string message)
    {
        lock (_ui) _log?.WriteLine($"{DateTimeOffset.Now:O} {message}");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _quitWait.Unregister(null);
            _quit.Dispose();
            _icon.Dispose();
            _ui.Dispose();
            _job.Dispose();
            _log?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>The tray's own log, next to the node's data: <c>%LOCALAPPDATA%\Tutti\tray.log</c>.</summary>
internal static class TrayLog
{
    public static StreamWriter? Open()
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tutti");
            Directory.CreateDirectory(folder);
            return new StreamWriter(new FileStream(Path.Combine(folder, "tray.log"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }
}
