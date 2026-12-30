using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

/// <summary>
/// What one run did between the owner's interventions (L2-269). <see cref="WaitingMs"/> is the elapsed time with no
/// agent running. <see cref="JobsPerIntervention"/> is null when nobody intervened. <see cref="Estimated"/>: the run
/// started before interventions were recorded, so its count is only what the ledger still shows.
/// </summary>
// @remove-when pre-intervention historical workflow runs (scored = 0) are retired.
public sealed record RunScore(Guid RunId, string Title, DateTimeOffset StartedAt, bool Finished, int JobsCompleted, long ElapsedMs, long AgentMs,
    long WaitingMs, int Interventions, double? JobsPerIntervention, int DrawnPauses, IReadOnlyDictionary<string, int> Causes, bool Estimated)
{
    /// <summary>How long this computer slept during the run (L2-280).</summary>
    public long SleptMs { get; init; }
}

/// <summary>The same figures over every run started in a period on this computer (L2-269 AC4).</summary>
public sealed record PeriodScore(int Days, DateTimeOffset From, DateTimeOffset To, int JobsCompleted, long ElapsedMs, long AgentMs, long WaitingMs,
    int Interventions, double? JobsPerIntervention, int DrawnPauses, IReadOnlyDictionary<string, int> Causes, int EstimatedRuns, IReadOnlyList<RunScore> Runs)
{
    public long SleptMs { get; init; }
}

/// <summary>Works the scores out from the ledger and the recorded interventions; it stores nothing of its own.</summary>
public sealed class WorkflowScores(NodeDatabase database, WorkflowStore runs, LedgerStore jobs, TimeProvider time)
{
    public RunScore? ForRun(Guid id) => runs.Get(id) is { } run ? Score(run) : null;

    public PeriodScore Since(int days)
    {
        var to = time.GetUtcNow();
        var from = to.AddDays(-days);
        var scores = Started(from).Select(ForRun).OfType<RunScore>().Where(s => s.Finished).ToList();
        // A sign-in found by a job outside any run still needed the owner.
        var counted = scores.Sum(s => s.Interventions) + Count("run_id IS NULL AND kind <> 'drawn-pause' AND at >= $v", from.ToUnixTimeMilliseconds());
        var completed = scores.Sum(s => s.JobsCompleted);
        return new(days, from, to, completed, scores.Sum(s => s.ElapsedMs), scores.Sum(s => s.AgentMs), scores.Sum(s => s.WaitingMs), counted,
            PerIntervention(completed, counted), scores.Sum(s => s.DrawnPauses),
            scores.SelectMany(s => s.Causes).GroupBy(c => c.Key).ToDictionary(g => g.Key, g => g.Sum(c => c.Value)),
            scores.Count(s => s.Estimated), scores) { SleptMs = Slept(from.ToUnixTimeMilliseconds(), to.ToUnixTimeMilliseconds()) };
    }

    private static double? PerIntervention(int completed, int interventions) =>
        interventions == 0 ? null : Math.Round((double)completed / interventions, 1);

    private RunScore Score(WorkflowRun run)
    {
        var tree = new List<WorkflowRun>();
        void Visit(WorkflowRun r)
        {
            tree.Add(r);
            foreach (var sub in r.SubRuns ?? [])
                if (!sub.Deferred && runs.Get(sub.RunId) is { } child) Visit(child);
        }
        Visit(run);

        var members = new HashSet<Guid>();
        var causes = new Dictionary<string, int>();
        void Because(string cause) => causes[cause] = causes.GetValueOrDefault(cause) + 1;
        var completed = 0;
        var worked = new List<(long From, long To)>();
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        long? last = null;
        foreach (var r in tree)
        {
            // Steps that never became jobs, because an earlier one failed.
            foreach (var _ in r.Jobs.Where(j => j.Deferred && j.Status == "Cancelled")) Because(FailureCauses.Cancelled);
            var ids = r.Jobs.Where(j => !j.Deferred).Select(j => j.JobId)
                .Concat((r.TaskLists ?? []).SelectMany(b => b.Jobs).Select(t => t.JobId).OfType<Guid>())
                // What failed before a resume stays part of the run's history (L2-275).
                .Concat((r.Resumes ?? []).SelectMany(x => x.Steps).Select(s => s.Was));
            foreach (var job in ids.Distinct().Select(jobs.GetJob).OfType<JobState>())
            {
                members.Add(job.JobId);
                if (job.Status == JobStatus.Succeeded) completed++;
                else if (FailureCauses.Of(job) is { } cause) Because(cause);
                worked.AddRange(jobs.RunsOf(job, now));
                var end = job.CompletedAt?.ToUnixTimeMilliseconds();
                if (end is not null && (last is null || end > last)) last = end;
            }
        }
        var finished = !tree.Any(r => r.HasPendingWork);
        var started = run.CreatedAt.ToUnixTimeMilliseconds();
        var elapsed = Math.Max(0, (finished ? last ?? started : now) - started);
        var busy = Union(worked, started, started + elapsed);
        var names = string.Join(',', tree.Select(r => $"'{r.Id}'")); // GUIDs of our own runs, never text from outside
        var interventions = Count($"run_id IN ({names}) AND kind NOT IN ('drawn-pause', 'sign-in')")
            + Math.Max(Count($"run_id IN ({names}) AND kind = 'sign-in'"), SignIns(members, started));
        return new(run.Id, run.Definition.Title, run.CreatedAt, finished, completed, elapsed, worked.Sum(w => w.To - w.From), elapsed - busy,
            interventions, PerIntervention(completed, interventions), Count($"run_id IN ({names}) AND kind = 'drawn-pause'"), causes,
            Convert.ToInt64(Scalar($"SELECT scored FROM workflow_runs WHERE id = '{run.Id}';")) == 0)
        {
            SleptMs = Slept(started, started + elapsed),
        };
    }

    /// <summary>
    /// How often an agent was signed in again after a job of the run found it signed out. The ledger tells this also for
    /// other computers and after a restart; what <see cref="Interventions"/> recorded is only what this computer saw (L2-284).
    /// </summary>
    private int SignIns(HashSet<Guid> members, long since)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT job_id, type, json_extract(body, '$.node') || ' ' || json_extract(body, '$.run.agent'), hlc,
              (SELECT MAX(s.hlc) FROM ledger_events s WHERE s.job_id = e.job_id AND s.type = 'JobStarted' AND s.hlc < e.hlc) FROM ledger_events e
            WHERE json_extract(body, '$.run.agent') IS NOT NULL AND hlc >= $since
              AND (type = 'JobRequeued' AND json_extract(body, '$.reason') = 'sign-in' OR type = 'JobCompleted' AND json_extract(body, '$.outcome') = 'succeeded')
            ORDER BY hlc;
            """;
        cmd.Parameters.AddWithValue("$since", HybridTimestamp.Pack(since, 0));
        using var reader = cmd.ExecuteReader();
        // By computer and agent: whether this run was the first to find out, and when an agent was refused last.
        var signedOut = new Dictionary<string, (bool Ours, long At)>();
        var count = 0;
        while (reader.Read())
        {
            var who = reader.GetString(2);
            if (reader.GetString(1) == nameof(JobRequeued))
                signedOut[who] = (signedOut.TryGetValue(who, out var known) ? known.Ours : members.Contains(Guid.Parse(reader.GetString(0))), reader.GetInt64(3));
            // An agent that was already at work can finish while the sign-in is gone.
            else if (signedOut.TryGetValue(who, out var refused) && !reader.IsDBNull(4) && reader.GetInt64(4) > refused.At)
            {
                signedOut.Remove(who);
                if (refused.Ours) count++;
            }
        }
        return count;
    }

    /// <summary>How much of the window this computer slept through.</summary>
    internal long Slept(long from, long to) => Convert.ToInt64(Scalar($"""
        SELECT COALESCE(SUM(MIN(ended, {to}) - MAX(started, {from})), 0) FROM sleep_gaps WHERE ended > {from} AND started < {to};
        """));

    /// <summary>The time covered by at least one interval, inside the window.</summary>
    private static long Union(List<(long From, long To)> intervals, long from, long to)
    {
        long total = 0, reach = from;
        foreach (var (start, end) in intervals.OrderBy(i => i.From))
        {
            var (a, b) = (Math.Max(start, reach), Math.Min(end, to));
            if (b <= a) continue;
            total += b - a;
            reach = b;
        }
        return total;
    }

    private List<Guid> Started(DateTimeOffset from)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id FROM workflow_runs WHERE parent_run_id IS NULL AND created_at >= $from ORDER BY created_at DESC;";
        cmd.Parameters.AddWithValue("$from", from.ToUnixTimeMilliseconds());
        using var reader = cmd.ExecuteReader();
        var ids = new List<Guid>();
        while (reader.Read()) ids.Add(Guid.Parse(reader.GetString(0)));
        return ids;
    }

    private int Count(string where, long? value = null)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM workflow_interventions WHERE {where};";
        if (value is { } v) cmd.Parameters.AddWithValue("$v", v);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private object? Scalar(string sql)
    {
        using var connection = database.Open();
        return NodeDatabase.Scalar(connection, sql);
    }
}
