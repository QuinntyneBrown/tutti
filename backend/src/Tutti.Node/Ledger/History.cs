using Microsoft.Data.Sqlite;
using Tutti.Node.Storage;

namespace Tutti.Node.Ledger;

public sealed partial class LedgerStore
{
    public event Action? HistoryChanged;

    private static bool IsErased(SqliteConnection db, SqliteTransaction tx, Guid id) =>
        Scalar(db, tx, "SELECT 1 FROM ledger_covered WHERE erased_job = $j LIMIT 1;", ("$j", id.ToString())) != null;

    // A late copy can carry additional sequence positions, including a compacted range.
    private static bool RememberErased(SqliteConnection db, SqliteTransaction tx, LedgerEvent e)
    {
        bool Keep(Guid origin, long from, long to)
        {
            if (from <= 0 || Covered(db, tx, origin, from)) return false;
            using var cmd = Command(db, tx, """
                INSERT OR IGNORE INTO ledger_covered(origin, from_seq, to_seq, snap_origin, snap_seq, erased_job, beat_hlc)
                SELECT $o, $f, $t, '', 0, $j, $h WHERE NOT EXISTS
                    (SELECT 1 FROM ledger_events WHERE origin = $o AND seq BETWEEN $f AND $t);
                """, ("$o", origin.ToString()), ("$f", from), ("$t", to), ("$j", e.JobId.ToString()), ("$h", e.Timestamp));
            return cmd.ExecuteNonQuery() > 0;
        }
        var added = Keep(e.Origin, e.Sequence, e.Sequence);
        if (e is JobSnapshot snapshot)
            foreach (var range in snapshot.Covers) added |= Keep(range.Origin, range.From, range.To);
        return added;
    }

    private static IEnumerable<LedgerEvent> Erased(SqliteConnection db, Guid origin, long from, long to)
    {
        using var cmd = Command(db, null, """
            SELECT from_seq, to_seq, erased_job, beat_hlc FROM ledger_covered
            WHERE origin = $o AND erased_job IS NOT NULL AND from_seq <= $t AND to_seq >= $f ORDER BY from_seq;
            """, ("$o", origin.ToString()), ("$f", from), ("$t", to));
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            for (var seq = Math.Max(from, reader.GetInt64(0)); seq <= Math.Min(to, reader.GetInt64(1)); seq++)
                yield return new ErasedSequence
                {
                    Origin = origin, Sequence = seq, JobId = Guid.Parse(reader.GetString(2)), Timestamp = reader.GetInt64(3),
                };
    }

    // Called under the same writer transaction as projection. No job content travels with a clear.
    private static void ClearHistory(SqliteConnection db, SqliteTransaction tx, Dictionary<Guid, JobState> changed, bool clearing)
    {
        if (Scalar(db, tx, "SELECT MAX(hlc) FROM ledger_events WHERE type = 'HistoryCleared';") is not long cutoff) return;
        // A new completion after the cutoff cannot be part of the old clear.
        if (!clearing && !changed.Values.Any(j => j.Status.IsTerminal() && j.UpdatedTimestamp <= cutoff)) return;
        using var select = Command(db, tx, """
            CREATE TEMP TABLE clearing(job_id TEXT PRIMARY KEY);
            WITH RECURSIVE needed(id) AS (
                SELECT job_id FROM jobs WHERE status = 'Running' OR updated_hlc > $cutoff
                    OR (status IN ('Blocked','Queued') AND job_id NOT IN
                        (SELECT erased_job FROM ledger_covered WHERE erased_job IS NOT NULL))
                UNION SELECT w.target_id FROM workflow_run_waits w JOIN workflow_runs r ON r.id = w.run_id
                    WHERE w.target_kind = 'job' AND r.wait_state = 'Waiting'
                UNION SELECT d.depends_on FROM job_dependencies d JOIN needed n ON d.job_id = n.id
            )
            INSERT INTO clearing
            SELECT job_id FROM jobs WHERE job_id NOT IN (SELECT id FROM needed)
            UNION
            -- A peer may have missed creation or completion before receiving a cleared position.
            SELECT e.job_id FROM ledger_events e JOIN ledger_covered c ON c.erased_job = e.job_id
            WHERE e.hlc <= $cutoff AND e.job_id NOT IN (SELECT id FROM needed) AND e.type <> 'HistoryCleared';
            """, ("$cutoff", cutoff));
        select.ExecuteNonQuery();
        if (Scalar(db, tx, "SELECT 1 FROM clearing LIMIT 1;") is null)
        {
            NodeDatabase.Execute(db, "DROP TABLE clearing;", tx);
            return;
        }
        foreach (var id in changed.Keys.ToArray())
            if (Scalar(db, tx, "SELECT 1 FROM clearing WHERE job_id = $j;", ("$j", id.ToString())) != null)
                changed.Remove(id);

        NodeDatabase.Execute(db, """
            DELETE FROM ledger_covered WHERE from_seq < 0 AND (beat_job IN clearing OR
                (snap_origin,snap_seq) IN (SELECT origin,seq FROM ledger_events WHERE job_id IN clearing));
            UPDATE ledger_covered SET erased_job = COALESCE(beat_job,
                (SELECT job_id FROM ledger_events WHERE origin = snap_origin AND seq = snap_seq)),
                beat_job = NULL, beat_node = NULL, beat_hlc = 1, snap_origin = '', snap_seq = 0
            WHERE beat_job IN clearing OR (snap_origin,snap_seq) IN
                (SELECT origin,seq FROM ledger_events WHERE job_id IN clearing);
            INSERT OR IGNORE INTO ledger_covered(origin,from_seq,to_seq,snap_origin,snap_seq,erased_job,beat_hlc)
                SELECT origin,seq,seq,'',0,job_id,1 FROM ledger_events WHERE seq > 0 AND job_id IN clearing;
            DELETE FROM ledger_events WHERE job_id IN clearing;
            DELETE FROM job_dependencies WHERE job_id IN clearing;
            DELETE FROM workflow_job_waits WHERE job_id IN clearing;
            DELETE FROM job_artifacts WHERE job_id IN clearing;
            DELETE FROM callbacks WHERE job_id IN clearing;
            DELETE FROM idempotency_keys WHERE job_id IN clearing;
            DELETE FROM sign_in_uses WHERE job_id IN clearing;
            DELETE FROM workflow_interventions WHERE job_id IN clearing;
            DELETE FROM jobs WHERE job_id IN clearing;
            DROP TABLE clearing;
            """, tx);
    }
}
