using System.Text.Json.Serialization;
using Tutti.Node.Ledger;
using Tutti.Node.Scheduling;

namespace Tutti.Node.Workflows;

/// <summary>One thing the owner should know about a run; the run's page words it. Unused fields are left out.</summary>
public sealed record WorkflowNotice(string Kind)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Agent { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public DateTimeOffset? Until { get; init; }
    /// <summary>The step it is about, and how many others like it there are.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Step { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Others { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Cause { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Attempts { get; init; }
    /// <summary>What was said about it, and whether other work goes on.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Text { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Busy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string[]? Steps { get; init; }
    /// <summary>The branch that changes are merged into, how many are there, and how many there will be.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Branch { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Done { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Total { get; init; }
    /// <summary>How many of the run's jobs it concerns.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Jobs { get; init; }
}

/// <summary>What holds a run up or needs its owner, read when its page asks (L1-032).</summary>
public sealed class WorkflowNotices(WorkflowStore store, WorkflowTaskStore tasks, LedgerStore jobs, UnrunnableJobs unrunnable, WorkflowEvents events)
{
    /// <summary>The steps that a run went on without, those of its nested runs included.</summary>
    private IEnumerable<string> Gaps(WorkflowRun run)
    {
        var titles = run.Definition.Cards.ToDictionary(c => c.Id, c => c.Title.Length > 0 ? c.Title : $"Step {c.Id}");
        return run.Jobs.Where(j => j.Status == WorkflowStore.Skipped).Select(j => titles[j.CardId])
            .Concat((run.SubRuns ?? []).SelectMany(s => s.Status == WorkflowStore.Skipped ? [titles[s.CardId]]
                : s.Status == WorkflowStore.WithGaps && store.Get(s.RunId) is { } child ? Gaps(child) : []));
    }

    public IReadOnlyList<WorkflowNotice>? ForRun(Guid id)
    {
        if (store.Get(id) is not { } run) return null;
        var waiting = run.JobIds.Select(jobs.GetJob).OfType<JobState>().Where(j => j.Status == JobStatus.Queued)
            .Select(unrunnable.WaitingFor).OfType<JobWaiting>().ToList();
        var notices = new List<WorkflowNotice>();
        // L2-275
        var stopped = new WorkflowRecovery(store, jobs).Plan(run);
        if (stopped.Steps.Where(s => s.State == "failed").ToList() is [var first, ..] failed)
            notices.Add(new("failed") { Step = first.Title, Others = failed.Count - 1, Cause = first.Cause, Attempts = first.Attempts,
                Jobs = stopped.Blocked.Length });
        // L2-276
        if (run.Status == WorkflowStore.WithGaps) notices.Add(new("gaps") { Steps = [.. Gaps(run)] });
        // L2-271
        notices.AddRange(waiting.Where(w => w.Reason is JobWaiting.AgentLimit or JobWaiting.AgentSignedOut).GroupBy(w => (w.Reason, w.Agent))
            .Select(g => new WorkflowNotice(g.Key.Reason) { Agent = g.Key.Agent, Until = g.Min(w => w.Until), Jobs = g.Count() }));
        // L2-277: a first list or a final check that waits is part of the plan, and the page shows it as a review.
        foreach (var held in tasks.ForRun(id).Where(b => b.State is "Auditing" or "Review").SelectMany(b => b.Tasks)
            .Where(t => t is { JobId: null, Check: { Hold: true, Because: not (null or HoldReasons.First or HoldReasons.Final) } }))
            notices.Add(new("held") { Step = held.Title, Cause = held.Check!.Because, Text = held.Check.Reason, Busy = run.TaskLists!.Any(b => b.Stage == "Auditing") });
        // L2-278
        if (run.Definition.Unattended?.Integrate == true)
            foreach (var batch in tasks.ForRun(id).Where(b => b.State is "Auditing" or "Review"))
            {
                var (done, total) = IssueReview.Progress(batch);
                if (batch.Tasks.Any(t => t.Check?.Step == "integrate") && done < total)
                    notices.Add(new("integrating") { Branch = jobs.GetJob(batch.ParentId)?.Draft.Repository?.Ref, Done = done, Total = total });
            }
        // L2-281
        if (events.Problem(id) is { } problem) notices.Add(new("email") { Cause = problem });
        return notices;
    }
}
