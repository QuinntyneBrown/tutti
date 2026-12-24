using System.Text.Json.Serialization;
using Tutti.Node.Ledger;
using Tutti.Node.Scheduling;

namespace Tutti.Node.Workflows;

/// <summary>One thing the owner should know about a run; the run's page words it. Unused fields are left out.</summary>
public sealed record WorkflowNotice(string Kind)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Agent { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateTimeOffset? Until { get; init; }
    /// <summary>How many of the run's jobs it concerns.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Jobs { get; init; }
}

/// <summary>What holds a run up or needs its owner, read when its page asks (L1-032).</summary>
public sealed class WorkflowNotices(WorkflowStore store, LedgerStore jobs, UnrunnableJobs unrunnable)
{
    public IReadOnlyList<WorkflowNotice>? ForRun(Guid id)
    {
        if (store.Get(id) is not { } run) return null;
        var waiting = run.JobIds.Select(jobs.GetJob).OfType<JobState>().Where(j => j.Status == JobStatus.Queued)
            .Select(unrunnable.WaitingFor).OfType<JobWaiting>().ToList();
        // L2-271
        return waiting.Where(w => w.Reason is JobWaiting.AgentLimit or JobWaiting.AgentSignedOut).GroupBy(w => (w.Reason, w.Agent))
            .Select(g => new WorkflowNotice(g.Key.Reason) { Agent = g.Key.Agent, Until = g.Min(w => w.Until), Jobs = g.Count() }).ToList();
    }
}
