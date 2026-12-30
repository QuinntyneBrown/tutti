namespace Tutti.Node.Ledger;

internal sealed record GanttAttempt(Guid JobId, string Title, Guid Node, DateTimeOffset Start, DateTimeOffset? End, string Status);

public sealed partial class LedgerStore
{
    // Replay accepted transitions so stale claims and another worker's completion cannot fabricate intervals.
    internal (List<GanttAttempt> Attempts, bool Incomplete) GanttHistory(
        DateTimeOffset from, DateTimeOffset to, DateTimeOffset now, CancellationToken cancellation)
    {
        var attempts = new List<GanttAttempt>();
        var incomplete = false;
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred: true);
        using var cmd = Command(db, tx, """
            SELECT job_id FROM jobs
            WHERE (created_hlc >> 16) <= $to
              AND (status = 'Running' OR (updated_hlc >> 16) >= $from)
              AND EXISTS (SELECT 1 FROM ledger_events e WHERE e.job_id = jobs.job_id
                          AND e.type IN ('JobStarted', 'JobSnapshot'))
            ORDER BY created_hlc, job_id;
            """, ("$from", from.ToUnixTimeMilliseconds()), ("$to", to.ToUnixTimeMilliseconds()));
        using var rows = cmd.ExecuteReader();
        while (rows.Read())
        {
            cancellation.ThrowIfCancellationRequested();
            var events = ReadEvents(db, tx, Guid.Parse(rows.GetString(0)));
            var job = JobReducer.Reduce(events, blocked => DependencyOutcome.Of(blocked, id => ReadState(db, tx, id)),
                (run, after) => Add(run, HybridTimestamp.ToDateTime(after.UpdatedTimestamp),
                    after.Status == JobStatus.Queued ? "Requeued" : after.Status.ToString()));
            if (job is null) continue;
            if (events.Any(e => e is JobSnapshot))
            {
                incomplete = true;
                Add(job, job.CompletedAt, job.Status.ToString());
            }
            else if (job.Status == JobStatus.Running) Add(job, null, "Running");
        }
        return (attempts, incomplete);

        void Add(JobState run, DateTimeOffset? end, string status)
        {
            if (run.StartedAt is { } start && run.Node is { } node && start < to && (end ?? now) > from)
                attempts.Add(new(run.JobId, run.Draft.Title, node, start, end, status));
        }
    }
}
