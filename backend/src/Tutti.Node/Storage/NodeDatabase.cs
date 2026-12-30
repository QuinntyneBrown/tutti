using Microsoft.Data.Sqlite;

namespace Tutti.Node.Storage;

/// <summary>
/// The node's SQLite database in WAL mode with full synchronous writes, so a committed
/// write is on disk before the node acts on it (L2-018). Migrations run on open.
/// </summary>
public sealed class NodeDatabase(IAppDataPaths paths) : IDisposable
{
    private readonly string _connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = paths.DatabasePath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Pooling = true,
    }.ToString();

    public string Path => paths.DatabasePath;

    // A stopped host must release its files on Windows even when other nodes share this process.
    public void Dispose()
    {
        using var connection = new SqliteConnection(_connectionString);
        SqliteConnection.ClearPool(connection);
    }

    /// <summary>Ordered schema migrations; index + 1 is the schema version stored in <c>PRAGMA user_version</c>.</summary>
    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE node_identity (
            singleton INTEGER PRIMARY KEY CHECK (singleton = 1),
            node_id   TEXT NOT NULL,
            name      TEXT NOT NULL
        );
        """,
        // L2-016: the ledger and the jobs read model computed from it.
        """
        CREATE TABLE ledger_events (
            origin TEXT    NOT NULL,
            seq    INTEGER NOT NULL,
            job_id TEXT    NOT NULL,
            hlc    INTEGER NOT NULL,
            type   TEXT    NOT NULL,
            body   TEXT    NOT NULL,
            PRIMARY KEY (origin, seq)
        );
        CREATE INDEX ix_ledger_events_job ON ledger_events (job_id);
        CREATE TABLE jobs (
            job_id      TEXT    PRIMARY KEY,
            status      TEXT    NOT NULL,
            kind        TEXT    NOT NULL,
            priority    INTEGER NOT NULL,
            title       TEXT    NOT NULL,
            node_id     TEXT,
            created_hlc INTEGER NOT NULL,
            updated_hlc INTEGER NOT NULL,
            state       TEXT    NOT NULL
        );
        CREATE INDEX ix_jobs_status ON jobs (status, created_hlc);
        """,
        // L2-021: deduplication identity of each job, for active-job lookups.
        """
        ALTER TABLE jobs ADD COLUMN dedup_identity TEXT;
        CREATE INDEX ix_jobs_dedup ON jobs (dedup_identity, status);
        """,
        // L2-012: the end of this node's reserved block of envelope sequence numbers.
        """
        CREATE TABLE mesh_sequence (
            singleton        INTEGER PRIMARY KEY CHECK (singleton = 1),
            reserved_through INTEGER NOT NULL
        );
        """,
        // L2-024, L2-040: the owner's settings for this node (the name stays in node_identity).
        """
        CREATE TABLE node_settings (
            singleton INTEGER PRIMARY KEY CHECK (singleton = 1),
            body      TEXT NOT NULL
        );
        """,
        // L2-004: the factory this node is in. The secret is in the credential store under secret_entry, never here.
        """
        CREATE TABLE factory_membership (
            singleton    INTEGER PRIMARY KEY CHECK (singleton = 1),
            factory_id   TEXT NOT NULL,
            name         TEXT NOT NULL,
            secret_entry TEXT NOT NULL,
            created_at   INTEGER NOT NULL
        );
        """,
        // L2-007: the previous key, kept to recognise stale traffic; the rotation epoch; and whether a peer said the key is retired.
        """
        ALTER TABLE factory_membership ADD COLUMN previous_factory_id TEXT;
        ALTER TABLE factory_membership ADD COLUMN previous_entry TEXT;
        ALTER TABLE factory_membership ADD COLUMN epoch INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE factory_membership ADD COLUMN secret_changed INTEGER NOT NULL DEFAULT 0;
        """,
        // L2-006: when the ledger is cleared on leaving, each origin's highest sequence, so it is never reused.
        """
        CREATE TABLE ledger_origin_floor (
            origin TEXT PRIMARY KEY,
            seq    INTEGER NOT NULL
        );
        """,
        // L2-021 AC3: duplicates of a job in creation order, for superseding.
        """
        CREATE INDEX ix_jobs_dedup_created ON jobs (dedup_identity, created_hlc);
        """,
        // L2-032: which jobs wait on which, so a dependency's change re-projects the jobs that wait on it.
        """
        CREATE TABLE job_dependencies (
            job_id     TEXT NOT NULL,
            depends_on TEXT NOT NULL,
            PRIMARY KEY (job_id, depends_on)
        );
        CREATE INDEX ix_job_dependencies_on ON job_dependencies (depends_on);
        INSERT OR IGNORE INTO job_dependencies (job_id, depends_on)
        SELECT jobs.job_id, d.value FROM jobs, json_each(jobs.state, '$.draft.dependsOn') AS d;
        """,
        // L2-019: sequence ranges replaced by a JobSnapshot, and where that snapshot is stored.
        """
        CREATE TABLE ledger_covered (
            origin      TEXT    NOT NULL,
            from_seq    INTEGER NOT NULL,
            to_seq      INTEGER NOT NULL,
            snap_origin TEXT    NOT NULL,
            snap_seq    INTEGER NOT NULL,
            PRIMARY KEY (origin, from_seq)
        );
        """,
        // L2-059: client tokens of this computer. Only the SHA-256 hash of a token is kept, never the token.
        """
        CREATE TABLE client_tokens (
            id              TEXT    PRIMARY KEY,
            name            TEXT    NOT NULL,
            hash            TEXT    NOT NULL UNIQUE,
            prefix          TEXT    NOT NULL,
            created_at      INTEGER NOT NULL,
            last_used_at    INTEGER,
            revoked_at      INTEGER,
            allowed_origins TEXT    NOT NULL DEFAULT '[]'
        );
        """,
        // L2-062: which client sent each job, so a client lists only its own. UI jobs, and every job before this, have none.
        """
        ALTER TABLE jobs ADD COLUMN client_id TEXT;
        CREATE INDEX ix_jobs_client ON jobs (client_id, created_hlc);
        """,
        // L2-068: each client's Idempotency-Keys for 24 h, with the job each made and a hash of the request body.
        """
        CREATE TABLE idempotency_keys (
            client_id  TEXT    NOT NULL,
            key        TEXT    NOT NULL,
            body_hash  TEXT    NOT NULL,
            job_id     TEXT    NOT NULL,
            created_at INTEGER NOT NULL,
            PRIMARY KEY (client_id, key)
        );
        CREATE INDEX ix_idempotency_keys_created ON idempotency_keys (created_at);
        """,
        // 111: a client's callback secret, kept only on the computer that took the job (L2-073, L2-048).
        """
        CREATE TABLE callbacks (
            job_id      TEXT    PRIMARY KEY,
            secret      TEXT    NOT NULL,
            delivery_id TEXT    NOT NULL,
            created_at  INTEGER NOT NULL
        );
        """,
        // L2-090: run definitions belong to the owner. Only jobs are replicated.
        """
        CREATE TABLE workflow_runs (
            id          TEXT PRIMARY KEY,
            title       TEXT NOT NULL,
            created_at  INTEGER NOT NULL,
            definition  TEXT NOT NULL,
            jobs        TEXT NOT NULL
        );
        CREATE INDEX ix_workflow_runs_recent ON workflow_runs (created_at DESC);
        """,
        // L2-091: a reusable template contains no execution state.
        """
        CREATE TABLE workflow_templates (
            id          TEXT PRIMARY KEY,
            definition  TEXT NOT NULL,
            revision    INTEGER NOT NULL
        );
        """,
        // L2-092: one schedule per original run. Later runs point back to the same schedule.
        """
        ALTER TABLE workflow_runs ADD COLUMN loop_id TEXT;
        CREATE TABLE workflow_loops (
            id           TEXT PRIMARY KEY,
            last_run_id  TEXT NOT NULL,
            seconds      INTEGER NOT NULL,
            next_at      INTEGER NOT NULL,
            stopped      INTEGER NOT NULL DEFAULT 0
        );
        CREATE INDEX ix_workflow_loops_due ON workflow_loops (next_at) WHERE stopped = 0;
        """,
        // L2-093. Only the node that created this run may act on a task list.
        """
        CREATE TABLE workflow_generators (
            parent_id   TEXT PRIMARY KEY,
            run_id      TEXT NOT NULL,
            card_id     INTEGER NOT NULL,
            mode        TEXT NOT NULL,
            state       TEXT NOT NULL DEFAULT 'Waiting',
            tasks       TEXT NOT NULL DEFAULT '[]',
            UNIQUE (run_id, card_id)
        );
        CREATE INDEX ix_workflow_generators_pending ON workflow_generators (parent_id) WHERE state = 'Waiting';
        CREATE INDEX ix_workflow_generators_review ON workflow_generators (run_id) WHERE state = 'Review';
        """,
        // L2-094. Only a parameterized launch needs a separate reusable definition.
        "ALTER TABLE workflow_runs ADD COLUMN source TEXT;",
        // L2-096. Keep rowid for incremental reads of large files over the mesh.
        """
        CREATE TABLE job_artifacts (
            job_id      TEXT NOT NULL,
            artifact_id TEXT NOT NULL,
            content     BLOB NOT NULL,
            PRIMARY KEY (job_id, artifact_id)
        );
        """,
        // L2-099. Only the originating node owns future launches.
        """
        CREATE TABLE work_schedules (
            id TEXT PRIMARY KEY,
            title TEXT NOT NULL,
            kind TEXT NOT NULL,
            next_ticks INTEGER NOT NULL,
            every_seconds INTEGER,
            weekly_zone TEXT,
            last_id TEXT,
            request TEXT NOT NULL
        );
        CREATE INDEX ix_work_schedules_due ON work_schedules(next_ticks);
        """,
        // L2-257. Only the originating node manages pauses and email delivery.
        """
        CREATE TABLE workflow_pauses (
            run_id  TEXT NOT NULL REFERENCES workflow_runs(id) ON DELETE CASCADE,
            card_id INTEGER NOT NULL,
            status  TEXT NOT NULL,
            email   TEXT NOT NULL,
            PRIMARY KEY (run_id, card_id)
        );
        CREATE INDEX ix_workflow_pauses_active ON workflow_pauses (status, email, run_id)
            WHERE status IN ('Blocked', 'Paused');
        """,
        // L2-261. Nested workflow child runs belong to the originating node.
        """
        ALTER TABLE workflow_runs ADD COLUMN parent_run_id TEXT;
        ALTER TABLE workflow_runs ADD COLUMN parent_card_id INTEGER;
        CREATE INDEX ix_workflow_runs_parent ON workflow_runs (parent_run_id) WHERE parent_run_id IS NOT NULL;
        CREATE TABLE workflow_subruns (
            run_id       TEXT NOT NULL REFERENCES workflow_runs(id) ON DELETE CASCADE,
            card_id      INTEGER NOT NULL,
            child_run_id TEXT NOT NULL,
            status       TEXT NOT NULL,
            deferred     INTEGER NOT NULL DEFAULT 1,
            PRIMARY KEY (run_id, card_id)
        );
        CREATE INDEX ix_workflow_subruns_active ON workflow_subruns (run_id)
            WHERE status IN ('Blocked', 'Queued', 'Running', 'Paused', 'Needs review', 'Waiting');
        """,
        // L2-269. Owner actions on runs of this node. Runs from before this table have scored = 0 and are shown as estimates.
        """
        ALTER TABLE workflow_runs ADD COLUMN scored INTEGER NOT NULL DEFAULT 0;
        CREATE TABLE workflow_interventions (
            id      INTEGER PRIMARY KEY,
            run_id  TEXT,
            card_id INTEGER,
            job_id  TEXT,
            kind    TEXT NOT NULL,
            at      INTEGER NOT NULL,
            note    TEXT
        );
        CREATE INDEX ix_workflow_interventions_run ON workflow_interventions (run_id);
        CREATE INDEX ix_workflow_interventions_at ON workflow_interventions (at);
        """,
        // L2-280. When this computer slept while Tutti ran.
        "CREATE TABLE sleep_gaps (started INTEGER NOT NULL, ended INTEGER NOT NULL);",
        // L2-283: a range with a beat_job stands for heartbeats that were dropped, and no snapshot covers it.
        """
        ALTER TABLE ledger_covered ADD COLUMN beat_job TEXT;
        ALTER TABLE ledger_covered ADD COLUMN beat_node TEXT;
        ALTER TABLE ledger_covered ADD COLUMN beat_hlc INTEGER;
        CREATE INDEX ix_ledger_covered_beats ON ledger_covered (origin, to_seq) WHERE beat_job IS NOT NULL;
        """,
        // L2-275: which job replaced which when the owner resumed a run.
        "ALTER TABLE workflow_runs ADD COLUMN resumes TEXT NULL;",
        // L2-277: who released held tasks, and when.
        "ALTER TABLE workflow_generators ADD COLUMN releases TEXT NOT NULL DEFAULT '[]';",
        // L2-276: runs with steps that may be skipped or repaired, while they have work left.
        """
        ALTER TABLE workflow_runs ADD COLUMN watched INTEGER NOT NULL DEFAULT 0;
        CREATE INDEX ix_workflow_runs_watched ON workflow_runs (id) WHERE watched = 1;
        """,
        // L2-281: what happened in a run that its owner wants to hear about, and what became of the email.
        """
        ALTER TABLE workflow_runs ADD COLUMN reported INTEGER NOT NULL DEFAULT 0;
        CREATE INDEX ix_workflow_runs_reported ON workflow_runs (id) WHERE reported = 1;
        CREATE TABLE workflow_events (
            id     INTEGER PRIMARY KEY,
            run_id TEXT NOT NULL,
            kind   TEXT NOT NULL,
            key    TEXT NOT NULL,
            at     INTEGER NOT NULL,
            step   TEXT,
            cause  TEXT,
            action TEXT,
            email  TEXT NOT NULL,
            UNIQUE (run_id, kind, key)
        );
        CREATE INDEX ix_workflow_events_email ON workflow_events (email, run_id);
        """,
        // L2-285. The saved workflows a client may start, and which client started a run.
        """
        ALTER TABLE client_tokens ADD COLUMN workflows TEXT NOT NULL DEFAULT '[]';
        CREATE TABLE workflow_run_clients (
            run_id            TEXT PRIMARY KEY REFERENCES workflow_runs(id) ON DELETE CASCADE,
            client_id         TEXT NOT NULL,
            client_name       TEXT NOT NULL,
            workflow_id       TEXT NOT NULL,
            key               TEXT,
            body_hash         TEXT NOT NULL,
            callback_url      TEXT,
            callback_secret   TEXT,
            callback_state    TEXT,
            callback_attempts INTEGER NOT NULL DEFAULT 0,
            callback_next_at  INTEGER,
            delivery_id       TEXT NOT NULL,
            UNIQUE (client_id, key)
        );
        CREATE INDEX ix_workflow_run_clients_callback ON workflow_run_clients (callback_state, callback_next_at);
        """,
        // L2-286. What the owner decided at a pause, what they have entered so far, and what a nested run got from its parent.
        """
        ALTER TABLE workflow_pauses ADD COLUMN decisions TEXT;
        ALTER TABLE workflow_pauses ADD COLUMN draft TEXT;
        ALTER TABLE workflow_runs ADD COLUMN inherited TEXT;
        """,
        // L2-288. The folders that jobs may use, by name. The paths never leave this database.
        """
        CREATE TABLE job_folders (
            key TEXT PRIMARY KEY,
            name TEXT NOT NULL,
            path TEXT NOT NULL,
            writable INTEGER NOT NULL
        );
        """,
        // L2-289. Sign-ins without their values, and which jobs got them.
        """
        CREATE TABLE sign_ins (
            id TEXT PRIMARY KEY,
            key TEXT NOT NULL UNIQUE,
            name TEXT NOT NULL,
            variables TEXT NOT NULL,
            workflows TEXT NOT NULL
        );
        CREATE TABLE sign_in_uses (
            sign_in TEXT NOT NULL,
            job_id TEXT NOT NULL,
            title TEXT NOT NULL,
            workflow TEXT NOT NULL,
            at INTEGER NOT NULL
        );
        CREATE INDEX sign_in_uses_by_sign_in ON sign_in_uses (sign_in);
        """,
        // L2-290. Tool servers, with the key of their sign-in and how many tools the last test found.
        """
        CREATE TABLE tool_servers (
            key TEXT PRIMARY KEY,
            name TEXT NOT NULL,
            target TEXT NOT NULL,
            sign_in TEXT,
            tools INTEGER
        );
        """,
        // L2-294. The saved workflow that a run was started from. It stays when that workflow is deleted.
        """
        ALTER TABLE workflow_runs ADD COLUMN template_id TEXT;
        CREATE INDEX ix_workflow_runs_template ON workflow_runs (template_id, created_at DESC) WHERE template_id IS NOT NULL;
        """,
        // L2-295. When the owner put a failure aside. A step that fails after that counts again.
        "ALTER TABLE workflow_runs ADD COLUMN dismissed_at INTEGER;",
        // L2-304. The tablets the owner paired. Only the hash of a tablet's cookie is kept.
        """
        CREATE TABLE paired_tablets (
            id TEXT PRIMARY KEY,
            name TEXT NOT NULL,
            hash TEXT NOT NULL UNIQUE,
            paired_at INTEGER NOT NULL,
            last_used_at INTEGER
        );
        """,
        // L2-309. Rebuild the identity in the same transaction as the schema change.
        """
        ALTER TABLE jobs DROP COLUMN kind;
        UPDATE jobs SET dedup_identity = job_identity(state), state = json_remove(state, '$.draft.kind');
        UPDATE work_schedules SET request = json_remove(request, '$.job.kind')
        WHERE json_type(request, '$.job.kind') IS NOT NULL;
        """,
        // L2-310: retain sequence coverage without the job payload.
        """
        ALTER TABLE ledger_covered ADD COLUMN erased_job TEXT;
        CREATE INDEX ix_erased_job ON ledger_covered(erased_job) WHERE erased_job IS NOT NULL;
        CREATE INDEX ix_history_cutoff ON ledger_events(hlc) WHERE type = 'HistoryCleared';
        """,
        // L2-314: reusable job templates stored locally on this node.
        """
        CREATE TABLE job_templates (
            id          TEXT PRIMARY KEY,
            definition  TEXT NOT NULL,
            revision    INTEGER NOT NULL
        );
        """,
        // L2-317: saved job templates a client token may start.
        "ALTER TABLE client_tokens ADD COLUMN job_templates TEXT NOT NULL DEFAULT '[]';",
        // L2-091 AC6: remember the last deployed revision separately from owner edits.
        """
        CREATE TABLE IF NOT EXISTS workflow_bundle (
            singleton INTEGER PRIMARY KEY CHECK (singleton = 1),
            version TEXT NOT NULL,
            template_id TEXT NOT NULL,
            revision INTEGER NOT NULL
        );
        """,
        "CREATE TABLE IF NOT EXISTS artifact_library (version TEXT PRIMARY KEY, id TEXT NOT NULL, metadata TEXT NOT NULL); CREATE INDEX IF NOT EXISTS ix_library_id ON artifact_library(id);",
        // L2-325: chain jobs and whole workflows across all four combinations.
        """
        ALTER TABLE workflow_runs ADD COLUMN wait_state TEXT;
        ALTER TABLE workflow_runs ADD COLUMN wait_reason TEXT;
        ALTER TABLE workflow_runs ADD COLUMN depends_on TEXT;
        ALTER TABLE workflow_runs ADD COLUMN depends_on_workflows TEXT;
        CREATE TABLE workflow_job_waits (
            job_id          TEXT NOT NULL,
            workflow_run_id TEXT NOT NULL,
            PRIMARY KEY (job_id, workflow_run_id)
        );
        CREATE INDEX ix_workflow_job_waits_run ON workflow_job_waits (workflow_run_id);
        CREATE TABLE workflow_run_waits (
            run_id      TEXT NOT NULL,
            target_kind TEXT NOT NULL,
            target_id   TEXT NOT NULL,
            PRIMARY KEY (run_id, target_kind, target_id)
        );
        CREATE INDEX ix_workflow_run_waits_target ON workflow_run_waits (target_kind, target_id);
        """,
        """
        CREATE TABLE slot_history (
            factory TEXT NOT NULL, node TEXT NOT NULL, name TEXT NOT NULL,
            first_ms INTEGER NOT NULL, last_ms INTEGER NOT NULL,
            slots INTEGER NOT NULL, busy INTEGER NOT NULL, unavailable INTEGER NOT NULL,
            PRIMARY KEY(factory, node, first_ms)
        );
        CREATE INDEX slot_history_end ON slot_history(last_ms);
        """,
        """
        CREATE TABLE workflow_reports (
            run_id TEXT PRIMARY KEY REFERENCES workflow_runs(id) ON DELETE CASCADE,
            snapshot TEXT, updated INTEGER NOT NULL DEFAULT 0, active INTEGER NOT NULL DEFAULT 1,
            due INTEGER
        );
        CREATE INDEX workflow_reports_due ON workflow_reports(due) WHERE due IS NOT NULL;
        CREATE INDEX workflow_reports_current ON workflow_reports(active DESC, updated DESC);
        CREATE TRIGGER register_report AFTER INSERT ON workflow_runs WHEN NEW.parent_run_id IS NULL
        BEGIN INSERT INTO workflow_reports(run_id,due) VALUES(NEW.id,0); END;
        CREATE TRIGGER resume_report AFTER UPDATE OF jobs,wait_state ON workflow_runs
        WHEN NEW.parent_run_id IS NULL
        BEGIN UPDATE workflow_reports SET due=0 WHERE run_id=NEW.id AND active=0; END;
        CREATE TABLE workflow_issue_refs (
            job TEXT PRIMARY KEY, worker TEXT NOT NULL, number INTEGER,
            run_id TEXT NOT NULL REFERENCES workflow_reports(run_id) ON DELETE CASCADE,
            retry INTEGER NOT NULL DEFAULT 0
        );
        """,
        """
        CREATE TABLE workflow_restarts (
            request_id TEXT PRIMARY KEY,
            run_id TEXT NOT NULL REFERENCES workflow_runs(id) ON DELETE CASCADE,
            state TEXT NOT NULL, message TEXT, baseline TEXT, job_id TEXT, replacement TEXT
        );
        CREATE INDEX restart_history ON workflow_restarts(run_id);
        CREATE INDEX restart_state ON workflow_restarts(state);
        """,
        // L2-341: monthly schedule recurrence without changing existing rows.
        """
        ALTER TABLE work_schedules ADD COLUMN monthly_zone TEXT;
        ALTER TABLE work_schedules ADD COLUMN monthly_rule TEXT;
        """,
        // L2-343: previous template revision history and local improvement jobs.
        """
        CREATE TABLE workflow_template_versions (
            template_id TEXT NOT NULL,
            revision    INTEGER NOT NULL,
            definition  TEXT NOT NULL,
            saved_at    INTEGER NOT NULL,
            PRIMARY KEY (template_id, revision)
        );
        CREATE TABLE workflow_improvements (
            run_id      TEXT PRIMARY KEY,
            template_id TEXT NOT NULL,
            job_id      TEXT NOT NULL,
            created_at  INTEGER NOT NULL
        );
        """,
        // Mandatory durable issue outbox and root-cause/step deduplication fingerprints.
        """
        CREATE TABLE issue_fingerprints (
            fingerprint TEXT PRIMARY KEY,
            report_name TEXT NOT NULL,
            status      TEXT NOT NULL,
            occurrences INTEGER NOT NULL,
            first_seen  INTEGER NOT NULL,
            last_seen   INTEGER NOT NULL,
            links_json  TEXT NOT NULL
        );
        CREATE TABLE issue_outbox (
            id          TEXT PRIMARY KEY,
            fingerprint TEXT NOT NULL,
            job_id      TEXT,
            run_id      TEXT,
            payload     TEXT NOT NULL,
            state       TEXT NOT NULL,
            attempts    INTEGER NOT NULL,
            next_retry  INTEGER NOT NULL,
            last_error  TEXT,
            created_at  INTEGER NOT NULL,
            updated_at  INTEGER NOT NULL
        );
        CREATE INDEX ix_issue_outbox_pending ON issue_outbox (state, next_retry);
        """,
    ];

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        Execute(connection, "PRAGMA synchronous = FULL; PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;");
        return connection;
    }

    /// <summary>Creates the folder and file, switches to WAL and applies pending migrations.</summary>
    public void Initialize()
    {
        Directory.CreateDirectory(paths.DataDirectory);
        using var connection = Open();
        Execute(connection, "PRAGMA journal_mode = WAL;");
        var version = Convert.ToInt32(Scalar(connection, "PRAGMA user_version;"));
        connection.CreateFunction("job_identity", (string json) =>
        {
            var state = System.Text.Json.JsonSerializer.Deserialize<Ledger.JobState>(json, Ledger.LedgerJson.Options)!;
            return Jobs.DedupIdentity.Of(state.Draft, state.Client?.Id);
        });
        for (var i = version; i < Migrations.Length; i++)
        {
            using var tx = connection.BeginTransaction();
            Execute(connection, Migrations[i], tx);
            Execute(connection, $"PRAGMA user_version = {i + 1};", tx);
            tx.Commit();
        }
    }

    public static void Execute(SqliteConnection connection, string sql, SqliteTransaction? tx = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = tx;
        command.ExecuteNonQuery();
    }

    public static object? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
