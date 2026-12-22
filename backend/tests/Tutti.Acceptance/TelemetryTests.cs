// Traces to: L2-237, L2-250
using Microsoft.Extensions.DependencyInjection;
using Tutti.Node.Hosting;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Tutti.Node.Identity;
using Tutti.Node.Storage;
using Tutti.Node.Telemetry;

public class TelemetryTests : ICommandReceiver
{
    // L2-237 AC3–4. Resolve the production host settings without reserving the installed node's ports.
    [Theory]
    [InlineData(null, null, "127.0.0.1:47703", "127.0.0.1:47702")]
    [InlineData("off", "off", null, null)]
    [InlineData("127.0.0.1:0", null, "127.0.0.1:0", null)]
    [InlineData(null, "[::1]:45000", null, "[::1]:45000")]
    [InlineData("[::1]:45001", "[::1]:45000", "[::1]:45001", "[::1]:45000")]
    public async Task Host_routes_udp_locally_unless_explicitly_configured(string? listen, string? destination,
        string? expectedListen, string? expectedDestination)
    {
        var args = new List<string>();
        if (listen != null) args.Add($"--Tutti:Telemetry:Listen={listen}");
        if (destination != null) args.Add($"--Tutti:Telemetry:Destination={destination}");
        await using var app = NodeApp.Build(args.ToArray(), builder =>
            builder.Services.AddSingleton<Tutti.Node.Seams.ISecretStore, Tutti.Testing.FakeSecretStore>());
        var options = app.Services.GetRequiredService<TelemetryOptions>();
        Assert.Equal(expectedListen, options.Listen);
        Assert.Equal(expectedDestination, options.Destination);
        Assert.Empty(options.Operators);
    }

    [Fact]
    public async Task Publishing_does_not_wait_for_a_receiver_and_commands_still_require_authorization()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        // Reserve a free destination, then leave it unbound while the first cycles run.
        IPEndPoint destination;
        using (var reserve = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            destination = (IPEndPoint)reserve.Client.LocalEndPoint!;
        await using var host = new Tutti.Acceptance.Support.TestNode()
            .WithSetting("Tutti:Telemetry:Listen", "127.0.0.1:0")
            .WithSetting("Tutti:Telemetry:Destination", destination.ToString());
        var link = host.Services.GetRequiredService<TelemetryLink>();
        var target = await link.Bound.WaitAsync(timeout.Token);
        var time = host.Services.GetRequiredService<Microsoft.Extensions.Time.Testing.FakeTimeProvider>();
        while (link.Sent < 20)
        {
            time.Advance(TimeSpan.FromMilliseconds(50));
            await Task.Delay(10, timeout.Token);
        }
        using var reader = new UdpClient(destination);
        while (reader.Available == 0)
        {
            time.Advance(TimeSpan.FromMilliseconds(50));
            await Task.Delay(10, timeout.Token);
        }
        var sample = SpacePacket.Decode((await reader.ReceiveAsync(timeout.Token)).Buffer, 1452)!;
        Assert.InRange(sample.Apid, 1, 20);
        using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var id = Guid.NewGuid();
        var body = JsonSerializer.SerializeToElement(new
        {
            @operator = "unknown", id, command = "ProbeAgents", parameters = new { }, mac = ""
        });
        var command = new SpacePacket(100, 1, time.GetUtcNow().ToUnixTimeMilliseconds(), sample.Node, body);
        await client.SendAsync(command.Encode(), target);
        var response = SpacePacket.Decode((await client.ReceiveAsync(timeout.Token)).Buffer, 1452)!;
        Assert.Equal(22, response.Apid);
        Assert.Equal(id, response.Body.GetProperty("id").GetGuid());
        Assert.Equal("Unauthorized", response.Body.GetProperty("status").GetString());
    }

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
