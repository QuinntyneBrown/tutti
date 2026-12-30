// Traces to: L2-332
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Jobs;
using Tutti.Node.Scheduling;
using Tutti.Node.Workflows;

namespace Tutti.Acceptance;

public class Planning423Tests
{
    [Fact]
    public async Task Fresh_round_trip_survives_multicast_loss_and_total_loss_stays_unconfirmed()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow);
        var network = new Tutti.Testing.SimulatedNetwork(time, seed: 7);
        var factory = new Tutti.Node.Factory.FactoryMembership(Guid.NewGuid(), "Lab", new byte[32]);
        await using var a = new TestNode().OnNetwork(network, time, "a").JoinFactory(factory);
        await using var b = new TestNode().OnNetwork(network, time, "b").JoinFactory(factory);
        var client = await a.CreateSessionClientAsync();
        var table = a.Services.GetRequiredService<Tutti.Node.Presence.PeerTable>();
        _ = b.Services;
        async Task Advance(int seconds)
        {
            for (int i = 0; i < seconds * 20; i++) { time.Advance(TimeSpan.FromMilliseconds(50)); await Task.Delay(2); }
        }
        await Advance(5);
        Assert.Single(table.Snapshot());
        network.DropMulticastWhen = (_, _) => true;
        await Advance(18);
        async Task<bool> Check()
        {
            var pending = client.PostAsJsonAsync("/api/diagnostics/paths", new {});
            await Advance(5);
            var result = await pending.WaitAsync(TimeSpan.FromSeconds(3));
            result.EnsureSuccessStatusCode();
            var data = await result.Content.ReadFromJsonAsync<JsonElement>();
            return data.GetProperty("peers")[0].GetProperty("confirmed").GetBoolean();
        }
        var lost = 0;
        network.DropWhen = (from, _) => from == "b" && Interlocked.Increment(ref lost) <= 2;
        Assert.True(await Check());
        Assert.True(lost > 2);
        var repeated = await client.PostAsJsonAsync("/api/diagnostics/paths", new {});
        Assert.Equal(System.Net.HttpStatusCode.TooManyRequests, repeated.StatusCode);
        Assert.Equal(Tutti.Node.Presence.PeerStatus.Online, table.Snapshot().Single().Status);
        await Advance(12);
        network.DropWhen = (_, _) => true;
        Assert.False(await Check());
        Assert.Equal(0, a.Services.GetRequiredService<LedgerStore>().CountEvents());
    }
}
