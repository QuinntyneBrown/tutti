using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Node.Workflows;

/// <summary>Resolves a workflow in dependency order. Only released agent jobs enter the mesh (L2-257, L2-261).</summary>
internal static class WorkflowProgress
{
    public static WorkflowRun Initial(Guid id, WorkflowDefinition definition, DateTimeOffset now,
        IReadOnlyList<WorkflowStep> plan, WorkflowSchedule? schedule = null, WorkflowDefinition? source = null,
        Guid? parentRunId = null, int? parentCardId = null)
    {
        var selected = definition.Cards.Select(c => c.Id).ToHashSet();
        var jobs = plan.Where(s => s.Draft is not null && selected.Contains(s.Card.Id))
            .Select(s => new WorkflowJob(s.Card.Id, Guid.NewGuid(), "Blocked", Deferred: true)).ToArray();
        var pauses = definition.Cards.Where(c => c.Kind == "pause")
            .Select(c => new WorkflowPause(c.Id, "Blocked", c.EmailWhenPaused == true ? "Pending" : "Off")).ToArray();
        var subRuns = definition.Cards.Where(c => c.Kind == "workflow")
            .Select(c => new WorkflowSubRun(c.Id, Guid.NewGuid(), "Blocked", Deferred: true, Title: c.Title)).ToArray();
        return new WorkflowRun(id, definition, now, jobs, schedule, Source: source,
            Pauses: pauses.Length == 0 ? null : pauses,
            SubRuns: subRuns.Length == 0 ? null : subRuns,
            ParentRunId: parentRunId, ParentCardId: parentCardId);
    }

    public static (WorkflowRun Run, List<JobCreated> Events, List<WorkflowRun> CreatedRuns) Advance(WorkflowRun run,
        IReadOnlyList<WorkflowStep> plan, WorkflowRun? original, DateTimeOffset now, Func<Guid, Guid[]> terminalJobs,
        int? continued = null, Guid[]? incoming = null)
    {
        // A repeated branch can also depend on work outside it. Resolve that work against the first run.
        var jobs = (original?.Jobs ?? []).ToDictionary(j => j.CardId);
        var pauses = (original?.Pauses ?? []).ToDictionary(p => p.CardId);
        var subRuns = (original?.SubRuns ?? []).ToDictionary(s => s.CardId);
        foreach (var job in run.Jobs) jobs[job.CardId] = job;
        foreach (var pause in run.Pauses ?? []) pauses[pause.CardId] = pause;
        foreach (var sub in run.SubRuns ?? []) subRuns[sub.CardId] = sub;

        var events = new List<JobCreated>();
        var createdRuns = new List<WorkflowRun>();
        var predecessors = new Dictionary<int, Guid[]>();
        var rootPredecessors = incoming ?? [];

        foreach (var (card, draft) in plan)
        {
            // Carry earlier agent results across manual and nested steps, including diamonds.
            var after = (card.After.Length == 0
                    ? rootPredecessors
                    : card.After.SelectMany(id => predecessors[id]))
                .Distinct()
                .Take(JobDraftParser.MaxDependencies)
                .ToArray();

            if (card.Kind == "pause")
            {
                predecessors[card.Id] = after;
                var pause = pauses[card.Id];
                if (card.Id == continued)
                    pauses[card.Id] = pause with { Status = "Continued" };
                else if (pause.Status == "Blocked")
                {
                    var status = card.After.Any(Failed) ? "Cancelled" :
                        card.After.All(Succeeded) ? "Paused" : "Blocked";
                    pauses[card.Id] = pause with { Status = status };
                }
                continue;
            }

            if (card.Kind == "workflow")
            {
                var sub = subRuns[card.Id];
                if (!sub.Deferred)
                {
                    if (sub.Status == "Succeeded")
                    {
                        var childLeaves = terminalJobs(sub.RunId);
                        predecessors[card.Id] = childLeaves.Length > 0 ? childLeaves : after;
                    }
                    else
                    {
                        predecessors[card.Id] = [];
                    }
                    continue;
                }
                if (sub.Status == "Cancelled")
                {
                    predecessors[card.Id] = [];
                    continue;
                }
                if (card.After.Any(Failed))
                {
                    subRuns[card.Id] = sub with { Status = "Cancelled" };
                    predecessors[card.Id] = [];
                    continue;
                }
                if (!card.After.All(Succeeded))
                {
                    predecessors[card.Id] = [];
                    continue;
                }

                var childDef = card.Workflow!.Effective(run.Definition.LocalOnly, run.Definition.RequiredAgent, run.Definition.Unattended);
                var childPlan = childDef.Plan();
                var childInitial = Initial(sub.RunId, childDef, now, childPlan,
                    parentRunId: run.Id, parentCardId: card.Id);
                var (childUpdated, childEvents, childCreated) = Advance(childInitial, childPlan, null, now,
                    terminalJobs, incoming: after);
                createdRuns.Add(childUpdated);
                createdRuns.AddRange(childCreated);
                events.AddRange(childEvents);
                subRuns[card.Id] = sub with
                {
                    Deferred = false,
                    Status = childUpdated.Status,
                    Title = childDef.Title,
                    Count = childUpdated.Count,
                };
                predecessors[card.Id] = [];
                continue;
            }

            var job = jobs[card.Id];
            predecessors[card.Id] = [job.JobId];
            if (!job.Deferred || job.Status == "Cancelled") continue;
            if (card.After.Any(Failed))
            {
                jobs[card.Id] = job with { Status = "Cancelled" };
                continue;
            }
            if (card.After.Any(Held)) continue;

            // Root jobs inside a child workflow depend on already-succeeded parent jobs, so they start Queued if all are done.
            var initialStatus = card.After.Length == 0 ? "Queued" : "Blocked";
            jobs[card.Id] = job with { Deferred = false, Status = initialStatus };
            events.Add(new JobCreated
            {
                JobId = job.JobId,
                Draft = draft! with { DependsOn = after, DedupKey = $"workflow:{job.JobId:N}" },
            });
        }

        return (run with
        {
            Jobs = run.Jobs.Select(j => jobs[j.CardId]).ToArray(),
            Pauses = run.Pauses?.Select(p => pauses[p.CardId]).ToArray(),
            SubRuns = run.SubRuns?.Select(s => subRuns[s.CardId]).ToArray(),
        }, events, createdRuns);

        string Status(int id) =>
            jobs.TryGetValue(id, out var job) ? job.Status :
            pauses.TryGetValue(id, out var pause) ? pause.Status : subRuns[id].Status;
        bool Failed(int id) => Status(id) is "Failed" or "Cancelled";
        bool Succeeded(int id) =>
            jobs.TryGetValue(id, out var job) ? job.Status == "Succeeded" :
            pauses.TryGetValue(id, out var pause) ? pause.Status == "Continued" :
            !subRuns[id].Deferred && subRuns[id].Status == "Succeeded";
        bool Held(int id) =>
            jobs.TryGetValue(id, out var job) ? job.Deferred :
            pauses.TryGetValue(id, out var pause) ? pause.Status != "Continued" :
            subRuns[id].Deferred || subRuns[id].Status != "Succeeded";
    }
}
