using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;

namespace Tutti.Node.Scheduling;

// Treat schedule ticks as events, not reservations. A tick is skipped while its prior run is active.
public sealed class WorkflowProjection(WorkSchedules schedules, WorkflowSchedules loops, WorkflowStore runs, Storage.CurrentNode current)
{
    private sealed record Series(Guid Id, Func<DateTimeOffset, DateTimeOffset?> Next, Func<WorkflowDefinition>? Graph,
        Func<JobDraft>? Job, Guid[] Previous);
    private readonly PriorityQueue<Series, (DateTimeOffset At, Guid Id)> ticks = new();
    private readonly Dictionary<Guid, string> labels = [];
    private readonly HashSet<Guid> synthetic = [];
    private int visited;
    public bool Partial { get; private set; }
    public DateTimeOffset? Next => ticks.TryPeek(out _, out var key) ? key.At : null;
    public bool Synthetic(Guid id) => synthetic.Contains(id);
    public string Label(JobState job) => labels.TryGetValue(job.JobId, out var label) ? label + " / " + job.Draft.Title : job.Draft.Title;

    // Keep materialized jobs in the ledger. Only synthesize unreleased descendants.
    private Guid[] Deferred(WorkflowRun run, List<JobState> jobs, string path, Guid[] incoming)
    {
        var nodes = new Dictionary<int, Guid[]>();
        var external = (run.DependsOn ?? []).Concat(incoming).Distinct().ToArray();
        foreach (var (card, draft) in run.Definition.Plan())
        {
            var after = card.After.Length == 0 ? external : card.After.SelectMany(id => nodes[id]).Distinct().ToArray();
            if (card.Workflow is { } graph)
            {
                var sub = run.SubRuns?.FirstOrDefault(s => s.CardId == card.Id);
                if (sub == null || sub.Status is "Skipped" or "Succeeded") { nodes[card.Id] = []; continue; }
                var child = sub.Deferred ? null : runs.Get(sub.RunId);
                if (child == null)
                {
                    var effective = WorkflowParameters.Resolve(graph, card.WorkflowValues)
                        .Effective(run.Definition.LocalOnly, run.Definition.RequiredAgent, run.Definition.Unattended, run.Definition.ModelTier, run.Definition.ExternalOnly, run.Definition.TargetComputer);
                    child = WorkflowProgress.Initial(sub.RunId, effective, run.CreatedAt, effective.Plan());
                }
                nodes[card.Id] = Deferred(child, jobs, path + " / " + card.Title, after);
                continue;
            }
            if (draft == null)
            {
                var pause = run.Pauses?.FirstOrDefault(p => p.CardId == card.Id);
                if (pause?.Status is "Continued" or "Succeeded") { nodes[card.Id] = []; continue; }
                Partial = true;
                nodes[card.Id] = [run.Id]; // A pause cannot be resolved by predicting a time.
                continue;
            }
            var step = run.Jobs.FirstOrDefault(j => j.CardId == card.Id);
            if (step == null || step.Status is "Skipped" or "Cancelled") { nodes[card.Id] = []; continue; }
            nodes[card.Id] = [step.JobId];
            labels[step.JobId] = path;
            if (!step.Deferred) continue;
            var hold = run.WaitState == "Waiting" && run.DependsOnWorkflows?.Length > 0 ||
                run.Definition.Unattended?.Limits != null || card.Generation != null;
            if (hold) Partial = true;
            synthetic.Add(step.JobId);
            jobs.Add(new JobState { JobId = step.JobId, Draft = draft with { DependsOn = after },
                CreatedBy = current.Identity?.NodeId ?? Guid.Empty,
                CreatedTimestamp = HybridTimestamp.Pack(run.CreatedAt.ToUnixTimeMilliseconds(), card.Id),
                Status = JobStatus.Blocked, OnHold = hold });
        }
        return nodes.Values.SelectMany(ids => ids).Distinct().ToArray();
    }

    public void Prepare(DateTimeOffset now, DateTimeOffset until, List<JobState> jobs)
    {
        var ids = jobs.Select(j => j.JobId).ToHashSet();
        Guid[] Previous(Guid? id)
        {
            if (id == null) return [];
            if (ids.Contains(id.Value)) return [id.Value];
            if (runs.Get(id.Value) is not { HasPendingWork: true } run) return [];
            var previous = WorkflowStore.Members(run, runs.Get).Select(j => j.JobId).Where(ids.Contains).ToArray();
            if (previous.Length > 0 && run.Status != "Paused") return previous;
            Partial = true;
            return [id.Value]; // An unresolved pause has no predicted completion.
        }

        foreach (var summary in runs.Recent(active: true).Where(r => r.HasPendingWork))
        {
            if (runs.Get(summary.Id) is not { } run) continue;
            foreach (var member in WorkflowStore.Members(run, runs.Get)) labels[member.JobId] = summary.Title;
            try
            {
                var extra = new List<JobState>();
                Deferred(run, extra, summary.Title, []);
                foreach (var job in extra)
                    if (ids.Add(job.JobId)) jobs.Add(job);
            }
            catch (WorkflowException) { Partial = true; }
        }

        foreach (var pending in schedules.Due(until, 513))
        {
            if (ticks.Count == 512) { Partial = true; break; }
            var request = pending.Request;
            var at = new DateTimeOffset(pending.Deadline, TimeSpan.Zero);
            ticks.Enqueue(new(pending.Id, request.Next, request.Definition == null ? null : request.Resolve,
                request.Definition != null ? null : request.JobTemplate == null ? request.Draft : request.ResolveJob,
                Previous(pending.LastId)), (at < now ? now : at, pending.Id));
        }
        foreach (var loop in loops.Active(until))
        {
            if (runs.Get(loop.Id) is not { } original) { Partial = true; continue; }
            ticks.Enqueue(new(loop.Id, at => loop.Advance(at).NextAt, () => WorkflowService.RepeatDefinition(original),
                null, Previous(loop.LastRunId)), (loop.NextAt < now ? now : loop.NextAt, loop.Id));
        }
    }

    public List<JobState> Release(DateTimeOffset at, DateTimeOffset until, Dictionary<Guid, DateTimeOffset> ends)
    {
        var added = new List<JobState>();
        while (Next is { } tick && tick <= at)
        {
            if (++visited > 10000 || synthetic.Count >= 4096) { Partial = true; ticks.Clear(); break; }
            var series = ticks.Dequeue();
            var previous = series.Previous;
            try
            {
                if (previous.All(id => ends.TryGetValue(id, out var end) && end <= at))
                {
                    var batch = new List<JobState>();
                    Guid Create(JobDraft draft, string label, Guid[] after, bool hold)
                    {
                        var key = $"{series.Id:N}/{tick.UtcTicks}/{batch.Count}";
                        var id = new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)).AsSpan(0,16));
                        labels[id] = label;
                        synthetic.Add(id);
                        batch.Add(new JobState { JobId = id, Status = JobStatus.Queued, NotBefore = tick, OnHold = hold,
                            CreatedBy = current.Identity?.NodeId ?? Guid.Empty,
                            CreatedTimestamp = HybridTimestamp.Pack(tick.ToUnixTimeMilliseconds(), batch.Count),
                            Draft = draft with { DependsOn = after } });
                        return id;
                    }
                    Guid[] Expand(WorkflowDefinition graph, string label, Guid[] incoming)
                    {
                        var nodes = new Dictionary<int, Guid[]>();
                        var limits = graph.Unattended?.Limits;
                        foreach (var (card, draft) in graph.Plan())
                        {
                            var after = card.After.Length == 0 ? incoming : card.After.SelectMany(id => nodes[id]).Distinct().ToArray();
                            if (card.Workflow is { } nested)
                            {
                                var child = WorkflowParameters.Resolve(nested, card.WorkflowValues)
                                    .Effective(graph.LocalOnly, graph.RequiredAgent, graph.Unattended, graph.ModelTier, graph.ExternalOnly, graph.TargetComputer);
                                nodes[card.Id] = Expand(child, label + " / " + card.Title, after);
                                continue;
                            }
                            var hold = draft == null || card.Generation != null || limits != null;
                            if (hold) Partial = true;
                            nodes[card.Id] = [Create(draft ?? new JobDraft { Title = card.Title }, label, after, hold)];
                        }
                        return nodes.Values.SelectMany(ids => ids).ToArray();
                    }
                    if (series.Graph?.Invoke() is { } graph) Expand(graph, graph.Title, []);
                    else Create(series.Job!(), "Scheduled", [], false);
                    previous = batch.Select(j => j.JobId).ToArray();
                    added.AddRange(batch);
                }
                if (series.Next(at) is { } next && next > at && next < until)
                    ticks.Enqueue(series with { Previous = previous }, (next, series.Id));
            }
            catch (WorkflowException) { Partial = true; }
        }
        return added;
    }
}
