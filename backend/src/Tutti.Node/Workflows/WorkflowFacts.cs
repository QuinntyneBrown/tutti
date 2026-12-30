using System.Globalization;
using System.Text.Json;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

/// <summary>
/// What the lists say about each run besides its status (L2-294). It is worked out from the ledger as the list is read,
/// so it is also there for runs from before.
/// </summary>
public sealed class WorkflowFacts(NodeDatabase database, WorkflowStore store, WorkflowTemplates templates, LedgerStore jobs, WorkflowChaining chaining, TimeProvider time)
{
    public IReadOnlyList<WorkflowSummary> Recent()
    {
        var runs = store.Recent();
        var ends = Ends(runs);
        return [.. runs.Select(run =>
        {
            var (ended, at, template, dismissed, cancelling) = ends.GetValueOrDefault(run.Id);
            var (step, cause, failed) = run.Status == "Blocked" && store.Get(run.Id) is { } blocked
                ? (chaining.BlockedSummary(blocked) is var (s, c) ? (s, c, (DateTimeOffset?)null) : default)
                : run.Status is "Failed" or "Paused" or "Needs review" && store.Get(run.Id) is { } full
                    ? Because(full, run.Status) ?? default : default;
            return run with { Ended = ended, Cancelling = cancelling, EndedAt = run.HasPendingWork ? null : at, Step = step, Cause = cause, TemplateId = template,
                Dismissed = run.Status == "Failed" && dismissed is { } when && !(failed > when) };
        })];
    }

    /// <summary>Puts the failure of a run aside, so that it no longer asks for the owner (L2-295 AC3).</summary>
    public bool Dismiss(Guid run)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE workflow_runs SET dismissed_at = $now WHERE id = $id;";
        cmd.Parameters.AddWithValue("$now", time.GetUtcNow().ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$id", run.ToString());
        return cmd.ExecuteNonQuery() == 1;
    }

    public IReadOnlyList<WorkflowTemplateSummary> Templates()
    {
        var last = new Dictionary<Guid, Guid>();
        using (var connection = database.Open())
        using (var cmd = connection.CreateCommand())
        {
            // SQLite takes the other columns from the row with the maximum.
            cmd.CommandText = "SELECT template_id, id, MAX(created_at) FROM workflow_runs WHERE template_id IS NOT NULL GROUP BY template_id;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) last[Guid.Parse(reader.GetString(0))] = Guid.Parse(reader.GetString(1));
        }
        return [.. templates.List().Select(t => last.TryGetValue(t.Id, out var id) && store.Get(id) is { } run
            ? t with { LastRun = new(run.Id, run.CreatedAt, run.Status) } : t)];
    }

    /// <summary>How many jobs of each run ended and when the last one did, without reading their drafts and results.</summary>
    private Dictionary<Guid, (int Ended, DateTimeOffset? At, Guid? Template, DateTimeOffset? Dismissed, int Cancelling)> Ends(IReadOnlyList<WorkflowSummary> runs)
    {
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            WITH RECURSIVE tree(root, id) AS (
                SELECT value, value FROM json_each($ids)
                UNION SELECT t.root, s.child_run_id FROM tree t JOIN workflow_subruns s ON s.run_id = t.id WHERE s.deferred = 0
            ), members(root, job_id) AS (
                SELECT t.root, json_extract(l.value, '$.jobId') FROM tree t JOIN workflow_runs r ON r.id = t.id, json_each(r.jobs) l
                UNION SELECT t.root, json_extract(l.value, '$.jobId') FROM tree t JOIN workflow_generators g ON g.run_id = t.id, json_each(g.tasks) l
            ), ends AS (
                SELECT m.root, COUNT(*) FILTER (WHERE j.status IN ('Succeeded', 'Failed', 'Cancelled')) AS ended,
                    MAX(json_extract(j.state, '$.completedAt')) AS at,
                    COUNT(*) FILTER (WHERE j.status = 'Running' AND json_extract(j.state, '$.cancelRequested') = 1) AS cancelling
                FROM members m JOIN jobs j ON j.job_id = m.job_id GROUP BY m.root
            )
            SELECT r.id, COALESCE(e.ended, 0), e.at, r.template_id, r.dismissed_at, COALESCE(e.cancelling, 0)
            FROM json_each($ids) i JOIN workflow_runs r ON r.id = i.value LEFT JOIN ends e ON e.root = r.id;
            """;
        cmd.Parameters.AddWithValue("$ids", JsonSerializer.Serialize(runs.Select(r => r.Id)));
        using var reader = cmd.ExecuteReader();
        var found = new Dictionary<Guid, (int, DateTimeOffset?, Guid?, DateTimeOffset?, int)>();
        while (reader.Read())
            found[Guid.Parse(reader.GetString(0))] = (reader.GetInt32(1),
                reader.IsDBNull(2) ? null : DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
                reader.IsDBNull(3) ? null : Guid.Parse(reader.GetString(3)),
                reader.IsDBNull(4) ? null : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(4)), reader.GetInt32(5));
        return found;
    }

    /// <summary>The first step that gives the run its status. One that the run went on without has another status.</summary>
    private (string Step, string? Cause, DateTimeOffset? At)? Because(WorkflowRun run, string status)
    {
        string Title(int card) => run.Definition.Cards.First(c => c.Id == card).Title is { Length: > 0 } title ? title : $"Step {card}";
        (string, string?, DateTimeOffset?)? Job(Guid id) => jobs.GetJob(id) is { } job ? (job.Draft.Title, FailureCauses.Of(job), job.CompletedAt) : null;
        if (run.Pauses?.FirstOrDefault(p => p.Status == status) is { } pause) return (Title(pause.CardId), null, null);
        if (run.Jobs.FirstOrDefault(j => j.Status == status) is { } step) return Job(step.JobId) ?? (Title(step.CardId), null, null);
        foreach (var batch in run.TaskLists ?? [])
        {
            if (!batch.Outcomes().Any(o => WorkflowStore.StatusOf([o]) == status)) continue;
            return batch.Jobs.FirstOrDefault(t => t.Status == status)?.JobId is { } task && Job(task) is { } named ? named
                : (Title(run.Jobs.First(j => j.JobId == batch.ParentId).CardId), null, null);
        }
        if (run.SubRuns?.FirstOrDefault(s => s.Status == status) is not { } sub) return null;
        return !sub.Deferred && store.Get(sub.RunId) is { } child && Because(child, status) is { } inner ? inner : (Title(sub.CardId), null, null);
    }
}
