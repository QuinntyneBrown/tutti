// Traces to: L2-043 AC1-AC2, L2-023 AC4, L2-057 AC2
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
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
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class PartitionToleranceTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public PartitionToleranceTests() => _network = new SimulatedNetwork(_time, seed: 65);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private async Task Drive(Func<bool> condition, int stepMs = 20, int maxMs = 60_000)
    {
        for (var moved = 0; !condition(); moved += stepMs)
        {
            if (moved > maxMs) throw new TimeoutException($"Nothing happened in {maxMs / 1000} s of node time.");
            await Task.Delay(2);
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
        }
    }

    private async Task<TestNode[]> MembersAsync(params string[] names)
    {
        var nodes = names.Select(name =>
        {
            var node = new TestNode().OnNetwork(_network, _time, name).JoinFactory(Studio);
            _nodes.Add(node);
            return node;
        }).ToArray();
        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == nodes.Length - 1));
        return nodes;
    }

    private static LedgerStore Store(TestNode node) => node.Services.GetRequiredService<LedgerStore>();
    private static Guid IdOf(TestNode node) => node.Services.GetRequiredService<LocalLedger>().NodeId;
    private static string Json(JobState? state) => JsonSerializer.Serialize(state, LedgerJson.Options);

    private static async Task<HttpResponseMessage> PostAsync(TestNode node, string title) =>
        await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement", ["title"] = title, ["prompt"] = $"Work on {title} ({Guid.NewGuid()})",
        });

    private static async Task<Guid> SubmitAsync(TestNode node, string title)
    {
        var response = await PostAsync(node, title);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static async Task AcceptAsync(TestNode node) =>
        (await (await node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();

    // L2-043 AC1 and L2-057 AC2: both sides create 10 jobs; after healing all three nodes show all 20 with identical
    // states within 15 s, in under 5 s of real time.
    [Fact]
    public async Task After_a_partition_heals_every_node_shows_the_same_20_jobs()
    {
        var (a, b, c) = await MembersAsync("a", "b", "c") is var n ? (n[0], n[1], n[2]) : default;
        _network.Partition(["a", "b"], ["c"]);

        var ids = new List<Guid>();
        for (var i = 0; i < 10; i++) ids.Add(await SubmitAsync(i % 2 == 0 ? a : b, $"Left {i}"));
        for (var i = 0; i < 10; i++) ids.Add(await SubmitAsync(c, $"Right {i}"));
        await Drive(() => ids.Take(10).All(id => Store(a).GetJob(id) is not null && Store(b).GetJob(id) is not null));
        Assert.All(ids.Take(10), id => Assert.Null(Store(c).GetJob(id)));
        Assert.All(ids.Skip(10), id => Assert.Null(Store(a).GetJob(id)));

        _network.Heal();
        var (healed, clock) = (_time.GetUtcNow(), Stopwatch.StartNew());
        await Drive(() => ids.All(id => Json(Store(a).GetJob(id)) is var s && s != "null" && s == Json(Store(b).GetJob(id)) && s == Json(Store(c).GetJob(id))));

        Assert.True(_time.GetUtcNow() - healed <= TimeSpan.FromSeconds(15), $"took {(_time.GetUtcNow() - healed).TotalSeconds} s of node time");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"took {clock.Elapsed.TotalSeconds} s of real time");
        Assert.Equal(20, ids.Distinct().Count());
    }

    // L2-043 AC2: a node cut off from every peer still answers 202 for a local submission and runs the job itself.
    [Fact]
    public async Task A_node_cut_off_from_every_peer_accepts_and_runs_a_local_job()
    {
        var (_, b) = await MembersAsync("a", "b") is var n ? (n[0], n[1]) : default;
        await b.InstallFakeAgentAsync();
        await AcceptAsync(b);
        _network.Partition(["a"], ["b"]);

        var id = await SubmitAsync(b, "Offline work");

        await Drive(() => Store(b).GetJob(id)?.Status == JobStatus.Succeeded);
        Assert.Equal(IdOf(b), Store(b).GetJob(id)!.Node);
        Assert.Single(b.Services.GetRequiredService<FakeAgentRunner>().Runs);
    }

    // L2-023 AC4: both sides claim the same job; after healing the claim that sorts first is kept, the other node
    // stops its agent within 5 s, and its run is recorded as JobSuperseded.
    [Fact]
    public async Task A_job_claimed_on_both_sides_keeps_the_first_claim_and_stops_the_other_run()
    {
        var (a, c) = await MembersAsync("a", "c") is var n ? (n[0], n[1]) : default;
        var stopped = new ConcurrentDictionary<TestNode, DateTimeOffset>();
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        foreach (var node in new[] { a, c })
        {
            await node.InstallFakeAgentAsync();
            var self = node;
            node.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
            {
                try { await finish.Task.WaitAsync(ct); }
                catch (OperationCanceledException) { stopped[self] = _time.GetUtcNow(); throw; }
                return (["done"], new AgentRunResult(0, false));
            };
        }
        var id = await SubmitAsync(a, "Claimed twice");
        await Drive(() => Store(c).GetJob(id) is not null);

        _network.Partition(["a"], ["c"]);
        await AcceptAsync(a);
        await AcceptAsync(c);
        await Drive(() => Store(a).GetJob(id)?.Node == IdOf(a) && Store(c).GetJob(id)?.Node == IdOf(c)
                          && a.Services.GetRequiredService<FakeAgentRunner>().Runs.Count == 1
                          && c.Services.GetRequiredService<FakeAgentRunner>().Runs.Count == 1);

        _network.Heal();
        var healed = _time.GetUtcNow();
        await Drive(() => Store(a).EventsFor(id).OfType<JobClaimed>().Count() == 2 && Store(c).EventsFor(id).OfType<JobClaimed>().Count() == 2);
        var claims = Store(a).EventsFor(id).OfType<JobClaimed>().Order(EventOrder.Instance).Cast<JobClaimed>().ToList();
        var (winner, loser) = claims[0].Node == IdOf(a) ? (a, c) : (c, a);

        await Drive(() => stopped.ContainsKey(loser)
                          && new[] { a, c }.All(x => Store(x).EventsFor(id).OfType<JobSuperseded>().Any()));
        Assert.True(stopped[loser] - healed <= TimeSpan.FromSeconds(5), $"stopped after {(stopped[loser] - healed).TotalSeconds} s");
        Assert.False(stopped.ContainsKey(winner));
        foreach (var node in new[] { a, c })
        {
            var superseded = Assert.Single(Store(node).EventsFor(id).OfType<JobSuperseded>());
            Assert.Equal((IdOf(loser), IdOf(winner)), (superseded.Node, superseded.By));
            Assert.Equal((JobStatus.Running, IdOf(winner)), (Store(node).GetJob(id)!.Status, Store(node).GetJob(id)!.Node));
        }

        finish.SetResult();
        // Anti-entropy brings each side the other's events from the partition; then both hold the same state.
        await Drive(() => Store(a).GetJob(id)?.Status == JobStatus.Succeeded && Json(Store(a).GetJob(id)) == Json(Store(c).GetJob(id)));
        Assert.Equal(IdOf(winner), Store(a).GetJob(id)!.Node);
    }
}
