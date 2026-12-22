// Traces to: L2-238, L2-250
using System.Net;
using System.Net.Sockets;
using Tutti.Node.Telemetry;
using Tutti.Station.Messages;
using Tutti.Node.Storage;
using Tutti.Node.Identity;

public class TelemetryCycleTests
{
    [Fact]
    public async Task IdleCyclesCarryAllGroupsAndSkipMissedDeadlines()
    {
        using var station = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var options = new TelemetryOptions { Destination = station.Client.LocalEndPoint!.ToString() };
        var node = new CurrentNode { Identity = new NodeIdentity(Guid.NewGuid(), "idle") };
        using var link = new TelemetryLink(options, node, []);
        using var publisher = new CyclicPublisher(options, link, TimeProvider.System, []);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await link.StartAsync(default);
        await publisher.StartAsync(default);
        try
        {
            for (int cycle = 1; cycle <= 2; cycle++)
            {
                long? captured = null;
                for (int i = 1; i <= 20; i++)
                {
                    var packet = CcsdsCodec.DeserializeEnvelope((await station.ReceiveAsync(timeout.Token)).Buffer);
                    Assert.Equal(i, packet.Apid);
                    Assert.Equal(cycle, packet.Body.GetProperty("cycle").GetInt64());
                    captured ??= packet.UtcMs;
                    Assert.Equal(captured, packet.UtcMs);
                    Assert.Equal(i != 12, packet.Body.GetProperty("stale").GetBoolean());
                }
            }
            Assert.Equal((200L, 2L), CyclicPublisher.Advance(50, 178));
            Assert.False(link.Send(1, 1, new { text = new string('x', 2000) }));
            Assert.Equal(1, link.Dropped);
            Assert.Equal(0, link.Errors);
        }
        finally
        {
            await publisher.StopAsync(default);
            await link.StopAsync(default);
        }
    }
}
