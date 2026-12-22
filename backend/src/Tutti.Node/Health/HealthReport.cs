using System.Reflection;
using Tutti.Node.Agents;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;

namespace Tutti.Node.Health;

/// <summary>
/// <c>GET /api/health</c> (L2-054): <c>storage</c>, <c>mesh</c> and <c>agents</c>, each healthy, degraded or unhealthy,
/// and an overall status. Only storage can make the node unhealthy (503); the mesh and the agents can at worst make it
/// degraded, because the node still serves its UI and its own jobs without them (L2-054 AC1).
/// </summary>
public sealed class HealthReport(NodeHealth health, MeshNetworkStatus network, Factory.CurrentFactory factory, PeerTable peers, AgentRegistry agents, MeshOptions options, Settings.WifiStatus? wifi = null)
{
    public (HealthState Overall, object Body) Build()
    {
        var mesh = Mesh();
        var agentsHealth = Agents();
        var overall = health.Storage.Status == HealthState.Unhealthy
            ? HealthState.Unhealthy
            : (HealthState)Math.Max((int)health.Storage.Status, Math.Min((int)HealthState.Degraded, Math.Max((int)mesh.Status, (int)agentsHealth.Status)));
        return (overall, new { status = overall, version = Version, storage = health.Storage, mesh, agents = agentsHealth });
    }

    /// <summary>The node's version, from the repository's <c>VERSION</c> file at build time (L2-054 AC3).</summary>
    public static readonly string Version =
        typeof(HealthReport).Assembly.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    /// <summary>Joined interfaces and online peers: degraded when isolated, interface missing, or alone in a factory.</summary>
    private MeshHealth Mesh()
    {
        var current = network.Current;
        var online = peers.Snapshot().Count(p => p.Status == PeerStatus.Online);
        var status = current.Mode switch
        {
            MeshModes.Isolated or MeshModes.InterfaceNotFound => HealthState.Degraded,
            _ when factory.Membership is not null && online == 0 => HealthState.Degraded,
            _ => HealthState.Healthy,
        };
        return new MeshHealth(status, current.Mode, current.Interfaces.Select(i => new MeshInterface(i.Name, i.Address.ToString())).ToList(), online, current.Error, $"{options.Group}:{options.MulticastPort}", wifi?.Current);
    }

    /// <summary>Missing optional CLIs do not degrade a node with a working agent (L2-054 AC4).</summary>
    private AgentsHealth Agents()
    {
        var statuses = agents.Statuses;
        var status = !statuses.Any(s => s.Installed) ? HealthState.Unhealthy
            : statuses.Any(s => !s.Installed && (s.Reason != "not-found" || agents.IsConfigured(s.Name)))
                ? HealthState.Degraded : HealthState.Healthy;
        return new AgentsHealth(status, statuses.Select(s => new AgentHealth(s.Name, s.Installed, s.Version, s.Reason)).ToList());
    }

    public sealed record MeshInterface(string Name, string Address);

    /// <summary><see cref="Group"/> is the multicast group and port, as "239.255.77.77:47700", for the header's sync pill (L2-036); <see cref="Wifi"/> is the OS Wi-Fi SSID (L2-054 AC5).</summary>
    public sealed record MeshHealth(HealthState Status, string Mode, IReadOnlyList<MeshInterface> Interfaces, int OnlinePeers, string? Error, string Group, string? Wifi = null);

    public sealed record AgentHealth(string Name, bool Installed, string? Version, string? Reason);

    public sealed record AgentsHealth(HealthState Status, IReadOnlyList<AgentHealth> Profiles);
}
