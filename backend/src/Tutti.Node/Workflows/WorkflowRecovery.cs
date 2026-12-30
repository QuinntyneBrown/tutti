using System.Text.Json.Serialization;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Node.Workflows;

/// <summary>A step that ended without success and can run again (L2-275). <see cref="State"/> is <c>failed</c> or <c>cancelled</c>.</summary>
public sealed record ResumeStep(Guid JobId, Guid RunId, int CardId, string Title, string Prompt, string State, string? Cause, string? Summary, int Attempts);

/// <summary>A step that was cancelled only because of others. It runs again once all of <see cref="By"/> do.</summary>
public sealed record ResumeBlocked(string Title, Guid[] By);

public sealed record ResumePlan(ResumeStep[] Steps, ResumeBlocked[] Blocked);

/// <summary>The steps to run again. Without a list, every failed one.</summary>
public sealed record ResumeRequest(ResumeChoice[]? Steps = null);

public sealed record ResumeChoice(Guid JobId, string? Prompt = null);

/// <summary>One time the owner resumed a run: which job replaced which, and whether its prompt was changed.</summary>
public sealed record WorkflowResume(DateTimeOffset At, WorkflowReplacement[] Steps);

public sealed record WorkflowReplacement(int CardId, string Title, Guid Was, Guid JobId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool PromptEdited = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Repair = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool SentBack = false);

/// <summary>What a resume changes in one run of the tree.</summary>
internal sealed record ResumedRun(WorkflowRun Run, IReadOnlyList<JobCreated> Events, IReadOnlyList<WorkflowRun> Created,
    IReadOnlyList<Guid> DroppedGenerators, IReadOnlyList<(WorkflowTaskBatch Batch, WorkflowTaskItem[] Tasks)> Batches,
    IReadOnlyList<JobSuperseded> Superseded);

/// <summary>
/// Works out what stopped a run and what continues when it is resumed (L2-275). Every failed step, and every step the
/// owner cancelled, is a cause. A step that was cancelled because of causes runs again when all of them are chosen.
/// </summary>
internal sealed class WorkflowRecovery(WorkflowStore store, LedgerStore jobs)
{
    private const string DependencyFailed = "dependency-failed";
    private static readonly HashSet<Guid> None = [];

    /// <summary>Stands for a declined pause (L2-286 AC6): nobody can choose it, so what it stopped never runs again.</summary>
    private static readonly Guid Declined = Guid.Empty;

    private sealed class Causes
    {
        public bool Declines => Cards.Values.Any(c => c.Contains(Declined));
        public Dictionary<int, HashSet<Guid>> Cards { get; } = [];
        public Dictionary<Guid, HashSet<Guid>> Tasks { get; } = [];
        public List<ResumeStep> Steps { get; } = [];
        public List<ResumeBlocked> Blocked { get; } = [];
        public HashSet<Guid> All => [.. Steps.Select(s => s.JobId)];
    }

    public ResumePlan Plan(WorkflowRun run)
    {
        var steps = new List<ResumeStep>();
        var blocked = new List<ResumeBlocked>();
        void Add(WorkflowRun r)
        {
            var found = Find(r);
            steps.AddRange(found.Steps);
            blocked.AddRange(found.Blocked);
        }
        Add(run);
        return new([.. steps], [.. blocked]);
    }

    /// <summary>The causes behind each step of a run, those of its nested runs included.</summary>
    private Causes Find(WorkflowRun run)
    {
        var found = new Causes();
        var byCard = run.Jobs.ToDictionary(j => j.CardId);
        var pauses = (run.Pauses ?? []).ToDictionary(p => p.CardId);
        var subRuns = (run.SubRuns ?? []).ToDictionary(s => s.CardId);
        foreach (var (card, draft) in run.Definition.Plan())
        {
            // A repeated branch leaves out the steps before it.
            HashSet<Guid> after = [.. card.After.SelectMany(id => found.Cards.GetValueOrDefault(id) ?? None)];
            HashSet<Guid> mine = [];
            if (pauses.TryGetValue(card.Id, out var pause))
            {
                if (pause.Status == "Cancelled") mine = pause.Decisions is [.., { Decision: PauseDecision.Declined }] ? [.. after, Declined] : after;
                else if (pause.Status == "Blocked" && after.Count > 0) mine = after;
            }
            else if (subRuns.TryGetValue(card.Id, out var sub))
            {
                if (sub.Deferred && (sub.Status == "Cancelled" || (sub.Status == "Blocked" && after.Count > 0)))
                {
                    mine = after;
                    if (!after.Contains(Declined)) found.Blocked.Add(new(card.Title, [.. after]));
                }
                else if (!sub.Deferred && sub.Status != WorkflowStore.Skipped && store.Get(sub.RunId) is { } child)
                {
                    var inner = Find(child);
                    found.Steps.AddRange(inner.Steps);
                    found.Blocked.AddRange(inner.Blocked);
                    if (child.Status is "Failed" or "Cancelled") mine = inner.Declines ? [.. inner.All, Declined] : inner.All;
                }
            }
            else if (byCard.TryGetValue(card.Id, out var step))
            {
                var job = step.Deferred ? null : jobs.GetJob(step.JobId);
                var batch = run.TaskLists?.FirstOrDefault(b => b.ParentId == step.JobId);
                if ((step.Status == "Cancelled" && (job is null || Because(job))) || (step.Status == "Blocked" && after.Count > 0))
                {
                    mine = after;
                    if (!after.Contains(Declined)) found.Blocked.Add(new(card.Title.Length > 0 ? card.Title : draft!.Title, [.. after]));
                }
                else if (step.Status is "Failed" or "Cancelled")
                {
                    mine = [.. after, step.JobId];
                    found.Steps.Add(Step(run, card.Id, job!));
                }
                // The job gave a list that Tutti couldn't read. The steps after it went on.
                else if (step.Status == "Succeeded" && batch?.State == "Failed")
                    found.Steps.Add(Step(run, card.Id, job!) with { State = "failed", Cause = FailureCauses.OutputRejected, Summary = "Its task list was unreadable." });
                if (batch is not null && Plain(batch)) FindTasks(run, card.Id, batch, found);
            }
            found.Cards[card.Id] = mine;
        }
        return found;
    }

    /// <summary>A reviewed list handles its own rejections and failures (L2-093).</summary>
    private static bool Plain(WorkflowTaskBatch batch) => batch is { State: "Queued" } && batch.Jobs.All(t => t.Check is null);

    private void FindTasks(WorkflowRun run, int cardId, WorkflowTaskBatch batch, Causes found)
    {
        foreach (var job in batch.Jobs.Select(t => t.JobId).OfType<Guid>().Select(jobs.GetJob).OfType<JobState>())
        {
            HashSet<Guid> after = [.. job.Draft.DependsOn.SelectMany(id => found.Tasks.GetValueOrDefault(id) ?? None)];
            found.Tasks[job.JobId] = [];
            if ((job.Status == JobStatus.Cancelled && Because(job)) || (job.Status == JobStatus.Blocked && after.Count > 0))
            {
                found.Tasks[job.JobId] = after;
                found.Blocked.Add(new(job.Draft.Title, [.. after]));
            }
            else if (job.Status is JobStatus.Failed or JobStatus.Cancelled)
            {
                found.Tasks[job.JobId] = [.. after, job.JobId];
                found.Steps.Add(Step(run, cardId, job));
            }
        }
    }

    private static bool Because(JobState job) => job.Reason?.StartsWith(DependencyFailed, StringComparison.Ordinal) == true;

    private static ResumeStep Step(WorkflowRun run, int cardId, JobState job) => new(job.JobId, run.Id, cardId, job.Draft.Title, job.Draft.Prompt,
        job.Status == JobStatus.Cancelled ? "cancelled" : "failed", FailureCauses.Of(job), job.Result?.Summary ?? job.Reason, job.AttemptCount);

    /// <summary>The changes that run the chosen steps again, one entry per run they touch. Nested runs come first.</summary>
    public IReadOnlyList<ResumedRun> Apply(WorkflowRun run, IReadOnlyDictionary<Guid, string?> chosen, DateTimeOffset now,
        Func<WorkflowRun, IReadOnlyList<WorkflowStep>, Guid[]?, (WorkflowRun Run, List<JobCreated> Events, List<WorkflowRun> CreatedRuns)> advance)
    {
        var changes = new List<ResumedRun>();
        Apply(run);
        return changes;

        WorkflowRun Apply(WorkflowRun current)
        {
            var found = Find(current);
            bool Again(HashSet<Guid>? causes) => causes is { Count: > 0 } && causes.All(chosen.ContainsKey);
            var titles = current.Definition.Cards.ToDictionary(c => c.Id, c => c.Title);
            var replaced = new List<WorkflowReplacement>();
            var edited = new Dictionary<int, string>();
            var dropped = new List<Guid>();
            Guid[]? incoming = null;

            var cards = current.Jobs.Select(step =>
            {
                var unreadable = step.Status == "Succeeded" && chosen.ContainsKey(step.JobId) && found.Steps.Any(s => s.JobId == step.JobId);
                if (!Again(found.Cards.GetValueOrDefault(step.CardId)) && !unreadable) return step;
                if (step.Deferred) return step with { Status = "Blocked" };
                var old = jobs.GetJob(step.JobId)!;
                if (current.Definition.Cards.Single(c => c.Id == step.CardId).After.Length == 0 && old.Draft.DependsOn.Count > 0)
                    incoming = [.. old.Draft.DependsOn]; // the steps before a nested run
                var prompt = Changed(old);
                if (prompt is not null) edited[step.CardId] = prompt;
                var id = Guid.NewGuid();
                replaced.Add(new(step.CardId, old.Draft.Title, step.JobId, id, prompt is not null));
                if (current.TaskLists?.Any(b => b.ParentId == step.JobId) == true) dropped.Add(step.JobId);
                return new WorkflowJob(step.CardId, id, "Blocked", Deferred: true);
            }).ToArray();

            var subRuns = current.SubRuns?.Select(sub =>
                sub.Deferred ? Again(found.Cards.GetValueOrDefault(sub.CardId)) ? sub with { Status = "Blocked" } : sub
                : store.Get(sub.RunId) is { } child ? sub with { Status = Apply(child).Status } : sub).ToArray();

            var tasks = new List<JobCreated>();
            var batches = new List<(WorkflowTaskBatch, WorkflowTaskItem[])>();
            foreach (var batch in (current.TaskLists ?? []).Where(b => Plain(b) && !dropped.Contains(b.ParentId)))
            {
                var ids = new Dictionary<Guid, Guid>();
                var items = batch.Jobs.Select(item =>
                {
                    if (item.JobId is not { } was || !Again(found.Tasks.GetValueOrDefault(was))) return item with { Status = null };
                    var old = jobs.GetJob(was)!;
                    var id = ids[was] = Guid.NewGuid();
                    var prompt = Changed(old);
                    replaced.Add(new(batch.CardId, old.Draft.Title, was, id, prompt is not null));
                    tasks.Add(new JobCreated
                    {
                        JobId = id, RetryOf = was,
                        Draft = old.Draft with
                        {
                            Prompt = prompt ?? old.Draft.Prompt, DedupKey = $"workflow:{id:N}",
                            DependsOn = [.. old.Draft.DependsOn.Select(d => ids.GetValueOrDefault(d, d))],
                        },
                    });
                    return item with { JobId = id, Status = null, Prompt = prompt ?? item.Prompt };
                }).ToArray();
                if (ids.Count > 0) batches.Add((batch, items));
            }

            var next = current with
            {
                Jobs = cards,
                SubRuns = subRuns,
                Pauses = current.Pauses?.Select(p => p.Status is "Cancelled" or "Blocked" && Again(found.Cards.GetValueOrDefault(p.CardId)) ? p with { Status = "Blocked" } : p).ToArray(),
                Definition = edited.Count == 0 ? current.Definition : current.Definition with
                {
                    Cards = [.. current.Definition.Cards.Select(c => edited.TryGetValue(c.Id, out var prompt) ? c with { Prompt = prompt } : c)],
                },
                TaskLists = [.. (current.TaskLists ?? []).Where(b => !dropped.Contains(b.ParentId))
                    .Select(b => batches.FirstOrDefault(x => x.Item1 == b) is { Item2: { } items } ? b with { Tasks = items } : b)],
            };
            if (replaced.Count > 0) next = next with { Resumes = [.. current.Resumes ?? [], new(now, [.. replaced])] };
            var (updated, events, created) = advance(next, next.Definition.Plan(), incoming);
            var was = replaced.ToDictionary(r => r.JobId, r => r.Was);
            var superseded = replaced
                .Where(r => jobs.GetJob(r.Was)?.Status == JobStatus.Blocked)
                .Select(r => new JobSuperseded { JobId = r.Was, By = r.JobId })
                .ToList();
            var all = events.Select(e => was.TryGetValue(e.JobId, out var old) ? e with { RetryOf = old } : e).Concat(tasks).ToList();
            changes.Add(new(updated, all, created, dropped, batches, superseded));
            return updated;
        }

        string? Changed(JobState old) =>
            chosen.GetValueOrDefault(old.JobId) is { } prompt && prompt != old.Draft.Prompt ? prompt : null;
    }
}
