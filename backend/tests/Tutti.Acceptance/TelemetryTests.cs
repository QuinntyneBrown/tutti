// Traces to: L2-237, L2-250
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Tutti.Node.Identity;
using Tutti.Node.Storage;
using Tutti.Node.Telemetry;

public class TelemetryTests : ICommandReceiver
{
    // L2-250: The running node must depend on the shared codec.
    [Fact]
    public void NodeUsesStationPackage() => Assert.Contains(typeof(TelemetryLink).Assembly.GetReferencedAssemblies(),
        assembly => assembly.Name == "Tutti.Station.Messages");

    readonly TaskCompletionSource<SpacePacket> received = new();
    void ICommandReceiver.Receive(SpacePacket packet, IPEndPoint sender, TelemetryLink link, CancellationToken stopping) => received.TrySetResult(packet);

    [Fact]
    public async Task OnlyValidPacketsCrossTheLink()
    {
        using var station = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var id = Guid.NewGuid();
        var node = new CurrentNode { Identity = new NodeIdentity(id, "test") };
        using var link = new TelemetryLink(new() { Listen = "127.0.0.1:0",
            Destination = station.Client.LocalEndPoint!.ToString(), PathMtu = 1280 }, node, [this]);
        await link.StartAsync(default);
        try
        {
            var body = JsonSerializer.SerializeToElement(new { action = "StartNode" });
            var packet = new SpacePacket(100, 16383, 1234, id, body);
            var bytes = packet.Encode();
            Assert.Equal("1864FFFF", Convert.ToHexString(bytes[..4]));
            Assert.Equal(bytes.Length - 7, bytes[5]);
            Assert.Null(SpacePacket.Decode(bytes, 32));
            foreach (int i in new[] { 0, 1, 2, 5, 6, 31 })
            {
                var corrupt = bytes.ToArray();
                corrupt[i] ^= 128;
                Assert.Null(SpacePacket.Decode(corrupt, 1232));
            }
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var target = await link.Bound.WaitAsync(timeout.Token);
            await station.SendAsync(bytes[..^1], target);
            await station.SendAsync((packet with { Node = Guid.NewGuid() }).Encode(), target);
            await station.SendAsync(bytes, target);
            var actual = await received.Task.WaitAsync(timeout.Token);
            Assert.Equal(bytes, actual.Encode());
            Assert.True(link.Send(1, 1234, body));
            var reply = SpacePacket.Decode((await station.ReceiveAsync(timeout.Token)).Buffer, 1232)!;
            Assert.Equal(id, reply.Node);
            Assert.Equal(1, reply.Apid);
            Assert.Equal(1234, reply.UtcMs);
            Assert.False(link.Send(1, 1234, new { data = new string('a', 1300) }));
        }
        finally { await link.StopAsync(default); }
    }
}
