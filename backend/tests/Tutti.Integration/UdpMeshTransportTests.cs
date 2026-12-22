using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Tutti.Node.Adapters;
using Tutti.Node.Mesh;

namespace Tutti.Integration;

/// <summary>The real UDP sockets on the loopback interface (L2-010, L1-004). Runs with TUTTI_INTEGRATION=1.</summary>
public class UdpMeshTransportTests
{
    private static MeshOptions Options(int offset) => new()
    {
        Group = "239.255.77.78",
        MulticastPort = 48700 + offset,
        UnicastPort = 48710 + offset,
    };

    private static readonly InterfaceSelection Loopback =
        new(MeshModes.Connected, [new ChosenInterface("loopback", IPAddress.Loopback, 1)]);

    [IntegrationFact]
    public async Task Two_transports_exchange_multicast_and_unicast_datagrams()
    {
        var shared = Options(Random.Shared.Next(0, 9));
        using var a = UdpMeshTransport.Open(shared, Loopback, NullLogger.Instance);
        using var b = UdpMeshTransport.Open(new MeshOptions { Group = shared.Group, MulticastPort = shared.MulticastPort, UnicastPort = shared.UnicastPort + 50 }, Loopback, NullLogger.Instance);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var receivedByB = ReadUntil(b, "hello group"u8.ToArray(), stop.Token);
        await a.SendMulticastAsync("hello group"u8.ToArray(), stop.Token);
        var group = await receivedByB;
        Assert.Equal(a.LocalEndpoint.Port, group.From.Port);

        var receivedByA = ReadUntil(a, "directed"u8.ToArray(), stop.Token);
        await b.SendUnicastAsync(a.LocalEndpoint, "directed"u8.ToArray(), stop.Token);
        var directed = await receivedByA;
        Assert.Equal(b.LocalEndpoint.Port, directed.From.Port);
    }

    // L2-044: after a rebind the transport rejoins the group and keeps receiving through the same stream.
    [IntegrationFact]
    public async Task A_rebound_transport_rejoins_the_group_and_keeps_receiving()
    {
        var shared = Options(Random.Shared.Next(10, 19));
        using var a = UdpMeshTransport.Open(shared, new InterfaceSelection(MeshModes.Isolated, []), NullLogger.Instance);
        using var b = UdpMeshTransport.Open(new MeshOptions { Group = shared.Group, MulticastPort = shared.MulticastPort, UnicastPort = shared.UnicastPort + 50 }, Loopback, NullLogger.Instance);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        a.Rebind(Loopback.Interfaces); // isolated, then an interface appears
        // L2-103. Rapid address changes can arrive before the old sockets finish closing.
        for (var i = 0; i < 30; i++)
            b.Rebind(Loopback.Interfaces);

        var receivedByB = ReadUntil(b, "after rebind"u8.ToArray(), stop.Token);
        await a.SendMulticastAsync("after rebind"u8.ToArray(), stop.Token);
        Assert.Equal(a.LocalEndpoint.Port, (await receivedByB).From.Port);

        var receivedByA = ReadUntil(a, "directed again"u8.ToArray(), stop.Token);
        await b.SendUnicastAsync(a.LocalEndpoint, "directed again"u8.ToArray(), stop.Token);
        Assert.Equal(b.LocalEndpoint.Port, (await receivedByA).From.Port);
    }

    [IntegrationFact]
    public async Task Isolated_mode_opens_no_socket_and_drops_sends()
    {
        using var t = UdpMeshTransport.Open(Options(9), new InterfaceSelection(MeshModes.Isolated, []), NullLogger.Instance);
        await t.SendMulticastAsync(new byte[] { 1 });
        Assert.Equal(IPAddress.Loopback, t.LocalEndpoint.Address);
    }

    private static async Task<Tutti.Node.Seams.ReceivedDatagram> ReadUntil(UdpMeshTransport t, byte[] payload, CancellationToken ct)
    {
        await foreach (var d in t.ReceiveAllAsync(ct))
            if (d.Payload.Span.SequenceEqual(payload)) return d;
        throw new TimeoutException();
    }
}
