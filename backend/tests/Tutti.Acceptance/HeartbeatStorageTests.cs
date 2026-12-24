// Traces to: L2-283
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class HeartbeatStorageTests
{
    private static LedgerStore Store(TestNode node) => node.Services.GetRequiredService<LedgerStore>();
    private static LocalLedger Ledger(TestNode node) => node.Services.GetRequiredService<LocalLedger>();
    private static string Json(object? value) => JsonSerializer.Serialize(value, LedgerJson.Options);

    private static Guid Run(TestNode node, string title)
    {
        var job = Ledger(node).Record(new JobCreated { JobId = Guid.NewGuid(), Draft = new JobDraft { Kind = JobKind.Implement, Title = title, Prompt = title } }).JobId;
        Ledger(node).Record(new JobClaimed { JobId = job, Node = Ledger(node).NodeId });
        Ledger(node).Record(new JobStarted { JobId = job, Node = Ledger(node).NodeId });
        return job;
    }

    private static List<LedgerEvent> Beat(TestNode node, int times, params Guid[] jobs) =>
        [.. from _ in Enumerable.Range(0, times) from job in jobs select (LedgerEvent)Ledger(node).Record(new JobHeartbeat { JobId = job, Node = Ledger(node).NodeId })];

    // AC2, AC3: old heartbeats go, the state and the digest stay as if they were there.
    [Fact]
    public async Task Old_heartbeats_are_dropped_and_still_count_as_held()
    {
        await using var node = new TestNode();
        var (a, b) = (Run(node, "a"), Run(node, "b"));
        var slept = Ledger(node).Record(new JobHeartbeat { JobId = a, Node = Ledger(node).NodeId, SleptMs = 60_000 });
        var beats = Beat(node, 300, a, b);
        Assert.InRange(Store(node).CountEvents(), 7, 7 + 4 * LedgerStore.HeartbeatsKept);
        Assert.Equal(HybridTimestamp.ToDateTime(beats[^2].Timestamp), Store(node).GetJob(a)!.LastHeartbeatAt);
        Assert.Equal(60_000, Store(node).GetJob(a)!.SleptMs);
        Assert.Contains(Store(node).EventsFor(a), e => e.Sequence == slept.Sequence);
        Assert.Equal(beats[^1].Sequence, Assert.Single(Store(node).Digest()).Sequence);
        Assert.False(Store(node).Append(beats[0])); // a duplicate of a dropped one
        Assert.Equal(beats[^1].Sequence + 1, Ledger(node).Record(new JobHeartbeat { JobId = a, Node = Ledger(node).NodeId }).Sequence);
    }

    // AC3: a peer that asks for dropped sequences gets a heartbeat for each, so any version closes the gap.
    [Fact]
    public async Task A_peer_that_missed_the_run_catches_up_in_order()
    {
        await using var node = new TestNode();
        await using var late = new TestNode();
        var (a, b) = (Run(node, "a"), Run(node, "b"));
        var last = Beat(node, 300, a, b)[^1].Sequence;
        for (long next = 1; next <= last;)
        {
            var events = Store(node).Range(Ledger(node).NodeId, next, last, 100);
            Assert.Equal(Enumerable.Range(0, events.Count).Select(i => next + i), events.Select(e => e.Sequence));
            Assert.Equal(events.Count, late.Services.GetRequiredService<RemoteEventGate>().Admit(events).Stored);
            next += events.Count;
        }
        Assert.Equal(Json(Store(node).Digest()), Json(Store(late).Digest()));
        foreach (var job in new[] { a, b }) Assert.Equal(Json(Store(node).GetJob(job)), Json(Store(late).GetJob(job)));
        Assert.InRange(Store(late).CountEvents(), 6, 6 + 4 * LedgerStore.HeartbeatsKept);
    }

    // AC2, L2-019: a snapshot stands for the dropped heartbeats too, so a new peer gets a handful of events.
    [Fact]
    public async Task Compaction_covers_the_dropped_heartbeats()
    {
        await using var node = new TestNode();
        await using var late = new TestNode();
        var me = Ledger(node).NodeId;
        var (a, b) = (Run(node, "a"), Run(node, "b"));
        Beat(node, 300, a, b);
        Ledger(node).Record(new JobCompleted { JobId = a, Node = me, Outcome = JobOutcome.Succeeded, Summary = "done" });
        Beat(node, 200, b);
        var last = Ledger(node).Record(new JobCompleted { JobId = b, Node = me, Outcome = JobOutcome.Succeeded, Summary = "done" }).Sequence;
        var running = Json(Store(node).GetJob(b));
        Assert.True(Store(node).Compact(a));
        Assert.Equal(running, Json(Store(node).GetJob(b)));
        Assert.Equal(last, Assert.Single(Store(node).Digest()).Sequence);
        Assert.True(Store(node).Compact(b));

        var events = Store(node).Range(me, 1, last, 1000);
        Assert.Equal(2, events.Count);
        Assert.All(events, e => Assert.IsType<JobSnapshot>(e));
        Assert.Equal(2, late.Services.GetRequiredService<RemoteEventGate>().Admit(events).Stored);
        Assert.Equal(Json(Store(node).Digest()), Json(Store(late).Digest()));
        Assert.Equal(running, Json(Store(late).GetJob(b)));
    }
}
