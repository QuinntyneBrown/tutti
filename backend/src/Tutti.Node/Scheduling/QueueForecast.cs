using System.Text.Json;
using Tutti.Node.Api;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Node.Scheduling;

public sealed record Projection(Guid JobId, string Title, Guid Node, string Computer, int Slot,
    DateTimeOffset Start, DateTimeOffset End, string Status, DurationEstimate Estimate);
public sealed record Blocker(Guid JobId, string Title, string Reason);
public sealed record ForecastComputer(Guid Id, string Name, int Slots, int Free, string Reason);
public sealed record Forecast(DateTimeOffset Now, DateTimeOffset Until, ForecastComputer[] Computers,
    List<Projection> Attempts, List<Blocker> Blocked, int Deferred, bool Incomplete);

public sealed class QueueForecast(NodeDatabase database, LedgerStore ledger, FactoryDiagnostics diagnostics,
    DurationEstimator durations, TimeProvider time)
{
    public Forecast Read(int minutes, CancellationToken token)
    {
        var now = time.GetUtcNow();
        var jobs = new List<JobState>();
        using (var db = database.Open())
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = """
                SELECT state FROM jobs WHERE status IN ('Running','Queued','Blocked')
                ORDER BY created_hlc,job_id
                """;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                token.ThrowIfCancellationRequested();
                jobs.Add(JsonSerializer.Deserialize<JobState>(reader.GetString(0), LedgerJson.Options)!);
            }
        }
        return Simulate(now, now.AddMinutes(minutes), diagnostics.Computers(), jobs, token);
    }

    private sealed class Lane(WorkerView worker, int number, DateTimeOffset at)
    {
        public WorkerView Worker => worker;
        public int Number => number;
        public DateTimeOffset FreeAt = at;
    }

    public Forecast Simulate(DateTimeOffset now, DateTimeOffset until, WorkerView[] workers,
        IReadOnlyList<JobState> jobs, CancellationToken token = default)
    {
        var computers = workers.Select(c => new ForecastComputer(c.Id, c.Name, c.Slots, c.Free, c.Reason())).ToArray();
        var plan = new Forecast(now, until, computers, [], [], 0, false);
        var lanes = new List<Lane>();
        var ends = new Dictionary<Guid, DateTimeOffset>();
        var active = jobs.ToDictionary(j => j.JobId);
        var partial = false;
        void Place(JobState job, Lane lane, DateTimeOffset at, bool running)
        {
            var elapsed = running && job.StartedAt is { } start ? Math.Max(0, (at - start).TotalSeconds) : 0;
            var estimate = durations.Estimate(job.Draft, lane.Worker.Id, elapsed);
            // Never free a still-running, overdue job at the snapshot instant.
            var overrun = estimate.RemainingSeconds <= 0;
            var end = at.AddSeconds(overrun ? Math.Max(60, estimate.Seconds / 4) : estimate.RemainingSeconds);
            lane.FreeAt = ends[job.JobId] = end;
            plan.Attempts.Add(new(job.JobId, job.Draft.Title, lane.Worker.Id, lane.Worker.Name, lane.Number,
                at, end, overrun ? "Over estimate" : running ? "Running" : "Estimated", estimate));
        }

        foreach (var c in workers.Where(c => c.Reason() is "ready" or "busy").OrderBy(c => c.Id))
        {
            var running = jobs.Where(j => j.Status == JobStatus.Running && j.Node == c.Id).OrderBy(j => j.JobId).ToList();
            for (int i = 0; i < c.Slots; i++)
            {
                var lane = new Lane(c, i + 1, now);
                if (i < running.Count) Place(running[i], lane, now, true);
                else if (i < c.Slots - c.Free)
                {
                    partial = true; // Claimed elsewhere, with no matching ledger record yet.
                    lane.FreeAt = until;
                }
                lanes.Add(lane);
            }
        }
        foreach (var j in jobs.Where(j => j.Status == JobStatus.Running && !ends.ContainsKey(j.JobId)))
            plan.Blocked.Add(new(j.JobId, j.Draft.Title, "Running on an unavailable computer"));

        var pending = new List<(JobState Job, HashSet<Guid> Machines, Guid[] After)>();
        foreach (var j in jobs.Where(j => j.Status != JobStatus.Running)
                     .OrderByDescending(j => j.Draft.Priority).ThenBy(j => j.CreatedTimestamp).ThenBy(j => j.JobId))
        {
            var machines = workers.Where(c => c.Reason(j.Draft) is "ready" or "busy").Select(c => c.Id).ToHashSet();
            var after = j.Draft.DependsOn.Where(active.ContainsKey).ToArray();
            string? reason = j.OnHold ? "Workflow on hold" :
                j.Draft.DependsOnWorkflows is { Count: > 0 } && !j.WorkflowDependenciesMet ? "Waiting for workflow" :
                j.Draft.DependencyTrigger == DependencyTrigger.Failure && after.Length > 0 ? "Requires upstream failure" :
                j.Draft.DependsOn.Except(after).Any(id => !Satisfied(ledger.GetJob(id), j.Draft.DependencyTrigger)) ? "Unresolved prerequisite" :
                machines.Count == 0 ? "No eligible worker · " + string.Join(", ", workers.Select(c => c.Reason(j.Draft)).Distinct()) : null;
            if (reason != null) plan.Blocked.Add(new(j.JobId, j.Draft.Title, reason));
            else pending.Add((j, machines, after));
        }

        // Advance only at a release or a not-before time. An assignment never reserves
        // an idle slot for a future high-priority job when other work can start now.
        var cursor = now;
        while (pending.Count > 0 && cursor < until)
        {
            token.ThrowIfCancellationRequested();
            var next = until;
            foreach (var lane in lanes)
            {
                if (lane.FreeAt <= cursor)
                {
                    for (var i = 0; i < pending.Count; i++)
                    {
                        var (job, machines, after) = pending[i];
                        if (!machines.Contains(lane.Worker.Id) || after.Any(id => !ends.TryGetValue(id, out var end) || end > cursor)) continue;
                        if (job.NotBefore is { } due && due > cursor)
                        {
                            if (due < next) next = due;
                            continue;
                        }
                        Place(job, lane, cursor, false);
                        pending.RemoveAt(i);
                        break;
                    }
                }
                if (lane.FreeAt > cursor && lane.FreeAt < next) next = lane.FreeAt;
            }
            cursor = next;
        }
        foreach (var item in pending.Where(item => item.After.Any(id => plan.Blocked.Any(b => b.JobId == id))))
            plan.Blocked.Add(new(item.Job.JobId, item.Job.Draft.Title, "Blocked prerequisite"));
        return plan with { Deferred = jobs.Count - plan.Attempts.Count - plan.Blocked.Count, Incomplete = partial };
    }

    private static bool Satisfied(JobState? job, DependencyTrigger? trigger) => job?.Status switch
    {
        JobStatus.Succeeded => trigger != DependencyTrigger.Failure,
        JobStatus.Failed => trigger is DependencyTrigger.Failure or DependencyTrigger.Either,
        _ => false
    };
}
