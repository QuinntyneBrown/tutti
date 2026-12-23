using Tutti.Node.Ledger;

namespace Tutti.Node.Workflows;

/// <summary>Resolves a workflow in dependency order. Only released agent jobs enter the mesh (L2-257).</summary>
internal static class WorkflowProgress
{
    public static (WorkflowRun Run, List<JobCreated> Events) Advance(WorkflowRun run,
        IReadOnlyList<WorkflowStep> plan, WorkflowRun? original, int? continued = null)
    {
        // A repeated branch can also depend on work outside it. Resolve that work against the first run.
        var jobs = (original?.Jobs ?? []).ToDictionary(j => j.CardId);
        var pauses = (original?.Pauses ?? []).ToDictionary(p => p.CardId);
        foreach (var job in run.Jobs) jobs[job.CardId] = job;
        foreach (var pause in run.Pauses ?? []) pauses[pause.CardId] = pause;

        var events = new List<JobCreated>();
        var predecessors = new Dictionary<int, Guid[]>();
        foreach (var (card, draft) in plan)
        {
            // Carry earlier agent results across a manual step, including diamonds and consecutive pauses.
            var after = card.After.SelectMany(id => predecessors[id]).Distinct().ToArray();
            predecessors[card.Id] = draft is null ? after : [jobs[card.Id].JobId];
            if (draft is null)
            {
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

            var job = jobs[card.Id];
            if (!job.Deferred || job.Status == "Cancelled") continue;
            if (card.After.Any(Failed))
            {
                jobs[card.Id] = job with { Status = "Cancelled" };
                continue;
            }
            if (card.After.Any(Held)) continue;

            jobs[card.Id] = job with { Deferred = false, Status = after.Length == 0 ? "Queued" : "Blocked" };
            events.Add(new JobCreated
            {
                JobId = job.JobId,
                Draft = draft with { DependsOn = after, DedupKey = $"workflow:{job.JobId:N}" },
            });
        }

        return (run with
        {
            Jobs = run.Jobs.Select(j => jobs[j.CardId]).ToArray(),
            Pauses = run.Pauses?.Select(p => pauses[p.CardId]).ToArray(),
        }, events);

        string Status(int id) => jobs.TryGetValue(id, out var job) ? job.Status : pauses[id].Status;
        bool Failed(int id) => Status(id) is "Failed" or "Cancelled";
        bool Succeeded(int id) => Status(id) is "Succeeded" or "Continued";
        bool Held(int id) => jobs.TryGetValue(id, out var job) ? job.Deferred : pauses[id].Status != "Continued";
    }
}
