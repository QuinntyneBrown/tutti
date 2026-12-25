using System.Text.Json;
using System.Text.Json.Serialization;
using Tutti.Node.Agents;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

/// <summary>
/// What a run has used so far (L2-282). <see cref="UsageUsd"/> is null when no agent reported any. <see cref="Unreported"/>
/// names the agents that ran and didn't. <see cref="Near"/> and <see cref="Reached"/> name limits: <c>elapsed</c>,
/// <c>agent</c>, <c>attempts</c> and <c>usage</c>.
/// </summary>
public sealed record BudgetState(LimitPolicy? Limits, long ElapsedMs, long AgentMs, int Attempts, decimal? UsageUsd, string[] Unreported,
    string[] Near, string[] Reached, int Held);

/// <summary>Adds up what runs use and holds their remaining jobs while a limit is reached.</summary>
public sealed class WorkflowBudgets(NodeDatabase database, WorkflowStore store, WorkflowScores scores, LedgerStore jobs, LocalLedger ledger)
{
    private const decimal Warning = 0.8m;

    internal WorkflowRun? Outermost(Guid id)
    {
        var run = store.Get(id);
        for (var depth = 0; depth <= WorkflowDefinition.MaxDepth && run?.ParentRunId is { } parent && store.Get(parent) is { } outer; depth++) run = outer;
        return run;
    }

    internal IEnumerable<WorkflowRun> Tree(WorkflowRun run) =>
        (run.SubRuns ?? []).Where(s => !s.Deferred).Select(s => store.Get(s.RunId)).OfType<WorkflowRun>().SelectMany(Tree).Prepend(run);

    public BudgetState? Of(Guid id) => Outermost(id) is { } run ? Of(run) : null;

    internal BudgetState Of(WorkflowRun run)
    {
        var tree = Tree(run).ToList();
        var score = scores.ForRun(run.Id)!;
        var (attempts, usage, unreported) = Used(tree);
        var limits = run.Definition.Unattended?.Limits;
        var parts = new (string Name, decimal? Used, decimal? Limit)[]
        {
            ("elapsed", score.ElapsedMs / 3_600_000m, limits?.ElapsedHours),
            ("agent", score.AgentMs / 3_600_000m, limits?.AgentHours),
            ("attempts", attempts, limits?.Attempts),
            ("usage", usage, limits?.UsageUsd),
        };
        return new(limits, score.ElapsedMs, score.AgentMs, attempts, usage, unreported,
            [.. parts.Where(p => p.Used >= p.Limit * Warning && p.Used < p.Limit).Select(p => p.Name)],
            [.. parts.Where(p => p.Used >= p.Limit).Select(p => p.Name)],
            Active(tree).Count(j => j.OnHold) + tree.Sum(r => r.Jobs.Count(j => j is { Deferred: true, Status: "Blocked" })
                + (r.SubRuns ?? []).Count(s => s is { Deferred: true, Status: "Blocked" })));
    }

    /// <summary>Every job the run ever had: replaced ones used something too.</summary>
    private static IEnumerable<Guid> All(List<WorkflowRun> tree) => tree.SelectMany(r => r.JobIds
        .Concat((r.Resumes ?? []).SelectMany(x => x.Steps).Select(s => s.Was))).Distinct();

    private List<JobState> Active(List<WorkflowRun> tree) => [.. All(tree).Select(jobs.GetJob).OfType<JobState>().Where(j => j.Status.IsActive())];

    /// <summary>Counts each attempt when it starts, and adds what its agent reported when it ends or, while it runs, so far.</summary>
    private (int Attempts, decimal? Usage, string[] Unreported) Used(List<WorkflowRun> tree)
    {
        var attempts = 0;
        decimal? usage = null;
        var unreported = new SortedSet<string>(StringComparer.Ordinal);
        void Add(AgentRun? run)
        {
            if (run?.CostUsd is { } cost) usage = (usage ?? 0) + cost;
            else if (run is not null) unreported.Add(run.Agent);
        }
        var ids = All(tree).ToList();
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT type, json_extract(body, CASE type WHEN 'JobSnapshot' THEN '$.state' ELSE '$.run' END) FROM ledger_events
            WHERE job_id IN (SELECT value FROM json_each($ids)) AND type IN ('JobStarted', 'JobCompleted', 'JobRequeued', 'JobSnapshot')
              AND json_extract(body, '$.hold') IS NULL;
            """;
        cmd.Parameters.AddWithValue("$ids", JsonSerializer.Serialize(ids));
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var type = reader.GetString(0);
            if (type == nameof(JobStarted)) attempts++;
            else if (!reader.IsDBNull(1) && type == nameof(JobSnapshot))
            {
                // An old job keeps only its result. Its earlier attempts are counted, but what they used is no longer known.
                var state = JsonSerializer.Deserialize<JobState>(reader.GetString(1), LedgerJson.Options)!;
                attempts += state.AttemptCount + (state.Status == JobStatus.Succeeded ? 1 : 0);
                Add(state.Run);
            }
            else if (!reader.IsDBNull(1)) Add(JsonSerializer.Deserialize<AgentRun>(reader.GetString(1), LedgerJson.Options));
        }
        // A running agent may report later, so silence means nothing yet.
        foreach (var job in ids.Select(jobs.GetJob).OfType<JobState>().Where(j => j is { Status: JobStatus.Running, Run.CostUsd: not null })) Add(job.Run);
        return (attempts, usage, [.. unreported]);
    }

    /// <summary>Adds holds for jobs that a run is about to create after a limit was reached, so that no computer can start them in between.</summary>
    internal IReadOnlyList<LedgerEvent> Hold(Guid run, IReadOnlyList<JobCreated> events) =>
        events.Count > 0 && Outermost(run) is { Definition.Unattended.Limits: not null } top && Of(top).Reached.Length > 0
            ? [.. events, .. events.Select(e => Holding(e.JobId, true))] : events;

    private static JobRequeued Holding(Guid job, bool hold) => new() { JobId = job, ConsumesAttempt = false, Hold = hold, Reason = hold ? "run-limit" : null };

    /// <summary>Holds what hasn't started in runs at a limit, and lets it go when the limit was raised.</summary>
    internal void Apply()
    {
        foreach (var id in Reported())
            if (store.Get(id) is { Definition.Unattended.Limits: not null } run) Apply(run);
    }

    internal void Apply(WorkflowRun run)
    {
        var hold = Of(run).Reached.Length > 0;
        var changes = Active([.. Tree(run)]).Where(j => j.Status != JobStatus.Running && j.OnHold != hold).GroupBy(j => j.Draft.LocalOnly);
        foreach (var scope in changes) ledger.RecordBatch([.. scope.Select(j => Holding(j.JobId, hold))], null);
    }

    private List<Guid> Reported()
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT id FROM workflow_runs WHERE reported = 1;";
        using var reader = cmd.ExecuteReader();
        var ids = new List<Guid>();
        while (reader.Read()) ids.Add(Guid.Parse(reader.GetString(0)));
        return ids;
    }
}
