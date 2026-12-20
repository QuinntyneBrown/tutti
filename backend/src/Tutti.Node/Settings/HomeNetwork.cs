using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Node.Settings;

/// <summary>
/// How devices on the home network reach this computer (L2-075, L2-076): its Bonjour local host name, such as
/// <c>quinns-mac</c> (reached as <c>quinns-mac.local</c>); its home network address; the interface that holds it;
/// and the name of the Wi-Fi it is on. Each is null when it is not known.
/// </summary>
public sealed record HostNetworkInfo(string? Name, IPAddress? Address, string? InterfaceName, string? WifiName);

/// <summary>
/// Reads <see cref="HostNetworkInfo"/> as the gateway does (<c>scripts/lib/network-cert.mjs</c>): the name from
/// <c>scutil --get LocalHostName</c> in lower case, and the address from the first interface, Wi-Fi or Ethernet
/// (<c>en*</c>) first, with a private IPv4 address (RFC 1918), so the address shown is the one in the certificate.
/// The Wi-Fi's name comes from <c>ipconfig getsummary</c>; macOS hides it from apps without Location access, and
/// then it is null.
/// </summary>
public sealed partial class HostNetwork(IProcessRunner processes, INetworkInterfaces interfaces)
{
    /// <summary>The gateway's network listener (L2-075).</summary>
    public const int Port = 7443;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$")]
    private static partial Regex HostLabel();

    [GeneratedRegex(@"^\s*SSID\s*:\s*(?<name>.+?)\s*$")]
    private static partial Regex SsidLine();

    public async Task<HostNetworkInfo> ReadAsync(CancellationToken cancellationToken)
    {
        var name = (await RunAsync("/usr/sbin/scutil", ["--get", "LocalHostName"], cancellationToken)).FirstOrDefault()?.Trim().ToLowerInvariant();
        var nic = PickInterface(interfaces.List());
        string? wifi = null;
        if (nic is not null)
        {
            var summary = await RunAsync("/usr/sbin/ipconfig", ["getsummary", nic.Name], cancellationToken);
            wifi = summary.Select(line => SsidLine().Match(line)).FirstOrDefault(m => m.Success)?.Groups["name"].Value;
            if (wifi is "<redacted>" or "") wifi = null;
        }
        return new HostNetworkInfo(name is not null && HostLabel().IsMatch(name) ? name : null, nic?.IPv4, nic?.Name, wifi);
    }

    /// <summary>True for 10/8, 172.16/12 and 192.168/16.</summary>
    public static bool IsPrivate(IPAddress address)
    {
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        var b = address.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168);
    }

    private static NetworkInterfaceInfo? PickInterface(IReadOnlyList<NetworkInterfaceInfo> list) =>
        list.Where(n => n.IsUp && !n.IsLoopback && n.IPv4 is not null && IsPrivate(n.IPv4))
            .OrderBy(n => IsWiFiOrEthernet(n.Name) ? 0 : 1)
            .ThenBy(n => n.Name, StringComparer.Ordinal)
            .FirstOrDefault();

    private static bool IsWiFiOrEthernet(string name) => name.Length > 2 && name.StartsWith("en", StringComparison.Ordinal) && char.IsDigit(name[2]);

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
/// The owner's switch for home network access (L2-076), off until they turn it on. It is kept as
/// <c>home-network.json</c> in the data folder, where the gateway reads it for every connection to port 7443.
/// </summary>
public sealed class HomeNetworkStore(IAppDataPaths paths, ILogger<HomeNetworkStore> logger)
{
    public const string FileName = "home-network.json";

    private readonly Lock _lock = new();

    public string FilePath => Path.Combine(paths.DataDirectory, FileName);

    public bool On
    {
        get
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(FilePath));
                return document.RootElement.TryGetProperty("homeNetwork", out var on) && on.ValueKind == JsonValueKind.True;
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    /// <summary>Writes the switch whole, so the gateway never reads half a file.</summary>
    public void Set(bool on)
    {
        lock (_lock)
        {
            Directory.CreateDirectory(paths.DataDirectory);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new { homeNetwork = on }));
            File.Move(temp, FilePath, overwrite: true);
        }
        logger.LogInformation("Home network access turned {State}", on ? "on" : "off");
    }
}
