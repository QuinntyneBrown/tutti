// Traces to: L2-016
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

public class JobStateTests
{
    private static readonly Guid NodeA = Guid.Parse("00000000-0000-4000-8000-00000000000a");
    private static readonly Guid NodeB = Guid.Parse("00000000-0000-4000-8000-00000000000b");

    private static JobDraft Draft() => new() { Kind = JobKind.Implement, Title = "Add login", Prompt = "Add a login page" };

    private static string Snapshot(JobState? state) => JsonSerializer.Serialize(state, LedgerJson.Options);

    /// <summary>A random but causally plausible history for one job, from several origins.</summary>
    private static List<LedgerEvent> RandomHistory(Random random)
    {
        var job = Guid.NewGuid();
        var nodes = new[] { NodeA, NodeB, Guid.NewGuid() };
        var seq = nodes.ToDictionary(n => n, _ => 0L);
        long ts = 1_000_000L << 16;
        T Next<T>(T e, Guid origin) where T : LedgerEvent
        {
            ts += random.Next(0, 3); // ties happen, so the origin and sequence tie-breakers are exercised
            return e with { JobId = job, Origin = origin, Sequence = ++seq[origin], Timestamp = ts };
        }

        var events = new List<LedgerEvent> { Next(new JobCreated { Draft = Draft() }, nodes[0]) };
        for (var i = random.Next(1, 12); i > 0; i--)
        {
            var origin = nodes[random.Next(nodes.Length)];
            var runner = nodes[random.Next(nodes.Length)];
            events.Add(random.Next(9) switch
            {
                0 => Next(new JobClaimIntent { Node = runner }, origin),
                1 => Next(new JobClaimed { Node = runner }, origin),
                2 => Next(new JobStarted { Node = runner }, origin),
                3 => Next(new JobHeartbeat { Node = runner }, origin),
                4 => Next(new JobCompleted { Node = runner, Outcome = random.Next(2) == 0 ? JobOutcome.Succeeded : JobOutcome.Failed, Summary = "s", ExitCode = 0 }, origin),
                5 => Next(new JobCancelRequested(), origin),
                6 => Next(new JobCancelled { Reason = "cancelled" }, origin),
                7 => Next(new JobRequeued { Node = runner, Reason = "lease-expired" }, origin),
                _ => Next(new JobSuperseded { By = Guid.NewGuid() }, origin),
            });
        }
        return events;
    }

    // L2-016 AC1: the same events in any order give the same job state (1000 random orderings).
    [Fact]
    public void Same_events_in_any_order_give_the_same_state()
    {
        var random = new Random(16);
        for (var history = 0; history < 50; history++)
        {
            var events = RandomHistory(random);
            var expected = Snapshot(JobReducer.Reduce(events));
            for (var ordering = 0; ordering < 20; ordering++)
            {
                var shuffled = events.OrderBy(_ => random.Next()).ToList();
                Assert.Equal(expected, Snapshot(JobReducer.Reduce(shuffled)));
            }
        }

        // and one history across 1000 orderings, with duplicates delivered twice
        var one = RandomHistory(new Random(1016));
        var reference = Snapshot(JobReducer.Reduce(one));
        for (var ordering = 0; ordering < 1000; ordering++)
        {
            var shuffled = one.Concat(one.Take(random.Next(one.Count))).OrderBy(_ => random.Next()).ToList();
            Assert.Equal(reference, Snapshot(JobReducer.Reduce(shuffled)));
        }
    }

    // L2-016 AC2: a terminal job stays terminal when a later non-terminal event arrives.
    [Fact]
    public void Terminal_job_stays_terminal()
    {
        var job = Guid.NewGuid();
        LedgerEvent[] events =
        [
            new JobCreated { JobId = job, Origin = NodeA, Sequence = 1, Timestamp = 10, Draft = Draft() },
            new JobClaimed { JobId = job, Origin = NodeA, Sequence = 2, Timestamp = 20, Node = NodeA },
            new JobStarted { JobId = job, Origin = NodeA, Sequence = 3, Timestamp = 30, Node = NodeA },
            new JobCompleted { JobId = job, Origin = NodeA, Sequence = 4, Timestamp = 40, Node = NodeA, Outcome = JobOutcome.Succeeded, Summary = "done", ExitCode = 0 },
            new JobRequeued { JobId = job, Origin = NodeB, Sequence = 1, Timestamp = 50, Node = NodeA, Reason = "lease-expired" },
            new JobHeartbeat { JobId = job, Origin = NodeA, Sequence = 5, Timestamp = 60, Node = NodeA },
        ];

        var state = JobReducer.Reduce(events)!;

        Assert.Equal(JobStatus.Succeeded, state.Status);
        Assert.Equal("done", state.Result?.Summary);
        Assert.Equal(0, state.AttemptCount);
    }

    // L2-016 AC2 (audit): the late event is stored with the job's history, and the stored state stays terminal.
    [Fact]
    public async Task Late_event_is_kept_for_audit()
    {
        await using var node = new TestNode();
        _ = node.Server;
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        var job = Guid.NewGuid();

        ledger.Append(new JobCreated { JobId = job, Origin = NodeA, Sequence = 1, Timestamp = 10, Draft = Draft() });
        ledger.Append(new JobCancelRequested { JobId = job, Origin = NodeA, Sequence = 2, Timestamp = 20 });
        ledger.Append(new JobClaimed { JobId = job, Origin = NodeB, Sequence = 1, Timestamp = 30, Node = NodeB });

        Assert.Equal(JobStatus.Cancelled, ledger.GetJob(job)!.Status);
        Assert.Equal(3, ledger.EventsFor(job).Count);
    }

    [Fact]
    public async Task Local_events_get_gapless_sequences_and_survive_a_restart()
    {
        var data = TestNode.NewDataDirectory();
        Guid job;
        await using (var node = TestNode.WithData(data))
        {
            _ = node.Server;
            var ledger = node.Services.GetRequiredService<LocalLedger>();
            var created = ledger.Record(new JobCreated { JobId = Guid.NewGuid(), Draft = Draft() });
            // Claimed for another node, so start-up recovery (L2-026) leaves it alone.
            var claimed = ledger.Record(new JobClaimed { JobId = created.JobId, Node = Guid.NewGuid() });
            job = created.JobId;
            Assert.Equal(created.Sequence + 1, claimed.Sequence);
            Assert.True(claimed.Timestamp > created.Timestamp);
        }

        await using (var node = TestNode.WithData(data))
        {
            _ = node.Server;
            var store = node.Services.GetRequiredService<LedgerStore>();
            Assert.Equal(JobStatus.Running, store.GetJob(job)!.Status);
            var next = node.Services.GetRequiredService<LocalLedger>().Record(new JobHeartbeat { JobId = job, Node = Guid.Empty });
            Assert.Equal(3, next.Sequence);
        }
    }
}
