using System.Net;
using Tutti.Node.Seams;

namespace Tutti.Node.Mesh;

/// <summary>Tutti:Mesh settings (L2-010).</summary>
public sealed class MeshOptions
{
    public const string Section = "Tutti:Mesh";

    /// <summary>The one interface to use, by name or ID. Empty: choose automatically.</summary>
    public string? Interface { get; set; }

    public string Group { get; set; } = "239.255.77.77";
    public int MulticastPort { get; set; } = 47700;
    public int UnicastPort { get; set; } = 47701;
    public int MaxDatagram { get; set; } = EnvelopeLayout.DefaultMaxDatagram;
}

public static class MeshModes
{
    public const string Starting = "starting";
    public const string Connected = "connected";
    public const string Isolated = "isolated";
    public const string InterfaceNotFound = "interface-not-found";
}

public sealed record ChosenInterface(string Name, IPAddress Address, int Index);

/// <summary>The outcome of interface selection.</summary>
public sealed record InterfaceSelection(string Mode, IReadOnlyList<ChosenInterface> Interfaces, string? Error = null)
{
    public static InterfaceSelection Starting { get; } = new(MeshModes.Starting, []);
}

/// <summary>Chooses the interfaces to join the group on (L2-010).</summary>
public static class InterfaceSelector
{
    public const string NotFoundError = "Network interface not found";

    // A word of the name or description that starts with one of these marks a virtual interface.
    private static readonly string[] VirtualPrefixes =
    [
        "docker", "vethernet", "hyper-v", "wsl", "virtualbox", "vboxnet", "vmware", "vmnet", "virbr", "veth",
        "tailscale", "zerotier", "wireguard", "wg", "openvpn", "vpn", "tun", "tap", "utun", "anyconnect",
    ];

    public static InterfaceSelection Select(IReadOnlyList<NetworkInterfaceInfo> interfaces, string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var named = interfaces.FirstOrDefault(n =>
                string.Equals(n.Name, configured.Trim(), StringComparison.OrdinalIgnoreCase)
                || string.Equals(n.Id, configured.Trim(), StringComparison.OrdinalIgnoreCase));
            if (named is null || !named.IsUp || named.IPv4 is null)
                return new InterfaceSelection(MeshModes.InterfaceNotFound, [], NotFoundError);
            return new InterfaceSelection(MeshModes.Connected, [new ChosenInterface(named.Name, named.IPv4, named.Index)]);
        }

        var chosen = interfaces
            .Where(n => n.IsUp && !n.IsLoopback && n.SupportsMulticast && n.IPv4 is not null && !IsVirtual(n))
            .Select(n => new ChosenInterface(n.Name, n.IPv4!, n.Index))
            .ToList();
        return chosen.Count == 0 ? new InterfaceSelection(MeshModes.Isolated, []) : new InterfaceSelection(MeshModes.Connected, chosen);
    }

    public static bool IsVirtual(NetworkInterfaceInfo nic) =>
        nic.Kind == InterfaceKind.Tunnel
        || nic.Name.StartsWith("br-", StringComparison.OrdinalIgnoreCase)
        || Words(nic.Name).Concat(Words(nic.Description)).Any(w => VirtualPrefixes.Any(w.StartsWith));

    // Words of a name: "vEthernet (WSL (Hyper-V firewall))" gives vethernet, wsl, hyper-v, firewall.
    private static IEnumerable<string> Words(string text) =>
        text.ToLowerInvariant().Split([' ', '(', ')', '_', '.', ',', '/'], StringSplitOptions.RemoveEmptyEntries);
}

/// <summary>The current interface selection, for the transport and /api/health.</summary>
public sealed class MeshNetworkStatus
{
    private volatile InterfaceSelection _current = InterfaceSelection.Starting;

    public InterfaceSelection Current => _current;

    public event Action<InterfaceSelection>? Changed;

    public void Set(InterfaceSelection selection)
    {
        _current = selection;
        Changed?.Invoke(selection);
    }
}

/// <summary>Selects interfaces once at start and logs the choice (L2-010 AC1, AC2).</summary>
public sealed class MeshNetworkStartup(INetworkInterfaces interfaces, MeshNetworkStatus status, MeshOptions options, ILogger<MeshNetworkStartup> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<NetworkInterfaceInfo> list;
        try
        {
            list = interfaces.List();
        }
        catch (Exception ex) when (ex is System.Net.NetworkInformation.NetworkInformationException or PlatformNotSupportedException)
        {
            logger.LogWarning(ex, "Could not list network interfaces; the node runs in isolated mode");
            status.Set(new InterfaceSelection(MeshModes.Isolated, [], ex.Message));
            return Task.CompletedTask;
        }

        var selection = InterfaceSelector.Select(list, options.Interface);
        status.Set(selection);
        switch (selection.Mode)
        {
            case MeshModes.InterfaceNotFound:
                logger.LogError(
                    "Network interface not found: Tutti:Mesh:Interface is {Configured}, but the interfaces are {Available}. The local API and UI keep running without the mesh",
                    options.Interface, string.Join(", ", list.Select(n => n.Name)));
                break;
            case MeshModes.Isolated:
                logger.LogWarning("No usable network interface; the node runs in isolated mode and runs only its own jobs");
                break;
            default:
                logger.LogInformation("Mesh joins {Group}:{Port} on {Interfaces}", options.Group, options.MulticastPort,
                    string.Join(", ", selection.Interfaces.Select(i => $"{i.Name} ({i.Address})")));
                break;
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
