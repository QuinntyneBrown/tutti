using System.Text.Json;
using Microsoft.Data.Sqlite;
using Tutti.Node.Jobs;
using Tutti.Node.Storage;

namespace Tutti.Node.Ledger;

/// <summary>
/// The durable ledger (L2-016, L2-018): every event in <c>ledger_events</c>, keyed by (origin, seq),
/// and a <c>jobs</c> read model that is recomputed from a job's events whenever one of them is added.
/// An event is committed (synchronous = FULL) before <see cref="Append"/> returns.
/// </summary>
public sealed partial class LedgerStore(NodeDatabase database)
{
    private readonly Lock _write = new();

    /// <summary>Raised after a job's stored state changed, outside the write transaction.</summary>
    public event Action<JobState>? JobChanged;

    /// <summary>Stores an event if it is new. Returns false for an event already held.</summary>
    public bool Append(LedgerEvent e) => AppendAll([e]) > 0;

    /// <summary>Stores the events that are new in one transaction and returns how many were new.</summary>
    public int AppendAll(IReadOnlyCollection<LedgerEvent> events)
    {
        List<JobState> changed;
        int added;
        lock (_write)
        {
            using var connection = database.Open();
            using var tx = connection.BeginTransaction();
            (added, changed) = Insert(connection, tx, events);
            tx.Commit();
            if (added > 0) Interlocked.Increment(ref _version);
        }
        if (events.Any(e => e is HistoryCleared or ErasedSequence)) HistoryChanged?.Invoke();
        foreach (var job in changed) JobChanged?.Invoke(job);
        return added;
    }

    /// <summary>
    /// Builds an event from the next sequence number of <paramref name="origin"/> and stores it in the same
    /// transaction, so sequences have no gaps and a restart never reuses one.
    /// </summary>
    public LedgerEvent AppendNext(Guid origin, Func<long, LedgerEvent> build) =>
        AppendBatch(origin, seq => [build(seq)], null)[0];

    // Reserve consecutive sequences and commit the owner's run record with the events (L2-090).
    // Nothing can see a partially queued graph, even if a write fails or the process stops.
    internal IReadOnlyList<LedgerEvent> AppendBatch(Guid origin, Func<long, IReadOnlyList<LedgerEvent>> build,
        Action<SqliteConnection, SqliteTransaction>? save, IReadOnlyList<LedgerEvent>? pending = null)
    {
        IReadOnlyList<LedgerEvent> events;
        List<JobState> changed;
        lock (_write)
        {
            using var connection = database.Open();
            using var tx = connection.BeginTransaction();
            // L2-260: resolve scope under the writer lock. A batch is a single launch or completion.
            bool Private(LedgerEvent e)
            {
                if (e is HistoryCleared) return false;
                if (e is JobCreated created) return created.Draft.LocalOnly;
                if (pending?.OfType<JobCreated>().FirstOrDefault(c => c.JobId == e.JobId) is { } same) return same.Draft.LocalOnly;
                var first = Scalar(connection, tx, "SELECT seq FROM ledger_events WHERE job_id = $j LIMIT 1;",
                    ("$j", e.JobId.ToString()));
                if (first is long sequence) return sequence < 0;
                // A peer can request cancellation before it receives the factory creation event.
                if (e is JobCancelRequested) return false;
                throw new InvalidOperationException("Cannot determine job scope.");
            }
            var local = pending is { Count: > 0 } && Private(pending[0]);
            if (pending != null && pending.Skip(1).Any(e => Private(e) != local))
                throw new InvalidOperationException("Cannot mix factory and local events in a batch.");

            // Public sequences increase from 1 and private ones decrease from -1. Compaction
            // replaces events with ranges. Leaving the factory preserves only the public floor.
            var seq = local ? Convert.ToInt64(Scalar(connection, tx, """
                SELECT MIN(0, COALESCE((SELECT MIN(seq) FROM ledger_events WHERE origin = $o), 0),
                            COALESCE((SELECT MIN(from_seq) FROM ledger_covered WHERE origin = $o), 0));
                """, ("$o", origin.ToString()))) - 1 :
                Convert.ToInt64(Scalar(connection, tx, """
                SELECT MAX(0, COALESCE((SELECT MAX(seq) FROM ledger_events WHERE origin = $o), 0),
                           COALESCE((SELECT seq FROM ledger_origin_floor WHERE origin = $o), 0),
                           COALESCE((SELECT MAX(to_seq) FROM ledger_covered WHERE origin = $o), 0));
                """, ("$o", origin.ToString()))) + 1;
            events = build(seq);
            save?.Invoke(connection, tx);
            var (added, projected) = Insert(connection, tx, events);
            if (added != events.Count) throw new InvalidOperationException("Ledger sequence already in use.");
            changed = projected;
            tx.Commit();
            Interlocked.Increment(ref _version);
        }
        if (events.Any(e => e is HistoryCleared or ErasedSequence)) HistoryChanged?.Invoke();
        foreach (var job in changed) JobChanged?.Invoke(job);
        return events;
    }

    public bool IsLocalOnly(Guid jobId)
    {
        using var connection = database.Open();
        return Scalar(connection, null, "SELECT 1 FROM ledger_events WHERE job_id = $j AND seq < 0 LIMIT 1;",
            ("$j", jobId.ToString())) is not null;
    }

    public JobState? GetJob(Guid jobId)
    {
        using var connection = database.Open();
        var json = Scalar(connection, null, "SELECT state FROM jobs WHERE job_id = $j;", ("$j", jobId.ToString())) as string;
        return json is null ? null : JsonSerializer.Deserialize<JobState>(json, LedgerJson.Options);
    }

    /// <summary>Every stored event of the job, in ledger order.</summary>
    public IReadOnlyList<LedgerEvent> EventsFor(Guid jobId)
    {
        using var connection = database.Open();
        return ReadEvents(connection, null, jobId);
    }

    /// <summary>
    /// When an agent worked on the job, one interval per started attempt, in epoch milliseconds (L2-269). A run still
    /// going ends at <paramref name="now"/>. A compacted job keeps only its last run.
    /// </summary>
    public IReadOnlyList<(long From, long To)> RunsOf(JobState job, long now)
    {
        var intervals = new List<(long, long)>();
        long? started = null;
        using (var connection = database.Open())
        using (var cmd = Command(connection, null, """
            SELECT type, hlc FROM ledger_events
            WHERE job_id = $j AND type IN ('JobStarted', 'JobCompleted', 'JobRequeued', 'JobCancelled', 'JobSnapshot')
              AND json_extract(body, '$.hold') IS NULL ORDER BY hlc;
            """, ("$j", job.JobId.ToString())))
        using (var reader = cmd.ExecuteReader())
            while (reader.Read())
            {
                var at = HybridTimestamp.ToDateTime(reader.GetInt64(1)).ToUnixTimeMilliseconds();
                if (reader.GetString(0) == nameof(JobSnapshot))
                    return job is { StartedAt: { } from, CompletedAt: { } to } ? [(from.ToUnixTimeMilliseconds(), to.ToUnixTimeMilliseconds())] : [];
                if (reader.GetString(0) == nameof(JobStarted)) started ??= at;
                else if (started is { } begin) { intervals.Add((begin, at)); started = null; }
            }
        if (started is { } running && job.Status == JobStatus.Running) intervals.Add((running, now));
        return intervals;
    }

    /// <summary>The oldest Blocked, Queued or Running job with this deduplication identity (L2-021).</summary>
    public JobState? FindActiveDuplicate(string dedupIdentity)
    {
        using var connection = database.Open();
        var json = Scalar(connection, null,
            "SELECT state FROM jobs WHERE dedup_identity = $d AND status IN ('Blocked', 'Queued', 'Running') ORDER BY created_hlc, job_id LIMIT 1;",
            ("$d", dedupIdentity)) as string;
        return json is null ? null : JsonSerializer.Deserialize<JobState>(json, LedgerJson.Options);
    }

    /// <summary>
    /// Deletes every event and job (L2-006, leaving the factory), keeping each origin's highest sequence as a floor
    /// so this node's next events never reuse a sequence that peers already hold.
    /// </summary>
    public void ClearAll()
    {
        lock (_write)
        {
            using var connection = database.Open();
            using var tx = connection.BeginTransaction();
            NodeDatabase.Execute(connection, """
                INSERT INTO ledger_origin_floor (origin, seq)
                SELECT origin, MAX(seq) FROM (SELECT origin, seq FROM ledger_events UNION ALL SELECT origin, to_seq FROM ledger_covered)
                WHERE seq > 0 GROUP BY origin
                ON CONFLICT (origin) DO UPDATE SET seq = MAX(seq, excluded.seq);
                DELETE FROM ledger_events;
                DELETE FROM ledger_covered;
                DELETE FROM job_artifacts;
                DELETE FROM artifact_library;
                DELETE FROM jobs;
                DELETE FROM job_dependencies;
                DELETE FROM workflow_job_waits;
                DELETE FROM workflow_run_waits;
                DELETE FROM workflow_generators;
                DELETE FROM work_schedules;
                DELETE FROM workflow_loops;
                DELETE FROM workflow_subruns;
                DELETE FROM workflow_interventions;
                DELETE FROM workflow_runs;
                DELETE FROM workflow_improvements;
                DELETE FROM workflow_template_versions;
                DELETE FROM workflow_templates;
                DELETE FROM workflow_bundle;
                DELETE FROM job_templates;
                """, tx);
            tx.Commit();
            Interlocked.Increment(ref _version);
            var folder = Path.Combine(Path.GetDirectoryName(database.Path)!, "artifacts");
            if (Directory.Exists(folder))
                foreach (var path in Directory.EnumerateFiles(folder))
                    if (Guid.TryParseExact(Path.GetFileName(path), "N", out _)) File.Delete(path);
        }
    }

    private long _version;
    internal long Version => Interlocked.Read(ref _version);
    private (long Version, IReadOnlyList<Mesh.DigestEntry> Digest)? _digest;

    /// <summary>Finished jobs last changed before <paramref name="cutoff"/> (an HLC timestamp) and not yet compacted (L2-019).</summary>
    public IReadOnlyList<Guid> CompactionCandidates(long cutoff)
    {
        var jobs = new List<Guid>();
        using var connection = database.Open();
        using var cmd = Command(connection, null, """
            SELECT j.job_id FROM jobs j
            WHERE j.status IN ('Succeeded', 'Failed', 'Cancelled') AND j.updated_hlc < $c
              AND NOT EXISTS (SELECT 1 FROM ledger_events e WHERE e.job_id = j.job_id AND e.type = 'JobSnapshot')
            ORDER BY j.updated_hlc;
            """, ("$c", cutoff));
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) jobs.Add(Guid.Parse(reader.GetString(0)));
        return jobs;
    }

    /// <summary>
    /// Replaces a finished job's events with one <see cref="JobSnapshot"/> (L2-019), built only from those events, so
    /// every node that holds them builds the same snapshot. False when the job is unknown, unfinished or already compacted.
    /// </summary>
    public bool Compact(Guid jobId)
    {
        lock (_write)
        {
            using var connection = database.Open();
            using var tx = connection.BeginTransaction();
            var events = ReadEvents(connection, tx, jobId);
            // L2-283: a job from before heartbeats were dropped can have too many to list in one snapshot.
            foreach (var origin in events.OfType<JobHeartbeat>().Select(e => e.Origin).Distinct()) DropHeartbeats(connection, tx, jobId, origin);
            events = ReadEvents(connection, tx, jobId);
            if (events.Count == 0 || events.Any(e => e is JobSnapshot)) return false;
            if (events.OfType<JobCreated>().Order(EventOrder.Instance).FirstOrDefault() is not { } created) return false;
            if (Scalar(connection, tx, "SELECT state FROM jobs WHERE job_id = $j;", ("$j", jobId.ToString())) is not string json) return false;
            var state = JsonSerializer.Deserialize<JobState>(json, LedgerJson.Options)!;
            if (!state.Status.IsTerminal()) return false;

            var covers = new List<SequenceRange>();
            foreach (var origin in events.GroupBy(e => e.Origin).OrderBy(g => g.Key))
            {
                // Dropped heartbeats between the job's own events go into the snapshot too, so that a new peer gets one
                // event for all of them. Some can be another job's: only its newest heartbeats matter, and they are kept.
                var ranges = origin.Where(e => (e.Origin, e.Sequence) != (created.Origin, created.Sequence)).Select(e => (From: e.Sequence, To: e.Sequence))
                    .Concat(DroppedRanges(connection, tx, origin.Key, origin.Min(e => e.Sequence), origin.Max(e => e.Sequence)).Select(r => (r.From, r.To)));
                foreach (var (from, to) in ranges.Distinct().Order())
                    if (covers.Count > 0 && covers[^1].Origin == origin.Key && covers[^1].To >= from - 1) covers[^1] = covers[^1] with { To = Math.Max(to, covers[^1].To) };
                    else covers.Add(new SequenceRange(origin.Key, from, to));
            }

            var snapshot = new JobSnapshot
            {
                JobId = jobId, Origin = created.Origin, Sequence = created.Sequence,
                Timestamp = events.Max(e => e.Timestamp), State = state, Covers = covers,
            };
            Insert(connection, tx, [snapshot]);
            tx.Commit();
            Interlocked.Increment(ref _version);
            return true;
        }
    }

    /// <summary>Stores a snapshot in place of the events it replaces. False when its place already holds a snapshot.</summary>
    private static bool ApplySnapshot(SqliteConnection connection, SqliteTransaction tx, JobSnapshot snapshot)
    {
        var (origin, seq, job) = (snapshot.Origin.ToString(), snapshot.Sequence, snapshot.JobId.ToString());
        if (Scalar(connection, tx, "SELECT type FROM ledger_events WHERE origin = $o AND seq = $s;", ("$o", origin), ("$s", seq)) is "JobSnapshot")
            return false;
        using (var delete = Command(connection, tx, "DELETE FROM ledger_events WHERE job_id = $j AND origin = $o AND seq = $s;",
                   ("$j", job), ("$o", origin), ("$s", seq)))
            delete.ExecuteNonQuery();
        foreach (var range in snapshot.Covers)
        {
            using var delete = Command(connection, tx, "DELETE FROM ledger_events WHERE job_id = $j AND origin = $o AND seq BETWEEN $f AND $t;",
                ("$j", job), ("$o", range.Origin.ToString()), ("$f", range.From), ("$t", range.To));
            delete.ExecuteNonQuery();
            // The snapshot stands for these sequences now; what sticks out of the range stays dropped heartbeats.
            foreach (var beat in DroppedRanges(connection, tx, range.Origin, range.From, range.To))
            {
                using (var remove = Command(connection, tx, "DELETE FROM ledger_covered WHERE origin = $o AND from_seq = $f;",
                           ("$o", range.Origin.ToString()), ("$f", beat.From)))
                    remove.ExecuteNonQuery();
                if (beat.From < range.From) CoverDropped(connection, tx, range.Origin, beat with { To = range.From - 1 });
                if (beat.To > range.To) CoverDropped(connection, tx, range.Origin, beat with { From = range.To + 1 });
            }
            using var cover = Command(connection, tx, """
                INSERT OR IGNORE INTO ledger_covered (origin, from_seq, to_seq, snap_origin, snap_seq) VALUES ($o, $f, $t, $so, $ss);
                """, ("$o", range.Origin.ToString()), ("$f", range.From), ("$t", range.To), ("$so", origin), ("$ss", seq));
            cover.ExecuteNonQuery();
        }
        using var insert = Command(connection, tx,
            "INSERT OR IGNORE INTO ledger_events (origin, seq, job_id, hlc, type, body) VALUES ($o, $s, $j, $h, $t, $b);",
            ("$o", origin), ("$s", seq), ("$j", job), ("$h", snapshot.Timestamp), ("$t", snapshot.Type),
            ("$b", JsonSerializer.Serialize<LedgerEvent>(snapshot, LedgerJson.Options)));
        insert.ExecuteNonQuery();
        return true;
    }

    /// <summary>
    /// How many of a job's heartbeats a node keeps (L2-283). Only the newest counts for the lease; the rest cover events
    /// that arrive out of order. They are dropped in batches of the same size.
    /// </summary>
    public const int HeartbeatsKept = 30;

    /// <summary>
    /// Drops a job's old heartbeats and remembers their sequences as held, merged with their neighbours. A job that runs
    /// for a day then costs as much to project as one that runs for five minutes. One that carries a sleep gap stays.
    /// </summary>
    private static void DropHeartbeats(SqliteConnection connection, SqliteTransaction tx, Guid job, Guid origin)
    {
        var old = new List<(long Seq, long Hlc, string Node)>();
        using (var cmd = Command(connection, tx, """
            SELECT seq, hlc, json_extract(body, '$.node') FROM ledger_events
            WHERE job_id = $j AND origin = $o AND type = 'JobHeartbeat' AND COALESCE(json_extract(body, '$.sleptMs'), 0) = 0
            ORDER BY hlc DESC, seq DESC;
            """, ("$j", job.ToString()), ("$o", origin.ToString())))
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) old.Add((reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2)));
        if (old.Count <= 2 * HeartbeatsKept) return;

        foreach (var (seq, hlc, node) in old.Skip(HeartbeatsKept).OrderBy(b => b.Seq))
        {
            using var delete = Command(connection, tx, "DELETE FROM ledger_events WHERE origin = $o AND seq = $s;", ("$o", origin.ToString()), ("$s", seq));
            delete.ExecuteNonQuery();
            // Other jobs' heartbeats lie between these, so ranges merge across jobs: only real events part them.
            var before = Scalar(connection, tx, "SELECT from_seq FROM ledger_covered WHERE origin = $o AND to_seq = $s AND beat_job IS NOT NULL;",
                ("$o", origin.ToString()), ("$s", seq - 1)) as long?;
            var after = Scalar(connection, tx, "SELECT to_seq FROM ledger_covered WHERE origin = $o AND from_seq = $s AND beat_job IS NOT NULL;",
                ("$o", origin.ToString()), ("$s", seq + 1)) as long?;
            if (after is not null)
                using (var join = Command(connection, tx, "DELETE FROM ledger_covered WHERE origin = $o AND from_seq = $s;", ("$o", origin.ToString()), ("$s", seq + 1)))
                    join.ExecuteNonQuery();
            if (before is null) { CoverDropped(connection, tx, origin, new Beats(seq, after ?? seq, job.ToString(), node, hlc)); continue; }
            using var extend = Command(connection, tx, "UPDATE ledger_covered SET to_seq = $t WHERE origin = $o AND from_seq = $f;",
                ("$o", origin.ToString()), ("$f", before), ("$t", after ?? seq));
            extend.ExecuteNonQuery();
        }
    }

    /// <summary>Sequences of dropped heartbeats, with the job, node and time of the first one.</summary>
    private sealed record Beats(long From, long To, string Job, string Node, long Hlc);

    private static void CoverDropped(SqliteConnection connection, SqliteTransaction tx, Guid origin, Beats beats)
    {
        using var cover = Command(connection, tx, """
            INSERT INTO ledger_covered (origin, from_seq, to_seq, snap_origin, snap_seq, beat_job, beat_node, beat_hlc)
            VALUES ($o, $f, $t, '', 0, $j, $n, $h);
            """, ("$o", origin.ToString()), ("$f", beats.From), ("$t", beats.To), ("$j", beats.Job), ("$n", beats.Node), ("$h", beats.Hlc));
        cover.ExecuteNonQuery();
    }

    private static List<Beats> DroppedRanges(SqliteConnection connection, SqliteTransaction? tx, Guid origin, long from, long to)
    {
        var ranges = new List<Beats>();
        using var cmd = Command(connection, tx, """
            SELECT from_seq, to_seq, beat_job, beat_node, beat_hlc FROM ledger_covered
            WHERE origin = $o AND beat_job IS NOT NULL AND from_seq <= $t AND to_seq >= $f ORDER BY from_seq;
            """, ("$o", origin.ToString()), ("$f", from), ("$t", to));
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) ranges.Add(new Beats(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2), reader.GetString(3), reader.GetInt64(4)));
        return ranges;
    }

    /// <summary>
    /// The dropped heartbeats of an origin as events again, for a peer that has none of them: every version of Tutti
    /// expects a sequence without gaps. Each repeats the first one of its range, which changes no job.
    /// </summary>
    private static IEnumerable<LedgerEvent> Dropped(SqliteConnection connection, Guid origin, long from, long to)
    {
        foreach (var range in DroppedRanges(connection, null, origin, from, to))
            for (var seq = Math.Max(range.From, from); seq <= Math.Min(range.To, to); seq++)
                yield return new JobHeartbeat
                {
                    JobId = Guid.Parse(range.Job), Node = Guid.Parse(range.Node), Timestamp = range.Hlc, Origin = origin, Sequence = seq,
                };
    }

    /// <summary>True when a snapshot has replaced this event (L2-019), or it is a dropped heartbeat (L2-283).</summary>
    private static bool Covered(SqliteConnection connection, SqliteTransaction tx, Guid origin, long seq) =>
        Scalar(connection, tx, "SELECT 1 FROM ledger_covered WHERE origin = $o AND from_seq <= $s AND to_seq >= $s LIMIT 1;",
            ("$o", origin.ToString()), ("$s", seq)) is not null;

    /// <summary>For each origin, the highest sequence held with no gap from 1 (L2-017). Cached until the ledger changes.</summary>
    public IReadOnlyList<Mesh.DigestEntry> Digest()
    {
        var version = Version;
        if (_digest is { } cached && cached.Version == version) return cached.Digest;

        // L2-019: ranges a snapshot replaced count as held.
        var digest = new List<Mesh.DigestEntry>();
        using (var connection = database.Open())
        using (var cmd = Command(connection, null, """
            SELECT origin, seq, seq FROM ledger_events WHERE seq > 0
            UNION ALL SELECT origin, from_seq, to_seq FROM ledger_covered WHERE from_seq > 0
            ORDER BY 1, 2;
            """))
        using (var reader = cmd.ExecuteReader())
        {
            string? origin = null;
            long reach = 0;
            var broken = false;
            void Close() { if (origin is not null && reach > 0) digest.Add(new Mesh.DigestEntry(Guid.Parse(origin), reach)); }
            while (reader.Read())
            {
                var o = reader.GetString(0);
                if (o != origin) { Close(); (origin, reach, broken) = (o, 0, false); }
                if (broken) continue;
                var (from, to) = (reader.GetInt64(1), reader.GetInt64(2));
                if (from > reach + 1) broken = true;
                else reach = Math.Max(reach, to);
            }
            Close();
        }
        _digest = (version, digest);
        return digest;
    }

    /// <summary>The first sequence after <paramref name="reach"/> and up to <paramref name="to"/> that is neither held nor in <paramref name="refused"/>, or null (L2-360).</summary>
    public long? NextMissing(Guid origin, long reach, long to, IReadOnlySet<long> refused)
    {
        var next = reach + 1;
        using var connection = database.Open();
        using var cmd = Command(connection, null, """
            SELECT seq, seq FROM ledger_events WHERE origin = $o AND seq BETWEEN $f AND $t
            UNION ALL SELECT from_seq, to_seq FROM ledger_covered WHERE origin = $o AND from_seq > 0 AND to_seq >= $f AND from_seq <= $t
            ORDER BY 1;
            """, ("$o", origin.ToString()), ("$f", next), ("$t", to));
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            for (; next < reader.GetInt64(0); next++)
                if (!refused.Contains(next)) return next;
            next = Math.Max(next, reader.GetInt64(1) + 1);
        }
        while (refused.Contains(next)) next++;
        return next <= to ? next : null;
    }

    /// <summary>An origin's events from <paramref name="from"/> to <paramref name="to"/>, and the snapshots that replaced any of them (L2-019), in sequence order, at most <paramref name="limit"/>.</summary>
    public IReadOnlyList<LedgerEvent> Range(Guid origin, long from, long to, int limit)
    {
        var events = new List<LedgerEvent>();
        using var connection = database.Open();
        using var cmd = Command(connection, null,
            """
            SELECT k, body FROM (
                SELECT seq AS k, body FROM ledger_events WHERE origin = $o AND seq > 0 AND seq BETWEEN $f AND $t
                UNION
                SELECT e.seq, e.body FROM ledger_covered c
                JOIN ledger_events e ON e.origin = c.snap_origin AND e.seq = c.snap_seq
                WHERE e.seq > 0 AND c.origin = $o AND c.from_seq <= $t AND c.to_seq >= $f)
            ORDER BY k LIMIT $l;
            """,
            ("$o", origin.ToString()), ("$f", from), ("$t", to), ("$l", limit));
        using var reader = cmd.ExecuteReader();
        var dropped = Dropped(connection, origin, from, to).Take(limit)
            .Concat(Erased(connection, origin, from, to).Take(limit)).ToList(); // L2-283
        if (dropped.Count == 0)
        {
            while (reader.Read()) events.Add(JsonSerializer.Deserialize<LedgerEvent>(reader.GetString(1), LedgerJson.Options)!);
            return events;
        }
        var held = new List<(long At, LedgerEvent Event)>();
        while (reader.Read()) held.Add((reader.GetInt64(0), JsonSerializer.Deserialize<LedgerEvent>(reader.GetString(1), LedgerJson.Options)!));
        return held.Concat(dropped.Select(e => (At: e.Sequence, Event: e))).OrderBy(e => e.At).Take(limit).Select(e => e.Event).ToList();
    }

    /// <summary>The highest sequence number stored for an origin, or 0.</summary>
    public long MaxSequence(Guid origin)
    {
        using var connection = database.Open();
        return Convert.ToInt64(Scalar(connection, null, """
            SELECT MAX(0, COALESCE((SELECT MAX(seq) FROM ledger_events WHERE origin = $o), 0),
                       COALESCE((SELECT MAX(to_seq) FROM ledger_covered WHERE origin = $o), 0));
            """, ("$o", origin.ToString())));
    }

    public int CountEvents()
    {
        using var connection = database.Open();
        return Convert.ToInt32(Scalar(connection, null, "SELECT COUNT(*) FROM ledger_events;"));
    }

    /// <summary>The highest timestamp in the ledger, so the clock never goes back after a restart.</summary>
    public long MaxTimestamp()
    {
        using var connection = database.Open();
        return Convert.ToInt64(Scalar(connection, null, "SELECT COALESCE(MAX(hlc), 0) FROM ledger_events;"));
    }

    /// <summary>Recomputes every job's read model from its events.</summary>
    public void RebuildReadModel()
    {
        lock (_write)
        {
            using var connection = database.Open();
            using var tx = connection.BeginTransaction();
            NodeDatabase.Execute(connection, "DELETE FROM jobs;", tx);
            var jobs = new List<Guid>();
            using (var cmd = Command(connection, tx, "SELECT DISTINCT job_id FROM ledger_events;"))
            using (var reader = cmd.ExecuteReader())
                while (reader.Read()) jobs.Add(Guid.Parse(reader.GetString(0)));
            foreach (var job in jobs) Project(connection, tx, job);
            foreach (var job in jobs) Project(connection, tx, job); // superseding needs every sibling projected (L2-021 AC3)
            ProjectAll(connection, tx, jobs); // L2-032: then down every dependency chain
            tx.Commit();
        }
    }

    private static (int Added, List<JobState> Changed) Insert(SqliteConnection connection, SqliteTransaction tx, IReadOnlyCollection<LedgerEvent> events)
    {
        var added = 0;
        var touched = new HashSet<Guid>();
        var beats = new HashSet<(Guid Job, Guid Origin)>();
        foreach (var e in events)
        {
            if (e is ErasedSequence || e is not HistoryCleared && IsErased(connection, tx, e.JobId))
            {
                if (RememberErased(connection, tx, e)) added++;
                continue;
            }
            if (e is JobSnapshot snapshot)
            {
                if (ApplySnapshot(connection, tx, snapshot)) { added++; touched.Add(e.JobId); }
                continue;
            }
            if (Covered(connection, tx, e.Origin, e.Sequence)) continue; // L2-019: replaced by a snapshot
            using var insert = Command(connection, tx,
                "INSERT OR IGNORE INTO ledger_events (origin, seq, job_id, hlc, type, body) VALUES ($o, $s, $j, $h, $t, $b);",
                ("$o", e.Origin.ToString()), ("$s", e.Sequence), ("$j", e.JobId.ToString()), ("$h", e.Timestamp), ("$t", e.Type),
                ("$b", JsonSerializer.Serialize(e, LedgerJson.Options)));
            if (insert.ExecuteNonQuery() == 1)
            {
                added++;
                if (e is not HistoryCleared) touched.Add(e.JobId);
                if (e is JobHeartbeat) beats.Add((e.JobId, e.Origin));
            }
        }
        foreach (var (job, origin) in beats) DropHeartbeats(connection, tx, job, origin);

        // Earliest first, so a job's earlier duplicates are usually projected before it (L2-021 AC3).
        var first = events.GroupBy(e => e.JobId).ToDictionary(g => g.Key, g => g.Min(e => e.Timestamp));
        var changed = new Dictionary<Guid, JobState>();
        var dirty = new Dictionary<string, long>(); // identity → earliest created HLC whose superseding may have moved
        foreach (var job in touched.OrderBy(j => first[j]))
        {
            var before = Supersession(connection, tx, job);
            if (Project(connection, tx, job) is not { } state) continue;
            changed[job] = state;
            if (before != (state.Status, state.SupersededBy))
            {
                var identity = Jobs.DedupIdentity.Of(state.Draft, state.Client?.Id);
                dirty[identity] = Math.Min(dirty.GetValueOrDefault(identity, long.MaxValue), state.CreatedTimestamp);
            }
        }
        // Re-derive each such identity once, in creation order, so chains of superseding settle in one pass.
        // Jobs created at the same HLC sort by job ID, so a pass repeats until nothing moves.
        foreach (var (identity, from) in dirty)
            for (var pass = 0; pass < 3; pass++)
            {
                var moved = false;
                foreach (var job in Duplicates(connection, tx, identity, from))
                    if (Project(connection, tx, job) is { } state) (changed[job], moved) = (state, true);
                if (!moved) break;
            }
        // L2-032: then every job that waits on a changed job, down the chain.
        foreach (var state in ProjectAll(connection, tx, Dependents(connection, tx, changed.Keys))) changed[state.JobId] = state;
        var clearing = events.Any(e => e is HistoryCleared or ErasedSequence);
        if (added > 0 && (clearing || changed.Values.Any(j => j.Status.IsTerminal())))
            ClearHistory(connection, tx, changed, clearing);
        return (added, changed.Values.ToList());
    }

    /// <summary>
    /// Projects the jobs, then every job that waits on one that changed, and so on (L2-032: a dependency's outcome
    /// unblocks or cancels the jobs that wait on it). Returns the jobs whose state changed, once each, last state.
    /// </summary>
    private static List<JobState> ProjectAll(SqliteConnection connection, SqliteTransaction tx, IEnumerable<Guid> jobs)
    {
        var changed = new Dictionary<Guid, JobState>();
        var work = new Queue<Guid>(jobs);
        while (work.TryDequeue(out var job))
        {
            if (Project(connection, tx, job) is not { } state) continue;
            changed[job] = state;
            using var cmd = Command(connection, tx, "SELECT job_id FROM job_dependencies WHERE depends_on = $j;", ("$j", job.ToString()));
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) work.Enqueue(Guid.Parse(reader.GetString(0)));
        }
        return [.. changed.Values];
    }

    /// <summary>Recomputes one job's row. Returns the new state when it differs from the stored one.</summary>
    private static JobState? Project(SqliteConnection connection, SqliteTransaction tx, Guid jobId)
    {
        var state = JobReducer.Reduce(ReadEvents(connection, tx, jobId),
            job => DependencyOutcome.Of(job, id => ReadState(connection, tx, id)));
        if (state is null) return null;
        state = Supersede(connection, tx, state);
        foreach (var dependency in state.Draft.DependsOn)
            using (var link = Command(connection, tx, "INSERT OR IGNORE INTO job_dependencies (job_id, depends_on) VALUES ($j, $d);",
                ("$j", jobId.ToString()), ("$d", dependency.ToString())))
                link.ExecuteNonQuery();
        var json = JsonSerializer.Serialize(state, LedgerJson.Options);
        var old = Scalar(connection, tx, "SELECT state FROM jobs WHERE job_id = $j;", ("$j", jobId.ToString())) as string;
        if (old == json) return null;

        using var upsert = Command(connection, tx,
            """
            INSERT INTO jobs (job_id, status, priority, title, node_id, created_hlc, updated_hlc, state, dedup_identity, client_id)
            VALUES ($j, $st, $p, $ti, $n, $c, $u, $s, $d, $cl)
            ON CONFLICT (job_id) DO UPDATE SET status = $st, node_id = $n, updated_hlc = $u, state = $s;
            """,
            ("$j", jobId.ToString()), ("$st", state.Status.ToString()),
            ("$p", (int)state.Draft.Priority), ("$ti", state.Draft.Title), ("$n", (object?)state.Node?.ToString() ?? DBNull.Value),
            ("$c", state.CreatedTimestamp), ("$u", state.UpdatedTimestamp), ("$s", json), ("$d", DedupIdentity.Of(state.Draft, state.Client?.Id)),
            ("$cl", (object?)state.Client?.Id.ToString() ?? DBNull.Value));
        upsert.ExecuteNonQuery();
        return state;
    }

    /// <summary>How long after an earlier job with the same identity a job counts as its concurrent duplicate (L2-021 AC3).</summary>
    public static readonly TimeSpan SupersedeWindow = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Derives superseding (L2-021 AC3), the same on every node: a Blocked or Queued job is superseded by the earliest
    /// job with its identity that sorts before it, was created at most 2 s earlier, is not itself superseded, and had
    /// not finished before this job was created.
    /// </summary>
    private static JobState Supersede(SqliteConnection connection, SqliteTransaction? tx, JobState state)
    {
        if (state.Status is not (JobStatus.Blocked or JobStatus.Queued) || state.SupersededBy is not null || state.CreatedTimestamp == 0) return state;
        var created = HybridTimestamp.Milliseconds(state.CreatedTimestamp);
        JobState? earliest = null;
        foreach (var other in Siblings(connection, tx, state))
        {
            if (earliest is not null && other.CreatedTimestamp > earliest.CreatedTimestamp) break; // oldest first
            var before = other.CreatedTimestamp < state.CreatedTimestamp
                || other.CreatedTimestamp == state.CreatedTimestamp && other.JobId.CompareTo(state.JobId) < 0;
            if (!before || other.SupersededBy is not null) continue;
            if (created - HybridTimestamp.Milliseconds(other.CreatedTimestamp) > SupersedeWindow.TotalMilliseconds) continue;
            if (other.Status.IsTerminal() && other.UpdatedTimestamp <= state.CreatedTimestamp) continue; // it had finished: a fresh run
            if (earliest is null || other.JobId.CompareTo(earliest.JobId) < 0) earliest = other;
        }
        return earliest is null ? state : state with
        {
            Status = JobStatus.Cancelled,
            SupersededBy = earliest.JobId,
            Reason = $"superseded: {earliest.JobId}",
            CompletedAt = state.CreatedAt,
        };
    }

    private static readonly long WindowHlc = HybridTimestamp.Pack((long)SupersedeWindow.TotalMilliseconds, 0);

    /// <summary>The other jobs with the same identity created in the window before this one, oldest first, read lazily.</summary>
    private static IEnumerable<JobState> Siblings(SqliteConnection connection, SqliteTransaction? tx, JobState state)
    {
        using var cmd = Command(connection, tx, """
            SELECT state FROM jobs
            WHERE dedup_identity = $d AND job_id <> $j AND created_hlc BETWEEN $lo AND $hi
            ORDER BY created_hlc;
            """,
            ("$d", Jobs.DedupIdentity.Of(state.Draft, state.Client?.Id)), ("$j", state.JobId.ToString()),
            ("$lo", state.CreatedTimestamp - WindowHlc - 1), ("$hi", state.CreatedTimestamp));
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) yield return JsonSerializer.Deserialize<JobState>(reader.GetString(0), LedgerJson.Options)!;
    }

    /// <summary>A job's stored status and superseding job, or nulls when it has no row yet.</summary>
    private static (JobStatus?, Guid?) Supersession(SqliteConnection connection, SqliteTransaction tx, Guid jobId)
    {
        using var cmd = Command(connection, tx,
            "SELECT status, json_extract(state, '$.supersededBy') FROM jobs WHERE job_id = $j;", ("$j", jobId.ToString()));
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return (null, null);
        return (Enum.Parse<JobStatus>(reader.GetString(0)), reader.IsDBNull(1) ? null : Guid.Parse(reader.GetString(1)));
    }

    /// <summary>Jobs with an identity created at or after <paramref name="from"/> that superseding can change, oldest first.</summary>
    private static List<Guid> Duplicates(SqliteConnection connection, SqliteTransaction tx, string identity, long from)
    {
        var ids = new List<Guid>();
        using var cmd = Command(connection, tx, """
            SELECT job_id FROM jobs
            WHERE dedup_identity = $d AND created_hlc >= $f AND status IN ('Blocked', 'Queued', 'Cancelled')
            ORDER BY created_hlc;
            """, ("$d", identity), ("$f", from));
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) ids.Add(Guid.Parse(reader.GetString(0)));
        return ids;
    }

    /// <summary>The jobs that wait on any of these jobs (L2-032).</summary>
    private static List<Guid> Dependents(SqliteConnection connection, SqliteTransaction tx, IEnumerable<Guid> jobs)
    {
        var dependents = new List<Guid>();
        foreach (var job in jobs)
        {
            using var cmd = Command(connection, tx, "SELECT job_id FROM job_dependencies WHERE depends_on = $j;", ("$j", job.ToString()));
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) dependents.Add(Guid.Parse(reader.GetString(0)));
        }
        return dependents;
    }

    private static JobState? ReadState(SqliteConnection connection, SqliteTransaction? tx, Guid jobId) =>
        Scalar(connection, tx, "SELECT state FROM jobs WHERE job_id = $j;", ("$j", jobId.ToString())) is string json
            ? JsonSerializer.Deserialize<JobState>(json, LedgerJson.Options)
            : null;

    internal static List<LedgerEvent> ReadEvents(SqliteConnection connection, SqliteTransaction? tx, Guid jobId)
    {
        var events = new List<LedgerEvent>();
        using var cmd = Command(connection, tx, "SELECT body FROM ledger_events WHERE job_id = $j;", ("$j", jobId.ToString()));
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) events.Add(JsonSerializer.Deserialize<LedgerEvent>(reader.GetString(0), LedgerJson.Options)!);
        events.Sort(EventOrder.Instance);
        return events;
    }

    internal static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? tx, string sql, params (string Name, object? Value)[] parameters)
    {
        var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = tx;
        foreach (var (name, value) in parameters) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    private static object? Scalar(SqliteConnection connection, SqliteTransaction? tx, string sql, params (string, object?)[] parameters)
    {
        using var cmd = Command(connection, tx, sql, parameters);
        return cmd.ExecuteScalar();
    }
}

/// <summary>Writes this node's own events: origin, next sequence number and timestamp (L2-016).</summary>
public sealed class LocalLedger(LedgerStore store, LedgerClock clock, CurrentNode current)
{
    private bool _clockSynced;

    /// <summary>Raised after one of this node's factory events is committed, so it can be multicast (L2-018: written before sent).</summary>
    public event Action<LedgerEvent>? Recorded;
    // Private attempts must reach local reporting without entering replication or telemetry.
    internal event Action<JobRequeued>? AttemptRecorded;

    public Guid NodeId => current.Identity?.NodeId ?? throw new InvalidOperationException("Storage is unavailable.");

    private void SyncClock()
    {
        if (!_clockSynced)
        {
            clock.Witness(store.MaxTimestamp());
            _clockSynced = true;
        }
    }

    internal IReadOnlyList<LedgerEvent> RecordBatch(IReadOnlyList<LedgerEvent> events, Action<SqliteConnection, SqliteTransaction>? save)
    {
        var origin = NodeId;
        SyncClock();
        var recorded = store.AppendBatch(origin, seq => events.Select((e, i) =>
            e with { Origin = origin, Sequence = seq < 0 ? seq - i : seq + i, Timestamp = clock.Now() }).ToArray(), save, events);
        foreach (var e in recorded)
        {
            if (e.Sequence > 0) Recorded?.Invoke(e);
            if (e is JobRequeued { ConsumesAttempt: true } retry) AttemptRecorded?.Invoke(retry);
        }
        return recorded;
    }

    public T Record<T>(T e) where T : LedgerEvent => (T)RecordBatch([e], null)[0];
}
