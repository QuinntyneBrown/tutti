using System.Text.RegularExpressions;
using Tutti.Node.Seams;

namespace Tutti.Node.Settings;

/// <summary>Operating system families supported by <see cref="WifiReader"/> (L2-054 AC5).</summary>
public enum WifiPlatform { Windows, MacOS, Linux, Other }

/// <summary>
/// Reads the current Wi-Fi network SSID from the operating system on macOS (<c>ipconfig getsummary</c>),
/// Linux (<c>iwgetid -r</c>, falling back to <c>nmcli</c>) and Windows (<c>netsh wlan show interfaces</c>).
/// Returns null when no SSID is available or the OS redacts it.
/// </summary>
public sealed partial class WifiReader(IProcessRunner processes, INetworkInterfaces interfaces)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    [GeneratedRegex(@"^\s*SSID\s*:\s*(?<name>.+?)\s*$")]
    private static partial Regex SsidLine();

    public Task<string?> ReadAsync(CancellationToken cancellationToken) =>
        ReadAsync(CurrentPlatform(), cancellationToken);

    public async Task<string?> ReadAsync(WifiPlatform platform, CancellationToken cancellationToken) =>
        platform switch
        {
            WifiPlatform.Windows => await ReadWindowsAsync(cancellationToken),
            WifiPlatform.MacOS => await ReadMacOsAsync(cancellationToken),
            WifiPlatform.Linux => await ReadLinuxAsync(cancellationToken),
            _ => null,
        };

    public static WifiPlatform CurrentPlatform() =>
        OperatingSystem.IsWindows() ? WifiPlatform.Windows
        : OperatingSystem.IsMacOS() ? WifiPlatform.MacOS
        : OperatingSystem.IsLinux() ? WifiPlatform.Linux
        : WifiPlatform.Other;

    private async Task<string?> ReadWindowsAsync(CancellationToken cancellationToken)
    {
        var lines = await RunAsync("netsh", ["wlan", "show", "interfaces"], cancellationToken);
        return ExtractSsidLine(lines);
    }

    private async Task<string?> ReadMacOsAsync(CancellationToken cancellationToken)
    {
        var nic = interfaces.List()
            .Where(n => n.IsUp && !n.IsLoopback && n.IPv4 is not null && HostNetwork.IsPrivate(n.IPv4))
            .OrderBy(n => n.Kind == InterfaceKind.Wireless ? 0 : IsEn(n.Name) ? 1 : 2)
            .ThenBy(n => n.Name, StringComparer.Ordinal)
            .FirstOrDefault();
        if (nic is null) return null;
        var lines = await RunAsync("/usr/sbin/ipconfig", ["getsummary", nic.Name], cancellationToken);
        return ExtractSsidLine(lines);
    }

    private async Task<string?> ReadLinuxAsync(CancellationToken cancellationToken)
    {
        var direct = await RunAsync("iwgetid", ["-r"], cancellationToken);
        var ssid = Sanitize(direct.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)));
        if (ssid is not null) return ssid;

        var nmcli = await RunAsync("nmcli", ["-t", "-f", "active,ssid", "dev", "wifi"], cancellationToken);
        var active = nmcli.FirstOrDefault(l => l.StartsWith("yes:", StringComparison.OrdinalIgnoreCase));
        return active is null ? null : Sanitize(active[4..]);
    }

    private static string? ExtractSsidLine(IReadOnlyList<string> lines)
    {
        var raw = lines.Select(l => SsidLine().Match(l)).FirstOrDefault(m => m.Success)?.Groups["name"].Value;
        return Sanitize(raw);
    }

    private static string? Sanitize(string? value)
    {
        var trimmed = value?.Trim();
        return trimmed is null or "" or "<redacted>" or "--" ? null : trimmed;
    }

    private static bool IsEn(string name) => name.Length > 2 && name.StartsWith("en", StringComparison.Ordinal) && char.IsDigit(name[2]);

    private async Task<IReadOnlyList<string>> RunAsync(string file, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var lines = new List<string>();
        var result = await processes.RunAsync(new ProcessSpec(file, arguments, null, Timeout), line =>
        {
            lines.Add(line);
            return ValueTask.CompletedTask;
        }, cancellationToken);
        return result is { Started: true, TimedOut: false, ExitCode: 0 } ? lines : [];
    }
}

/// <summary>
/// Caches the host's current Wi-Fi SSID for <c>GET /api/health</c> (L2-054 AC5), refreshing at startup and
/// whenever a network change or wake event occurs so health checks never block on OS tools.
/// </summary>
public sealed class WifiStatus(WifiReader reader, INetworkEvents networkEvents, ILogger<WifiStatus> logger) : BackgroundService
{
    private volatile string? _current;

    public string? Current => _current;

    public async Task<string?> RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            var ssid = await reader.ReadAsync(cancellationToken);
            _current = ssid;
            return ssid;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not read Wi-Fi network name");
            return _current;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RefreshAsync(stoppingToken);
        void OnNetworkEvent(NetworkEventKind kind) => _ = RefreshAsync(stoppingToken);
        networkEvents.Occurred += OnNetworkEvent;
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) { }
        finally
        {
            networkEvents.Occurred -= OnNetworkEvent;
        }
    }
}
