// Traces to: L2-360
using System.Net;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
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

/// <summary>An event that a computer can't accept doesn't keep the others from it (L2-360).</summary>
[Collection(nameof(Soak))]
public sealed class RefusedEventTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public RefusedEventTests() => _network = new SimulatedNetwork(_time, seed: 360);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private async Task DriveAsync(Func<bool> condition, int maxMs = 120_000)
    {
        for (var moved = 0; !condition(); moved += 20)
        {
            if (moved > maxMs) throw new TimeoutException("Nothing happened in time.");
            await Task.Delay(2);
            _time.Advance(TimeSpan.FromMilliseconds(20));
        }
    }

    private async Task<(TestNode A, TestNode B)> PairAsync()
    {
        foreach (var name in new[] { "a", "b" }) _nodes.Add(new TestNode().OnNetwork(_network, _time, name).JoinFactory(Studio));
        await DriveAsync(() => _nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 1));
        return (_nodes[0], _nodes[1]);
    }

    private static LedgerStore Store(TestNode node) => node.Services.GetRequiredService<LedgerStore>();

    private JobCreated Event(Guid origin, long sequence, int prompt = 5) => new()
    {
        Origin = origin, Sequence = sequence, JobId = Guid.NewGuid(),
        Timestamp = HybridTimestamp.Pack(_time.GetUtcNow().ToUnixTimeMilliseconds(), 0) + sequence,
        Draft = new JobDraft { Title = "Recover", Prompt = new string('x', prompt) },
    };

    // AC1, AC2: more events follow than one request returns
    [Fact]
    public async Task All_events_behind_a_refused_one_arrive_and_the_node_stops_asking()
    {
        var (a, b) = await PairAsync();
        var origin = a.Services.GetRequiredService<LocalLedger>().NodeId;
        _network.DropWhen = (from, to) => from == "b" || to == "b";
        const int count = AntiEntropy.MaxServe + 300;
        Store(a).AppendAll([.. Enumerable.Range(1, count).Select(i => Event(origin, i, prompt: i == 2 ? 70_000 : 5))]);
        _network.DropWhen = null;

        await DriveAsync(() => Store(b).CountEvents() == count - 1);

        Assert.Equal(1, Store(b).Digest().Single(d => d.Origin == origin).Sequence); // it doesn't claim to hold the refused one
        await DriveAsync(() => b.Services.GetRequiredService<AntiEntropy>().Pending().Length == 0);
    }

    // AC3
    [Fact]
    public async Task The_known_events_of_a_batch_with_an_unknown_one_are_stored()
    {
        var (a, b) = await PairAsync();
        var origin = Guid.NewGuid();
        var batch = JsonNode.Parse(LedgerBatch.ToBytes([Event(origin, 1), Event(origin, 2), Event(origin, 3)]))!.AsArray();
        batch[1]!["type"] = "JobTeleported"; // from a newer version
        var peer = a.Services.GetRequiredService<PeerTable>().Snapshot().Single();
        var sent = a.Services.GetRequiredService<MeshSession>().Current!.Transfers.SendAsync(peer.NodeId,
            new IPEndPoint(IPAddress.Parse(peer.Address), peer.Port), TransferKind.LedgerBatch,
            System.Text.Encoding.UTF8.GetBytes(batch.ToJsonString()), CancellationToken.None);
        await DriveAsync(() => sent.IsCompleted);

        await DriveAsync(() => Store(b).CountEvents() == 2);
        Assert.Equal([1L, 3L], Store(b).Range(origin, 1, 9, 9).Select(e => e.Sequence));
        Assert.True(b.Services.GetRequiredService<RemoteEventGate>().Refused(origin).Contains(2));
    }

    // AC4
    [Fact]
    public async Task A_refused_event_is_asked_for_again_after_an_hour_and_when_it_is_accepted()
    {
        var (a, _) = await PairAsync();
        var gate = a.Services.GetRequiredService<RemoteEventGate>();
        var origin = Guid.NewGuid();
        gate.Admit([Event(origin, 1, 70_000), Event(origin, 2, 70_000)]);
        Assert.Equal([1L, 2L], gate.Refused(origin).Order());
        gate.Admit([Event(origin, 1)]);
        Assert.Equal([2L], gate.Refused(origin));
        _time.Advance(TimeSpan.FromMinutes(61));
        Assert.Empty(gate.Refused(origin));
    }
}
