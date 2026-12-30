// Traces to: L2-027 AC5
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Workspaces;
using Tutti.Node.Worker;

namespace Tutti.Acceptance;

public sealed class StrandedCancelTests
{
    [Fact]
    public async Task A_started_claim_needs_process_evidence_and_cannot_replace_a_late_success()
    {
        await using var node = new TestNode();
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        foreach (var finished in new[] { true, false })
        {
            var id = Guid.NewGuid();
            ledger.Record(new JobCreated { JobId = id, Draft = new JobDraft { Title = "Stop", Prompt = id.ToString() } });
            ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
            ledger.Record(new JobStarted { JobId = id, Node = ledger.NodeId });
            ledger.Record(new JobCancelRequested { JobId = id });
            await Task.Delay(JobWorker.IdlePoll + TimeSpan.FromMilliseconds(100));
            Assert.Equal(JobStatus.Running, store.GetJob(id)!.Status);
            if (finished)
                ledger.Record(new JobCompleted { JobId = id, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded, Summary = "done" });
            var path = await node.Services.GetRequiredService<IWorkspaceProvider>().CreateAsync(id, default);
            JobWorkspaces.WriteRecord(path, new CheckoutRecord(null, null, null, null)
                { ProcessId = 123, ProcessStartedAt = DateTimeOffset.UtcNow });
            await TestNode.Eventually(() => store.GetJob(id)!.Status.IsTerminal());
            Assert.Equal(finished ? JobStatus.Succeeded : JobStatus.Cancelled, store.GetJob(id)!.Status);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_local_claim_without_a_run_token_confirms_once(bool restart)
    {
        var data = TestNode.NewDataDirectory();
        var id = Guid.NewGuid();
        await using var first = TestNode.WithData(data);
        var ledger = first.Services.GetRequiredService<LocalLedger>();
        if (restart) await first.Services.GetRequiredService<JobWorker>().StopAsync(default);
        ledger.Record(new JobCreated { JobId = id, Draft = new JobDraft { Title = "Stop", Prompt = "Stop", MaxAttempts = 1 } });
        ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobCancelRequested { JobId = id });
        ledger.Record(new JobCancelRequested { JobId = id });
        if (restart) await first.KillAsync();
        await using var second = restart ? TestNode.WithData(data) : null;
        var store = (second ?? first).Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(id)?.Status == JobStatus.Cancelled);
        var events = store.EventsFor(id);
        Assert.Single(events.OfType<JobCancelled>());
        Assert.DoesNotContain(events, e => e is JobCompleted or JobRequeued or JobStarted);
    }
}
