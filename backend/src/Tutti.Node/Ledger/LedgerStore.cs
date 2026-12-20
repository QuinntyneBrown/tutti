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
public sealed class LedgerStore(NodeDatabase database)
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
        foreach (var job in changed) JobChanged?.Invoke(job);
        return added;
    }

    /// <summary>
    /// Builds an event from the next sequence number of <paramref name="origin"/> and stores it in the same
    /// transaction, so sequences have no gaps and a restart never reuses one.
    /// </summary>
    public LedgerEvent AppendNext(Guid origin, Func<long, LedgerEvent> build)
    {
        LedgerEvent e;
        List<JobState> changed;
        lock (_write)
        {
            using var connection = database.Open();
            using var tx = connection.BeginTransaction();
            // L2-006: after the ledger was cleared on leaving, continue from the floor, never below it.
            var seq = Convert.ToInt64(Scalar(connection, tx, """
                SELECT MAX(COALESCE((SELECT MAX(seq) FROM ledger_events WHERE origin = $o), 0),
                           COALESCE((SELECT seq FROM ledger_origin_floor WHERE origin = $o), 0));
                """, ("$o", origin.ToString()))) + 1;
            e = build(seq);
            (_, changed) = Insert(connection, tx, [e]);
            tx.Commit();
            Interlocked.Increment(ref _version);
        }
        foreach (var job in changed) JobChanged?.Invoke(job);
        return e;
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
                SELECT origin, MAX(seq) FROM ledger_events WHERE true GROUP BY origin
                ON CONFLICT (origin) DO UPDATE SET seq = MAX(seq, excluded.seq);
                DELETE FROM ledger_events;
                DELETE FROM jobs;
                """, tx);
            tx.Commit();
            Interlocked.Increment(ref _version);
        }
    }

    private long _version;
    private (long Version, IReadOnlyList<Mesh.DigestEntry> Digest)? _digest;

    /// <summary>For each origin, the highest sequence held with no gap from 1 (L2-017). Cached until the ledger changes.</summary>
    public IReadOnlyList<Mesh.DigestEntry> Digest()
    {
        var version = Interlocked.Read(ref _version);
        if (_digest is { } cached && cached.Version == version) return cached.Digest;

        var digest = new List<Mesh.DigestEntry>();
        using (var connection = database.Open())
        using (var cmd = Command(connection, null, """
            SELECT o.origin,
                   CASE WHEN MIN(o.seq) = 1 THEN (
                       SELECT MIN(e.seq) FROM ledger_events e
                       WHERE e.origin = o.origin
                         AND NOT EXISTS (SELECT 1 FROM ledger_events n WHERE n.origin = e.origin AND n.seq = e.seq + 1))
                   ELSE 0 END
            FROM ledger_events o GROUP BY o.origin;
            """))
        using (var reader = cmd.ExecuteReader())
            while (reader.Read())
                if (reader.GetInt64(1) > 0) digest.Add(new Mesh.DigestEntry(Guid.Parse(reader.GetString(0)), reader.GetInt64(1)));
        _digest = (version, digest);
        return digest;
    }

    /// <summary>An origin's events from <paramref name="from"/> to <paramref name="to"/>, in sequence order, at most <paramref name="limit"/>.</summary>
    public IReadOnlyList<LedgerEvent> Range(Guid origin, long from, long to, int limit)
    {
        var events = new List<LedgerEvent>();
        using var connection = database.Open();
        using var cmd = Command(connection, null,
            "SELECT body FROM ledger_events WHERE origin = $o AND seq BETWEEN $f AND $t ORDER BY seq LIMIT $l;",
            ("$o", origin.ToString()), ("$f", from), ("$t", to), ("$l", limit));
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) events.Add(JsonSerializer.Deserialize<LedgerEvent>(reader.GetString(0), LedgerJson.Options)!);
        return events;
    }

    /// <summary>The highest sequence number stored for an origin, or 0.</summary>
    public long MaxSequence(Guid origin)
    {
        using var connection = database.Open();
        return Convert.ToInt64(Scalar(connection, null, "SELECT COALESCE(MAX(seq), 0) FROM ledger_events WHERE origin = $o;", ("$o", origin.ToString())));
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
            tx.Commit();
        }
    }

    private static (int Added, List<JobState> Changed) Insert(SqliteConnection connection, SqliteTransaction tx, IReadOnlyCollection<LedgerEvent> events)
    {
        var added = 0;
        var touched = new HashSet<Guid>();
        foreach (var e in events)
        {
            using var insert = Command(connection, tx,
                "INSERT OR IGNORE INTO ledger_events (origin, seq, job_id, hlc, type, body) VALUES ($o, $s, $j, $h, $t, $b);",
                ("$o", e.Origin.ToString()), ("$s", e.Sequence), ("$j", e.JobId.ToString()), ("$h", e.Timestamp), ("$t", e.Type),
                ("$b", JsonSerializer.Serialize(e, LedgerJson.Options)));
            if (insert.ExecuteNonQuery() == 1)
            {
                added++;
                touched.Add(e.JobId);
            }
        }

        var changed = new List<JobState>();
        foreach (var job in touched)
            if (Project(connection, tx, job) is { } state) changed.Add(state);
        return (added, changed);
    }

    /// <summary>Recomputes one job's row. Returns the new state when it differs from the stored one.</summary>
    private static JobState? Project(SqliteConnection connection, SqliteTransaction tx, Guid jobId)
    {
        var state = JobReducer.Reduce(ReadEvents(connection, tx, jobId));
        if (state is null) return null;
        var json = JsonSerializer.Serialize(state, LedgerJson.Options);
        var old = Scalar(connection, tx, "SELECT state FROM jobs WHERE job_id = $j;", ("$j", jobId.ToString())) as string;
        if (old == json) return null;

        using var upsert = Command(connection, tx,
            """
            INSERT INTO jobs (job_id, status, kind, priority, title, node_id, created_hlc, updated_hlc, state, dedup_identity)
            VALUES ($j, $st, $k, $p, $ti, $n, $c, $u, $s, $d)
            ON CONFLICT (job_id) DO UPDATE SET status = $st, node_id = $n, updated_hlc = $u, state = $s;
            """,
            ("$j", jobId.ToString()), ("$st", state.Status.ToString()), ("$k", state.Draft.Kind.ToString()),
            ("$p", (int)state.Draft.Priority), ("$ti", state.Draft.Title), ("$n", (object?)state.Node?.ToString() ?? DBNull.Value),
            ("$c", state.CreatedTimestamp), ("$u", state.UpdatedTimestamp), ("$s", json), ("$d", DedupIdentity.Of(state.Draft)));
        upsert.ExecuteNonQuery();
        return state;
    }

    private static List<LedgerEvent> ReadEvents(SqliteConnection connection, SqliteTransaction? tx, Guid jobId)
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

    /// <summary>Raised after one of this node's events is committed, so it can be multicast (L2-018: written before sent).</summary>
    public event Action<LedgerEvent>? Recorded;

    public Guid NodeId => current.Identity?.NodeId ?? throw new InvalidOperationException("Storage is unavailable.");

    public T Record<T>(T e) where T : LedgerEvent
    {
        var origin = NodeId;
        if (!_clockSynced)
        {
            clock.Witness(store.MaxTimestamp());
            _clockSynced = true;
        }
        var recorded = (T)store.AppendNext(origin, seq => e with { Origin = origin, Sequence = seq, Timestamp = clock.Now() });
        Recorded?.Invoke(recorded);
        return recorded;
    }
}
