// Traces to: L2-050 AC1 (one intent per new job when many nodes are free)
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Testing;

namespace Tutti.Acceptance;

[Collection(nameof(Soak))]
public sealed class ClaimStaggerTests : IAsyncDisposable
{
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly List<TestNode> _nodes = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private async Task Drive(Func<bool> condition, int maxMs = 30_000)
    {
        for (var moved = 0; !condition(); moved += 10)
        {
            if (moved > maxMs) throw new TimeoutException($"Nothing happened in {maxMs / 1000} s of node time.");
            await Task.Delay(5);
            _time.Advance(TimeSpan.FromMilliseconds(10));
        }
    }

    // Without the stagger, every free node sent an intent for each new job, and all but one wasted the claim window.
    [Fact]
    public async Task A_new_job_draws_one_claim_intent_when_eight_nodes_are_free()
    {
        var network = new SimulatedNetwork(_time, seed: 50) { Latency = TimeSpan.FromMilliseconds(1) };
        for (var i = 0; i < 8; i++) _nodes.Add(new TestNode().OnNetwork(network, _time, $"n{i}").JoinFactory(Studio));
        await Drive(() => _nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 7));
        foreach (var node in _nodes)
        {
            await node.InstallFakeAgentAsync();
            (await (await node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
        }
        // Wait for announcements that say every node accepts and has a free slot.
        await Drive(() => _nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().All(p => p is { Accepting: true, FreeSlots: > 0 })));

        var client = await _nodes[0].CreateSessionClientAsync();
        var ids = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "test", ["title"] = $"One {i}", ["prompt"] = $"One intent {i} {Guid.NewGuid()}" });
            ids.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid());
            await Drive(() => _nodes[0].Services.GetRequiredService<LedgerStore>().GetJob(ids[^1])?.Status.IsTerminal() == true);
        }

        var store = _nodes[0].Services.GetRequiredService<LedgerStore>();
        Assert.All(ids, id => Assert.Single(store.EventsFor(id).OfType<JobClaimIntent>()));
    }
}
