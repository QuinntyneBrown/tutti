using System.Net;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Node.Tests;

// L2-057 AC2: an in-memory network connects many nodes in one process, with latency, loss and partitions.
public class SimulatedNetworkTests
{
    private static readonly byte[] Hello = "hello"u8.ToArray();

    private static async Task<ReceivedDatagram?> TryReceive(IMeshTransport transport, int waitMs = 200)
    {
        using var cts = new CancellationTokenSource(waitMs);
        try
        {
            await foreach (var d in transport.ReceiveAllAsync(cts.Token)) return d;
        }
        catch (OperationCanceledException) { }
        return null;
    }

    [Fact]
    public async Task Multicast_reaches_every_other_member_but_not_the_sender()
    {
        var net = new SimulatedNetwork(TimeProvider.System, seed: 1);
        var a = net.Join("a");
        var b = net.Join("b");
        var c = net.Join("c");

        await a.SendMulticastAsync(Hello);

        Assert.Equal(Hello, (await TryReceive(b))!.Value.Payload.ToArray());
        Assert.Equal(a.LocalEndpoint, (await TryReceive(c))!.Value.From);
        Assert.Null(await TryReceive(a, 50));
    }

    [Fact]
    public async Task Unicast_reaches_only_the_addressee()
    {
        var net = new SimulatedNetwork(TimeProvider.System, seed: 1);
        var a = net.Join("a");
        var b = net.Join("b");
        var c = net.Join("c");

        await a.SendUnicastAsync(b.LocalEndpoint, Hello);

        Assert.NotNull(await TryReceive(b));
        Assert.Null(await TryReceive(c, 50));
    }

    [Fact]
    public async Task Partition_blocks_traffic_between_groups_until_healed()
    {
        var net = new SimulatedNetwork(TimeProvider.System, seed: 1);
        var a = net.Join("a");
        var b = net.Join("b");
        var c = net.Join("c");
        net.Partition(["a", "b"], ["c"]);

        await a.SendMulticastAsync(Hello);
        Assert.NotNull(await TryReceive(b));
        Assert.Null(await TryReceive(c, 50));

        net.Heal();
        await a.SendMulticastAsync(Hello);
        Assert.NotNull(await TryReceive(c));
    }

    [Fact]
    public async Task Loss_rate_drops_datagrams_deterministically_for_a_seed()
    {
        int Delivered(int seed)
        {
            var net = new SimulatedNetwork(TimeProvider.System, seed) { LossRate = 0.2 };
            var a = net.Join("a");
            net.Join("b");
            for (var i = 0; i < 1000; i++) a.SendMulticastAsync(Hello).AsTask().Wait();
            return net.DeliveredCount;
        }

        var first = Delivered(7);
        Assert.Equal(first, Delivered(7));
        Assert.InRange(first, 740, 860);
    }

    [Fact]
    public async Task Latency_follows_the_injected_clock()
    {
        var time = new FakeTimeProvider();
        var net = new SimulatedNetwork(time, seed: 1) { Latency = TimeSpan.FromMilliseconds(50) };
        var a = net.Join("a");
        var b = net.Join("b");

        await a.SendMulticastAsync(Hello);
        Assert.Null(await TryReceive(b, 50));

        time.Advance(TimeSpan.FromMilliseconds(50));
        Assert.NotNull(await TryReceive(b));
    }
}
