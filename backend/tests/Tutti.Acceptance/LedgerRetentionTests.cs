// Traces to: L2-019 AC1, L2-310
using System.Net;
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

public sealed class LedgerRetentionTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public LedgerRetentionTests() => _network = new SimulatedNetwork(_time, seed: 69);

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

    private async Task<TestNode[]> MembersAsync(params string[] names)
    {
        var nodes = names.Select(Node).ToArray();
        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == nodes.Length - 1));
        return nodes;
    }

    private static LedgerStore Store(TestNode node) => node.Services.GetRequiredService<LedgerStore>();
    private static LocalLedger Ledger(TestNode node) => node.Services.GetRequiredService<LocalLedger>();
    private static string Json(JobState? state) => JsonSerializer.Serialize(state, LedgerJson.Options);

    private static Guid Create(TestNode node, string title) =>
        Ledger(node).Record(new JobCreated { JobId = Guid.NewGuid(), Draft = new JobDraft { Title = title, Prompt = $"Review {title}" } }).JobId;

    private static bool Compacted(TestNode node, Guid job) => Store(node).EventsFor(job) is [JobSnapshot];

    // L2-019 AC1: a job that ended 31 days ago becomes one JobSnapshot with the same final state.
    [Fact]
    public async Task A_job_that_ended_31_days_ago_is_compacted_with_the_default_retention()
    {
        await using var node = new TestNode().OnNetwork(_network, _time, "solo"); // in no factory: no presence timers
        await node.CreateSessionClientAsync();
        var old = Create(node, "old");
        Ledger(node).Record(new JobCancelled { JobId = old });
        _time.Advance(TimeSpan.FromDays(2));
        var recent = Create(node, "recent");
        Ledger(node).Record(new JobCancelled { JobId = recent });
        var before = Json(Store(node).GetJob(old));

        _time.Advance(TimeSpan.FromDays(29)); // old ended 31 days ago, recent 29
        await Drive(() => Compacted(node, old));

        Assert.Equal(before, Json(Store(node).GetJob(old)));
        Assert.False(Compacted(node, recent));
        Assert.Contains(node.Logs.Messages, m => m.Contains("Compacted 1 jobs that ended more than 30 days ago"));
    }

    // L2-019 AC1: every node compacts to the same snapshot, and a node that missed the job converges on it.
    [Fact]
    public async Task Every_node_converges_on_the_same_snapshot()
    {
        var (a, b, c) = await MembersAsync("a", "b", "c") is var n ? (n[0], n[1], n[2]) : default;
        foreach (var node in new[] { a, b, c })
        {
            var client = await node.CreateSessionClientAsync();
            (await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["retentionDays"] = 1 })).EnsureSuccessStatusCode();
        }
        _network.DropWhen = (from, to) => from == "c" || to == "c"; // c sleeps through the job

        var old = Create(a, "old");
        Ledger(b).Record(new JobCancelRequested { JobId = old });
        Ledger(a).Record(new JobCancelled { JobId = old, Reason = "not needed" });
        var queued = Create(b, "still queued");
        await Drive(() => new[] { a, b }.All(x => Store(x).GetJob(old)?.Status == JobStatus.Cancelled && Store(x).GetJob(queued) is not null));
        _time.Advance(TimeSpan.FromHours(6));
        var recent = Create(a, "recent");
        Ledger(a).Record(new JobCancelled { JobId = recent });
        await Drive(() => Store(b).GetJob(recent)?.Status == JobStatus.Cancelled);
        var before = Json(Store(a).GetJob(old));

        _time.Advance(TimeSpan.FromHours(21)); // old ended 27 hours ago, recent 21
        await Drive(() => Compacted(a, old) && Compacted(b, old));

        foreach (var node in new[] { a, b })
        {
            Assert.Equal(before, Json(Store(node).GetJob(old)));
            Assert.Equal(before, Json(((JobSnapshot)Store(node).EventsFor(old)[0]).State));
            Assert.False(Compacted(node, recent));
            Assert.False(Compacted(node, queued));
        }
        Assert.Equal(JsonSerializer.Serialize(Store(a).EventsFor(old)[0], LedgerJson.Options), JsonSerializer.Serialize(Store(b).EventsFor(old)[0], LedgerJson.Options));
        Assert.Contains(a.Logs.Messages, m => m.Contains("Compacted 1 jobs that ended more than 1 days ago"));

        // c wakes and converges on the snapshot through anti-entropy; nothing replaced is asked for again.
        _network.DropWhen = null;
        await Drive(() => Store(c).GetJob(old) is not null && Store(c).GetJob(recent) is not null && Store(c).GetJob(queued) is not null);
        await Drive(() => Same(Store(a).Digest(), Store(c).Digest()) && Same(Store(b).Digest(), Store(c).Digest()));
        Assert.True(Compacted(c, old));
        Assert.Equal(before, Json(Store(c).GetJob(old)));
    }

    private static bool Same(IReadOnlyList<Tutti.Node.Mesh.DigestEntry> x, IReadOnlyList<Tutti.Node.Mesh.DigestEntry> y) =>
        x.OrderBy(d => d.Origin).SequenceEqual(y.OrderBy(d => d.Origin));

    // L2-019 AC1: a node holding the job's events replaces them with a peer's snapshot; replaced sequences are never reused.
    [Fact]
    public void A_received_snapshot_replaces_the_events_and_covered_sequences_are_not_reused()
    {
        var origin = Guid.NewGuid();
        var t0 = HybridTimestamp.Pack(DateTimeOffset.UtcNow.AddDays(-40).ToUnixTimeMilliseconds(), 0);
        var job = Guid.NewGuid();
        LedgerEvent[] events =
        [
            new JobCreated { JobId = job, Origin = origin, Sequence = 1, Timestamp = t0, Draft = new JobDraft { Title = "t", Prompt = "p" } },
            new JobCancelRequested { JobId = job, Origin = origin, Sequence = 2, Timestamp = t0 + 1 },
            new JobCancelled { JobId = job, Origin = origin, Sequence = 3, Timestamp = t0 + 2 },
        ];
        var compacting = new LedgerStore(NewDatabase());
        var holding = new LedgerStore(NewDatabase());
        compacting.AppendAll(events);
        holding.AppendAll(events);

        Assert.Equal([job], compacting.CompactionCandidates(HybridTimestamp.Pack(DateTimeOffset.UtcNow.AddDays(-30).ToUnixTimeMilliseconds(), 0)));
        Assert.True(compacting.Compact(job));
        var snapshot = Assert.IsType<JobSnapshot>(Assert.Single(compacting.EventsFor(job)));
        Assert.Equal([new SequenceRange(origin, 2, 3)], snapshot.Covers);

        holding.AppendAll([snapshot]);
        Assert.IsType<JobSnapshot>(Assert.Single(holding.EventsFor(job)));
        Assert.Equal(Json(compacting.GetJob(job)), Json(holding.GetJob(job)));
        holding.AppendAll([events[2]]); // a late copy does not bring an old event back
        Assert.Single(holding.EventsFor(job));
        Assert.Equal([new Tutti.Node.Mesh.DigestEntry(origin, 3)], holding.Digest());
        Assert.Equal([snapshot], holding.Range(origin, 2, 3, 100).Select(e => (JobSnapshot)e));

        var next = holding.AppendNext(origin, seq => new JobCreated
        {
            JobId = Guid.NewGuid(), Origin = origin, Sequence = seq, Timestamp = t0 + 10, Draft = new JobDraft { Title = "n", Prompt = "n" },
        });
        Assert.Equal(4, next.Sequence);
        Assert.DoesNotContain(job, holding.CompactionCandidates(long.MaxValue));
    }

    // L2-019: the retention period is a node setting from 1 to 365 days.
    [Fact]
    public async Task The_retention_period_is_a_node_setting_from_1_to_365_days()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        Assert.Equal(30, (await client.GetFromJsonAsync<JsonElement>("/api/node/settings")).GetProperty("retentionDays").GetInt32());

        foreach (var bad in new JsonNode[] { 0, 366, "30", 1.5 })
        {
            var response = await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["retentionDays"] = bad.DeepClone() });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("retentionDays", out _));
        }

        (await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["retentionDays"] = 7 })).EnsureSuccessStatusCode();
        Assert.Equal(7, (await client.GetFromJsonAsync<JsonElement>("/api/node/settings")).GetProperty("retentionDays").GetInt32());
    }

    private static Tutti.Node.Storage.NodeDatabase NewDatabase()
    {
        var database = new Tutti.Node.Storage.NodeDatabase(new Tutti.Node.Storage.AppDataPaths(Directory.CreateTempSubdirectory("tutti-retention-").FullName));
        database.Initialize();
        return database;
    }

    // L2-310 AC2
    [Fact]
    public async Task Clear_preserves_running_jobs_and_inputs_of_queued_jobs()
    {
        var node = Node("solo");
        var client = await node.CreateSessionClientAsync();
        var ledger = Ledger(node);
        var store = Store(node);
        Guid Start(string title)
        {
            var id = Create(node, title);
            ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
            return id;
        }
        var running = Start("running");
        var input = Start("input");
        ledger.Record(new JobCompleted { JobId = input, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded });
        var child = ledger.Record(new JobCreated { JobId = Guid.NewGuid(),
            Draft = new JobDraft { Title = "child", Prompt = "use input", DependsOn = [input] } }).JobId;
        foreach (var outcome in new[] { JobOutcome.Succeeded, JobOutcome.Failed })
        {
            var id = Start(outcome.ToString());
            ledger.Record(new JobCompleted { JobId = id, Node = ledger.NodeId, Outcome = outcome });
            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/node/job-history")).StatusCode);
            Assert.Null(store.GetJob(id));
            Assert.Empty(store.EventsFor(id));
        }
        store.RebuildReadModel();
        Assert.Equal(JobStatus.Running, store.GetJob(running)?.Status);
        Assert.Equal(JobStatus.Succeeded, store.GetJob(input)?.Status);
        Assert.Equal(JobStatus.Queued, store.GetJob(child)?.Status);
    }

    // L2-310 AC2, AC3. Reconcile a peer that missed the multicast and a fresh database.
    [Fact]
    public async Task Clear_history_survives_replay_and_catches_up_offline_peers()
    {
        var owner = Node("owner");
        var client = await owner.CreateSessionClientAsync();
        var old = Create(owner, "old");
        Ledger(owner).Record(new JobCancelled { JobId = old });
        var store = Store(owner);
        var original = store.EventsFor(old);
        Assert.True(store.Compact(old));
        var snapshot = store.EventsFor(old);
        var active = Create(owner, "keep");
        var origin = Ledger(owner).NodeId;
        var peer = Node("offline");
        var other = Store(peer);
        other.AppendAll(original);
        var privateId = Ledger(peer).Record(new JobCreated { JobId = Guid.NewGuid(),
            Draft = new JobDraft { Title = "private", Prompt = "private", LocalOnly = true } }).JobId;
        Ledger(peer).Record(new JobCancelled { JobId = privateId });
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/node/job-history")).StatusCode);
        Assert.Null(store.GetJob(old));
        Assert.Empty(store.EventsFor(old));
        Assert.NotNull(store.GetJob(active));
        var later = Create(owner, "later");
        Ledger(owner).Record(new JobCancelled { JobId = later });
        var batch = LedgerBatch.Parse(LedgerBatch.ToBytes(store.Range(origin, 1, 100, 100)))!;
        Assert.DoesNotContain(batch, e => e is JobSnapshot);
        peer.Services.GetRequiredService<RemoteEventGate>().Admit(batch);
        Assert.Null(other.GetJob(privateId));
        Assert.Null(other.GetJob(old));
        Assert.NotNull(other.GetJob(later));
        Assert.Equal(store.Digest(), other.Digest());

        var partial = Store(Node("partial"));
        partial.Append(original[0]); // disconnected after creation, before cancellation
        partial.AppendAll(batch.Where(e => e.Sequence > 1).ToArray());
        Assert.Null(partial.GetJob(old));
        Assert.Empty(partial.EventsFor(old));

        var fresh = Store(Node("fresh"));
        fresh.AppendAll(batch);
        fresh.AppendAll(original);
        fresh.AppendAll(snapshot);
        fresh.RebuildReadModel();
        Assert.Null(fresh.GetJob(old));
        Assert.Empty(fresh.EventsFor(old));
        Assert.NotNull(fresh.GetJob(active));
        Assert.Equal(store.Digest(), fresh.Digest());
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/node/job-history")).StatusCode);
    }
}
