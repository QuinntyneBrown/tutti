// Traces to: L2-021 AC3
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class SupersedeDuplicatesTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public SupersedeDuplicatesTests() => _network = new SimulatedNetwork(_time, seed: 46);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name)
    {
        var node = new TestNode().OnNetwork(_network, _time, name).JoinFactory(Studio);
        _nodes.Add(node);
        return node;
    }

    private async Task Drive(Func<bool> condition, int stepMs = 20, int maxMs = 30_000)
    {
        for (var moved = 0; !condition(); moved += stepMs)
        {
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
            await Task.Delay(2);
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
        }
    }

    /// <summary>
    /// Like <see cref="Drive"/>, but waits up to 100 ms of real time for the nodes' work before each 20 ms step, so a
    /// real stall is not charged to node time (084, 130). Replication needs no node time; without this a loaded machine
    /// lets the claim timers fire before the two nodes have heard of each other's job, and the later job runs.
    /// </summary>
    private async Task DriveSettled(Func<bool> condition, int stepMs = 20, int maxMs = 30_000)
    {
        for (var moved = 0; !condition(); moved += stepMs)
        {
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
            for (var waited = 0; waited < 100 && !condition(); waited += 5) await Task.Delay(5);
            if (condition()) break;
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
        }
    }

    private static LedgerStore Store(TestNode node) => node.Services.GetRequiredService<LedgerStore>();

    private static async Task<HttpClient> AcceptingClientAsync(TestNode node)
    {
        await node.InstallFakeAgentAsync();
        var client = await node.CreateSessionClientAsync();
        (await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
        return client;
    }

    // L2-021 AC3: the same draft on two nodes at once: the later job is superseded by the first, and only one runs.
    [Fact]
    public async Task The_later_of_two_concurrent_duplicates_is_superseded_and_only_one_runs()
    {
        var (a, b) = (Node("a"), Node("b"));
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)
                        && b.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online));
        var (ca, cb) = (await AcceptingClientAsync(a), await AcceptingClientAsync(b));
        var draft = new JsonObject { ["title"] = "Fix the login bug", ["prompt"] = "Fix the login bug in auth.ts" };

        // Both nodes accept the draft before either hears of the other's job. Replication needs no node time, so on a
        // loaded machine one post could reach the other node first and be deduplicated (L2-021); a 40 ms latency, well
        // inside the 300 ms claim window, holds the datagrams until the clock moves (130).
        _network.Latency = TimeSpan.FromMilliseconds(40);
        var posts = await Task.WhenAll(ca.PostAsJsonAsync("/api/jobs", draft), cb.PostAsJsonAsync("/api/jobs", draft.DeepClone()));
        _network.Latency = TimeSpan.Zero;
        var ids = new List<Guid>();
        foreach (var p in posts) ids.Add((await p.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid());
        Assert.NotEqual(ids[0], ids[1]);

        await DriveSettled(() => ids.All(id => Store(a).GetJob(id) is not null && Store(b).GetJob(id) is not null));
        var first = ids.Select(id => Store(a).GetJob(id)!).OrderBy(j => j.CreatedTimestamp).ThenBy(j => j.JobId).First().JobId;
        var later = ids.Single(id => id != first);

        foreach (var node in new[] { a, b })
        {
            var superseded = Store(node).GetJob(later)!;
            Assert.Equal(JobStatus.Cancelled, superseded.Status);
            Assert.Equal(first, superseded.SupersededBy);
            Assert.Equal($"superseded: {first}", superseded.Reason);
        }

        await Drive(() => Store(a).GetJob(first)!.Status.IsTerminal() && Store(b).GetJob(first)!.Status.IsTerminal());
        Assert.Equal(JobStatus.Succeeded, Store(a).GetJob(first)!.Status);
        Assert.DoesNotContain(Store(a).EventsFor(later), e => e is JobStarted or JobClaimed);
        Assert.DoesNotContain(Store(b).EventsFor(later), e => e is JobStarted or JobClaimed);
        var runs = a.Services.GetRequiredService<FakeAgentRunner>().Runs.Count + b.Services.GetRequiredService<FakeAgentRunner>().Runs.Count;
        Assert.Equal(1, runs);
    }

    // L2-021: superseding is the same whichever job a node hears of first.
    [Fact]
    public void Superseding_does_not_depend_on_arrival_order()
    {
        var draft = new JobDraft { Title = "Same", Prompt = "Same work" };
        var t0 = HybridTimestamp.Pack(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), 0);
        JobCreated Created(long ts) => new() { JobId = Guid.NewGuid(), Origin = Guid.NewGuid(), Sequence = 1, Timestamp = ts, Draft = draft };
        var x = Created(t0);
        var y = Created(t0 + HybridTimestamp.Pack(40, 0)); // 40 ms later
        var far = Created(t0 + HybridTimestamp.Pack(10_000, 0)); // 10 s later: a fresh job

        foreach (var order in new[] { new LedgerEvent[] { x, y, far }, [far, y, x], [y, x, far] })
        {
            var store = new LedgerStore(NewDatabase());
            foreach (var e in order) store.Append(e);
            Assert.Equal(JobStatus.Queued, store.GetJob(x.JobId)!.Status);
            Assert.Equal(x.JobId, store.GetJob(y.JobId)!.SupersededBy);
            Assert.Equal(JobStatus.Cancelled, store.GetJob(y.JobId)!.Status);
            Assert.Null(store.GetJob(far.JobId)!.SupersededBy);
        }

        // A duplicate created after the earlier job had finished is a new run, not a duplicate.
        var done = new LedgerStore(NewDatabase());
        done.Append(x);
        done.Append(new JobCancelled { JobId = x.JobId, Origin = x.Origin, Sequence = 2, Timestamp = t0 + HybridTimestamp.Pack(10, 0) });
        done.Append(y);
        Assert.Null(done.GetJob(y.JobId)!.SupersededBy);
    }

    // L2-309 AC1. Simulate a database immediately before the upgrade.
    [Fact]
    public void Upgrade_preserves_active_jobs_and_pending_schedules()
    {
        var db = NewDatabase();
        var store = new LedgerStore(db);
        var draft = new JobDraft { Title = "Old job", Prompt = "Read the project" };
        var id = Guid.NewGuid();
        store.Append(new JobCreated { JobId = id, Origin = Guid.NewGuid(), Sequence = 1, Timestamp = 100, Draft = draft });
        using var connection = db.Open();
        using var cmd = connection.CreateCommand();
        // Recreate schema 39 immediately before L2-309. Newer migrations also need to run.
        cmd.CommandText = """
            DROP TABLE workflow_improvements;
            DROP TABLE workflow_template_versions;
            ALTER TABLE work_schedules DROP COLUMN monthly_zone;
            ALTER TABLE work_schedules DROP COLUMN monthly_rule;
            DROP TABLE workflow_restarts;
            DROP TRIGGER register_report;
            DROP TRIGGER resume_report;
            DROP TABLE workflow_issue_refs;
            DROP TABLE workflow_reports;
            DROP TABLE slot_history;
            DROP TABLE workflow_run_waits;
            DROP TABLE workflow_job_waits;
            ALTER TABLE workflow_runs DROP COLUMN wait_state;
            ALTER TABLE workflow_runs DROP COLUMN wait_reason;
            ALTER TABLE workflow_runs DROP COLUMN depends_on;
            ALTER TABLE workflow_runs DROP COLUMN depends_on_workflows;
            DROP TABLE artifact_library;
            DROP TABLE workflow_bundle;
            ALTER TABLE client_tokens DROP COLUMN job_templates;
            DROP TABLE job_templates;
            DROP INDEX ix_erased_job;
            DROP INDEX ix_history_cutoff;
            ALTER TABLE ledger_covered DROP COLUMN erased_job;
            ALTER TABLE jobs ADD COLUMN kind TEXT NOT NULL DEFAULT 'Review';
            UPDATE jobs SET dedup_identity = 'old', state = json_set(state, '$.draft.kind', 'review');
            INSERT INTO work_schedules (id, title, kind, next_ticks, request)
            VALUES ('scheduled', 'Later', 'job', 1, '{"job":{"kind":"review","title":"Later","prompt":"Read"}}');
            INSERT INTO workflow_generators(parent_id,run_id,card_id,mode,state,tasks)
            VALUES('00000000-0000-0000-0000-000000000001','00000000-0000-0000-0000-000000000002',1,'Auto','Review',
                '[{"title":"Inspect","kind":"task","prompt":"Check","id":1},{"title":"Next","prompt":"Read","id":2,"after":[1]}]');
            PRAGMA user_version = 39;
            """;
        cmd.ExecuteNonQuery();
        db.Initialize();
        var batch = new Tutti.Node.Workflows.WorkflowTaskStore(db).ForRun(new Guid("00000000-0000-0000-0000-000000000002")).Single();
        Assert.Equal("Review", batch.State);
        Assert.Equal(1, batch.Tasks[0].Id);
        Assert.Equal(1, Assert.Single(batch.Tasks[1].After!));
        Assert.Equal(id, store.FindActiveDuplicate(DedupIdentity.Of(draft))?.JobId);
        Assert.Equal(draft.Prompt, store.GetJob(id)?.Draft.Prompt);
        cmd.CommandText = "SELECT request FROM work_schedules";
        Assert.Equal("""{"job":{"title":"Later","prompt":"Read"}}""", cmd.ExecuteScalar());
    }

    private static Tutti.Node.Storage.NodeDatabase NewDatabase()
    {
        var database = new Tutti.Node.Storage.NodeDatabase(new Tutti.Node.Storage.AppDataPaths(Directory.CreateTempSubdirectory("tutti-dedup-").FullName));
        database.Initialize();
        return database;
    }
}
