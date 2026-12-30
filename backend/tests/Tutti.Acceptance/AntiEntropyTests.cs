// Traces to: L2-017
using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Testing;

namespace Tutti.Acceptance;

[Collection(nameof(Soak))]
public sealed class AntiEntropyTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public AntiEntropyTests() => _network = new SimulatedNetwork(_time, seed: 45);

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

    private async Task<T> Drive<T>(Task<T> task, int stepMs = 20, int maxMs = 30_000)
    {
        var moved = 0;
        while (!task.IsCompleted)
        {
            await Task.Delay(2);
            if (task.IsCompleted) break;
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            moved += stepMs;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
        }
        return await task;
    }

    private Task Drive(Func<bool> condition, int stepMs = 20) => Drive(Task.Run(async () =>
    {
        while (!condition()) await Task.Delay(5);
        return true;
    }), stepMs);

    private async Task<TestNode[]> MembersAsync(params string[] names)
    {
        var nodes = names.Select(Node).ToArray();
        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == nodes.Length - 1));
        return nodes;
    }

    private static LedgerStore Store(TestNode node) => node.Services.GetRequiredService<LedgerStore>();

    private static Guid Create(TestNode node, string title) =>
        node.Services.GetRequiredService<LocalLedger>().Record(new JobCreated
        {
            JobId = Guid.NewGuid(),
            Draft = new JobDraft { Title = title, Prompt = "Reconcile me" },
        }).JobId;

    // L2-017 AC1: a node offline while 500 events were created matches every other node within 10 s of coming back.
    [Fact]
    public async Task A_node_back_from_offline_catches_up_on_500_events_within_ten_seconds()
    {
        var (a, b, c) = await MembersAsync("a", "b", "c") is var n ? (n[0], n[1], n[2]) : default;
        _network.DropWhen = (from, to) => from == "b" || to == "b"; // b is asleep
        var ids = new List<Guid>();
        for (var i = 0; i < 250; i++) ids.Add(Create(i % 2 == 0 ? a : c, $"Job {i}"));
        for (var i = 0; i < 250; i++) ids.Add(Create(a, $"More {i}"));
        await Drive(() => Store(c).CountEvents() == 500 && Store(a).CountEvents() == 500);
        Assert.Equal(0, Store(b).CountEvents());

        _network.DropWhen = null; // b wakes
        var back = _time.GetUtcNow();
        await Drive(() => Store(b).CountEvents() == 500);

        Assert.True(_time.GetUtcNow() - back <= TimeSpan.FromSeconds(10), $"took {(_time.GetUtcNow() - back).TotalSeconds} s");
        Assert.Equal(Store(a).Digest().OrderBy(d => d.Origin), Store(b).Digest().OrderBy(d => d.Origin));
        var peer = b.Services.GetRequiredService<LocalLedger>().NodeId;
        var local = a.Services.GetRequiredService<LocalLedger>().NodeId;
        var target = Store(a).Digest().Single(d => d.Origin == local).Sequence;
        var client = await a.CreateSessionClientAsync();
        await Drive(() => a.Services.GetRequiredService<AntiEntropy>().PeerReceipts()
            .Any(r => r.Peer == peer && r.Contiguous == target));
        using var report = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync("/api/diagnostics"));
        Assert.Equal(target, report.RootElement.GetProperty("localContiguous").GetInt64());
        var receipt = report.RootElement.GetProperty("peerReceipts").EnumerateArray()
            .Single(r => r.GetProperty("peer").GetGuid() == peer);
        Assert.Equal(target, receipt.GetProperty("contiguous").GetInt64());
        Assert.True(receipt.GetProperty("observedAt").GetDateTimeOffset() >= back);
        foreach (var id in ids)
            Assert.Equal((Store(a).GetJob(id)!.Status, Store(a).GetJob(id)!.UpdatedTimestamp), (Store(b).GetJob(id)!.Status, Store(b).GetJob(id)!.UpdatedTimestamp));
    }

    // L2-017 AC2: a lost multicast JobCreated is requested after the next announcement and held within 5 s of its creation.
    [Fact]
    public async Task A_lost_multicast_is_repaired_within_five_seconds()
    {
        var (a, b, c) = await MembersAsync("a", "b", "c") is var n ? (n[0], n[1], n[2]) : default;
        _network.DropWhen = (from, to) => from == "a" && to == "c";
        var created = _time.GetUtcNow();
        var id = Create(a, "Lost on the way to c");
        await Drive(() => Store(b).GetJob(id) is not null); // the multicast went out; c missed it
        Assert.Null(Store(c).GetJob(id));
        _network.DropWhen = null;

        await Drive(() => Store(c).GetJob(id) is not null);

        Assert.True(_time.GetUtcNow() - created <= TimeSpan.FromSeconds(5), $"took {(_time.GetUtcNow() - created).TotalSeconds} s");
    }

    // L2-017 AC4: a later event must not hide a missing predecessor.
    [Fact]
    public async Task An_interior_sequence_gap_is_repaired_without_duplicating_the_tail()
    {
        var nodes = await MembersAsync("a", "b");
        var source = Store(nodes[0]);
        var replica = Store(nodes[1]);
        var origin = nodes[0].Services.GetRequiredService<LocalLedger>().NodeId;
        var start = HybridTimestamp.Pack(_time.GetUtcNow().ToUnixTimeMilliseconds(), 0);
        var events = Enumerable.Range(1, 3).Select(i => new JobCreated
        {
            Origin = origin,
            Sequence = i,
            Timestamp = start + i,
            JobId = Guid.NewGuid(),
            Draft = new JobDraft { Title = $"Job {i}", Prompt = "Check" }
        }).ToArray();

        // Seed stores directly so multicast retries cannot fill the gap.
        _network.DropWhen = (from, to) => from == "b" && to == "a";
        Assert.Equal(3, source.AppendAll(events));
        Assert.Equal(2, replica.AppendAll([events[0], events[2]]));
        Assert.Null(replica.GetJob(events[1].JobId));
        Assert.Equal(new DigestEntry(origin, 1), Assert.Single(replica.Digest()));

        var repair = nodes[1].Services.GetRequiredService<AntiEntropy>();
        await Drive(() => repair.Pending().Length > 0);
        var pending = Assert.Single(repair.Pending());
        Assert.Equal((origin, 1L, 3L), (pending.Origin, pending.Contiguous, pending.To));
        Assert.Null(replica.GetJob(events[1].JobId));
        _network.DropWhen = null;

        await Drive(() => replica.GetJob(events[1].JobId) is not null);

        await Drive(() => repair.Pending().Length == 0);
        Assert.Equal(3, replica.CountEvents());
        Assert.Equal(source.Digest(), replica.Digest());
        Assert.Equal(events.Select(e => e.JobId), replica.Range(origin, 1, 3, 10).Select(e => e.JobId));
    }

    // L2-017 AC3: a request for more than 1000 events is served in batches of at most 1000.
    [Fact]
    public async Task A_large_request_is_served_in_batches_of_at_most_1000_events()
    {
        var (a, b) = await MembersAsync("a", "b") is var n ? (n[0], n[1]) : default;
        _network.DropWhen = (from, to) => to == "b";
        for (var i = 0; i < 2500; i++) Create(a, $"Bulk {i}");
        // Each event goes out twice, 60 ms apart (L2-050): let the second copies be dropped too, so b misses all 2500.
        for (var i = 0; i < 4; i++) { await Task.Delay(50); _time.Advance(TimeSpan.FromMilliseconds(50)); }
        await Task.Delay(200);
        _network.DropWhen = null;

        await Drive(() => Store(b).CountEvents() == 2500, stepMs: 50);

        await Drive(() => a.Logs.Messages.Any(m => m.Contains("Served 2500 events")));
        var served = a.Logs.Messages.Where(m => m.Contains("Served ")).ToList();
        Assert.True(served.Any(m => m.Contains("2500 events") && m.Contains("in 3 batches")), string.Join(" | ", served));
    }

    // L2-017 AC3: batches also stay under 1 MiB, however large the events.
    [Fact]
    public void Batches_hold_at_most_1000_events_and_1_MiB()
    {
        LedgerEvent Event(long seq, int promptChars) => new JobCreated
        {
            JobId = Guid.NewGuid(),
            Origin = Guid.Empty,
            Sequence = seq,
            Timestamp = seq,
            Draft = new JobDraft { Title = "t", Prompt = new string('p', promptChars) },
        };

        var small = Enumerable.Range(1, 2500).Select(i => Event(i, 10)).ToList();
        var smallBatches = AntiEntropy.Split(small);
        Assert.Equal([1000, 1000, 500], smallBatches.Select(b => LedgerBatch.Parse(b)!.Count));

        var large = Enumerable.Range(1, 40).Select(i => Event(i, 60_000)).ToList();
        var largeBatches = AntiEntropy.Split(large);
        Assert.True(largeBatches.Count > 1);
        Assert.All(largeBatches, b => Assert.True(b.Length <= AntiEntropy.MaxBatchBytes));
        Assert.Equal(40, largeBatches.Sum(b => LedgerBatch.Parse(b)!.Count));
    }

    // L2-017: the digest is the highest sequence held with no gap from 1.
    [Fact]
    public void Gaps_compare_digests_per_origin()
    {
        var (x, y, z) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var gaps = AntiEntropy.Gaps(mine: [new(x, 9), new(y, 4)], theirs: [new(x, 12), new(y, 4), new(z, 3)]);

        Assert.Equal([new Gap(x, 10, 12), new Gap(z, 1, 3)], gaps.OrderBy(g => g.From).Reverse().ToList());
    }

    // L2-104 AC4: a growing tail must not reset the retry budget for a stuck prefix.
    [Fact]
    public async Task Repeated_prefix_uses_smaller_batches_until_verified_progress()
    {
        var nodes = await MembersAsync("a", "b", "c");
        var a = nodes[0];
        var origin = a.Services.GetRequiredService<LocalLedger>().NodeId;
        // Prevent the digest-driven repairs so we can submit the exact request sequence.
        _network.DropMulticastWhen = (_, _) => true;
        var start = HybridTimestamp.Pack(_time.GetUtcNow().ToUnixTimeMilliseconds(), 0);
        var events = Enumerable.Range(1, 1501).Select(i => new JobCreated
        {
            Origin = origin, Sequence = i, Timestamp = start + i, JobId = Guid.NewGuid(),
            Draft = new JobDraft { Title = $"Job {i}", Prompt = "Repair" }
        }).ToArray();
        Assert.Equal(events.Length, Store(a).AppendAll(events));
        var peer = nodes[1].Services.GetRequiredService<LocalLedger>().NodeId;
        var other = nodes[2].Services.GetRequiredService<LocalLedger>().NodeId;
        var repair = a.Services.GetRequiredService<AntiEntropy>();
        int Limit(Guid id, long from) => repair.BatchTarget(id, origin, from);
        Assert.Equal(AntiEntropy.MaxBatchBytes, Limit(peer, 1));
        Assert.Equal(16384, Limit(peer, 1));
        Assert.Equal(AntiEntropy.MaxBatchBytes, Limit(other, 1));
        var small = Limit(peer, 1);
        Assert.Equal(4096, small);
        var batches = AntiEntropy.Split(events, small);
        Assert.All(batches, batch => Assert.InRange(batch.Length, 1, small));
        var first = LedgerBatch.Parse(batches[0])!;
        Assert.Equal(first.Count, Store(nodes[1]).AppendAll(first));
        var prefix = Assert.Single(Store(nodes[1]).Digest()).Sequence;
        Assert.Equal(first.Count, prefix);
        Assert.Equal(AntiEntropy.MaxBatchBytes, Limit(peer, prefix + 1));
        _network.DropMulticastWhen = null;
        var restored = _time.GetUtcNow();
        await Drive(() => nodes.Skip(1).All(n => Store(n).CountEvents() == events.Length));
        Assert.True(_time.GetUtcNow() - restored <= TimeSpan.FromSeconds(10));
        Assert.All(nodes, n => Assert.Equal(Store(a).Digest(), Store(n).Digest()));
    }

    // L2-104. Dropped replies must not cause a second concurrent replay of all 7,507 events.
    [Fact]
    public async Task Recovery_converges_after_a_large_gap_and_lost_replies()
    {
        var nodes = await MembersAsync("a", "b");
        var a = nodes[0];
        var b = nodes[1];
        var origin = a.Services.GetRequiredService<LocalLedger>().NodeId;
        var start = HybridTimestamp.Pack(_time.GetUtcNow().ToUnixTimeMilliseconds(), 0);
        var events = Enumerable.Range(1, 7507).Select(i => new JobCreated
        {
            Origin = origin,
            Sequence = i,
            Timestamp = start + i,
            JobId = Guid.NewGuid(),
            Draft = new JobDraft { Title = "Recover", Prompt = "Check" }
        }).ToArray();
        _network.DropWhen = (from, to) => from == "b" && to == "a";
        Assert.Equal(events.Length, Store(a).AppendAll(events));
        for (var i = 0; i < 220; i++) { _time.Advance(TimeSpan.FromMilliseconds(100)); await Task.Delay(2); }
        var ranges = b.Services.GetRequiredService<AntiEntropy>().Pending();
        Assert.Single(ranges);
        Assert.InRange(ranges[0].Retries, 1, 3);
        _network.DropWhen = null;
        await Drive(Task.Run(async () => { while (Store(b).CountEvents() != events.Length) await Task.Delay(20); return true; }), 20, 120000);
        Assert.Equal(Store(a).Digest(), Store(b).Digest());
    }
}
