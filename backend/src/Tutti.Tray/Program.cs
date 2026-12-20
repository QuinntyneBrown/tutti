namespace Tutti.Tray;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        // One tray per user session: the logon task, or a second start by hand, finds the first one running.
        using var single = new Mutex(true, @"Local\Tutti.Tray", out var first);
        if (!first) return 0;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.Run(new TrayContext());
        return 0;
    }
}
