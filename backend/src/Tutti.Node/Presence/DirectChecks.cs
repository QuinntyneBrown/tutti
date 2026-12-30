using System.Net;
using System.Net.Sockets;
using Tutti.Node.Factory;
using Tutti.Node.Mesh;

namespace Tutti.Node.Presence;

// A path check is independent of job leases and of ReliableMessenger's unreachable cache.
// A matching reply confirms the round trip. Only an ordinary Announce refreshes readiness.
public sealed class DirectChecks(MeshSession session, CurrentFactory factory, PeerTable peers,
    LocalAnnouncement local, TimeProvider time, ILogger<DirectChecks> logger)
{
    private readonly Lock gate = new();
    private readonly Dictionary<Guid, DateTimeOffset> replies = [];
    private readonly Dictionary<Guid, Guid> pending = [];
    private readonly HashSet<Guid> confirmed = [];
    private DateTimeOffset nextCheck;
    private ActiveMesh? checking;

    public async Task<IResult> Check(CancellationToken token)
    {
        var mesh = session.Current;
        if (mesh == null || factory.Membership?.FactoryId != mesh.FactoryId)
            return Results.Problem(statusCode: 409, title: "No active factory connection");
        var targets = peers.CheckTargets();
        lock (gate)
        {
            if (checking != null || time.GetUtcNow() < nextCheck) return Results.StatusCode(429);
            checking = mesh;
            nextCheck = time.GetUtcNow().AddSeconds(10);
            foreach (var peer in targets) pending[peer.NodeId] = Guid.NewGuid();
        }
        try
        {
            foreach (var delay in new[] { 400, 800, 1600 })
            {
                if (session.Current != mesh) return Results.Conflict();
                foreach (var peer in targets)
                {
                    Guid id;
                    lock (gate)
                    {
                        if (confirmed.Contains(peer.NodeId)) continue;
                        id = pending[peer.NodeId];
                    }
                    if (!IPAddress.TryParse(peer.Address, out var address) || peer.Port is < 1 or > 65535) continue;
                    await Send(mesh, new(address, peer.Port), new(id, false), token);
                }
                lock (gate) if (confirmed.Count == targets.Length) break;
                await Task.Delay(TimeSpan.FromMilliseconds(delay), time, token);
            }
            if (session.Current != mesh) return Results.Conflict();
            lock (gate)
                return Results.Ok(new
                {
                    at = time.GetUtcNow(),
                    peers = targets.Select(p => new { id = p.NodeId, confirmed = confirmed.Contains(p.NodeId) }).ToArray()
                });
        }
        finally { lock (gate) { pending.Clear(); confirmed.Clear(); checking = null; } }
    }

    internal async ValueTask Receive(ReceivedMessage received, PathCheck check, CancellationToken token)
    {
        var mesh = session.Current;
        if (received.ViaGroup || mesh == null || received.Header.FactoryId != mesh.FactoryId) return;
        var peer = received.Header.Sender;
        lock (gate)
        {
            if (check.Reply)
            {
                if (checking == mesh && pending.TryGetValue(peer, out var id) && id == check.Id) confirmed.Add(peer);
                return;
            }
            var now = time.GetUtcNow();
            if (now - replies.GetValueOrDefault(peer) < TimeSpan.FromMilliseconds(300)) return;
            if (replies.Count >= 128) replies.Clear();
            replies[peer] = now;
        }
        await Send(mesh, received.From, check with { Reply = true }, token);
    }

    private async ValueTask Send(ActiveMesh mesh, IPEndPoint address, PathCheck check, CancellationToken token)
    {
        if (session.Current != mesh || factory.Membership?.FactoryId != mesh.FactoryId) return;
        try
        {
            await mesh.Transport.SendUnicastAsync(address, mesh.Sender.Seal(local.Build(mesh.Transport.LocalEndpoint)), token);
            await mesh.Transport.SendUnicastAsync(address, mesh.Sender.Seal(check), token);
        }
        catch (Exception ex) when (ex is SocketException or IOException or MessageTooLargeException or ObjectDisposedException)
        {
            logger.LogDebug(ex, "Direct check could not be delivered");
        }
    }
}
