// Traces to: L2-044 AC1-AC3
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class NetworkChangeTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public NetworkChangeTests() => _network = new SimulatedNetwork(_time, seed: 66);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private async Task Drive(Func<bool> condition, int stepMs = 20, int maxMs = 60_000)
    {
        for (var moved = 0; !condition(); moved += stepMs)
        {
            if (moved > maxMs) throw new TimeoutException($"Nothing happened in {maxMs / 1000} s of node time.");
            await Task.Delay(2);
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
        }
    }

    private async Task Settle(int ms)
    {
        for (var moved = 0; moved < ms; moved += 50)
        {
            await Task.Delay(2);
            _time.Advance(TimeSpan.FromMilliseconds(50));
        }
    }

    private async Task<(TestNode A, TestNode B)> PairAsync(bool enableLeaseExpiry = false)
    {
        var nodes = new[] { "a", "b" }.Select(name =>
        {
            var node = new TestNode();
            if (enableLeaseExpiry) node.WithSetting("Tutti:Lease:TimeoutSeconds", "20");
            node.OnNetwork(_network, _time, name).JoinFactory(Studio);
            _nodes.Add(node);
            return node;
        }).ToArray();
        await Drive(() => nodes.All(n => Online(n, IdOf(nodes[0] == n ? nodes[1] : nodes[0])) is not null));
        return (nodes[0], nodes[1]);
    }

    private static Guid IdOf(TestNode node) => node.Services.GetRequiredService<LocalLedger>().NodeId;
    private static Peer? Online(TestNode node, Guid peer) =>
        node.Services.GetRequiredService<PeerTable>().Snapshot().FirstOrDefault(p => p.NodeId == peer && p.Status == PeerStatus.Online);
    private static Peer? PeerOf(TestNode node, Guid peer) =>
        node.Services.GetRequiredService<PeerTable>().Snapshot().FirstOrDefault(p => p.NodeId == peer);
    private static void Raise(TestNode node, NetworkEventKind kind) => node.Services.GetRequiredService<FakeNetworkEvents>().Raise(kind);

    // L2-044 AC1: after moving to another access point (a new IP address) the node announces from the new address
    // within 5 s, and peers update its unicast endpoint.
    [Fact]
    public async Task After_an_address_change_the_node_announces_from_its_new_address_within_five_seconds()
    {
        var (a, b) = await PairAsync();
        var transport = b.Services.GetRequiredService<IMeshTransport>();
        var before = transport.LocalEndpoint;
        Assert.Equal(before.Address.ToString(), PeerOf(a, IdOf(b))!.Address);

        _network.Readdress("b");
        var changed = _time.GetUtcNow();
        Raise(b, NetworkEventKind.AddressChanged);

        await Drive(() => !transport.LocalEndpoint.Equals(before)
                          && Online(a, IdOf(b)) is { } p && p.Address == transport.LocalEndpoint.Address.ToString() && p.Port == transport.LocalEndpoint.Port);
        Assert.True(_time.GetUtcNow() - changed <= TimeSpan.FromSeconds(5), $"took {(_time.GetUtcNow() - changed).TotalSeconds} s");
        Assert.Contains(b.Logs.Messages, m => m.Contains("Network address changed") && m.Contains("rejoined the mesh"));

        // Directed messages reach the new endpoint: b stays online on both sides.
        await Settle(10_000);
        Assert.NotNull(Online(a, IdOf(b)));
        Assert.NotNull(Online(b, IdOf(a)));
    }

    // L2-044 AC3: the burst crosses the first 500 ms timer boundary.
    [Fact]
    public async Task Rapid_wifi_changes_rejoin_once_on_the_final_address()
    {
        var (a, b) = await PairAsync();
        var transport = b.Services.GetRequiredService<IMeshTransport>();
        var before = transport.LocalEndpoint;
        for (var i = 0; i < 3; i++)
        {
            if (i > 0) await Settle(350);
            _network.Readdress("b");
            Raise(b, NetworkEventKind.AddressChanged);
        }

        var last = _time.GetUtcNow();
        await Settle(450);
        Assert.Equal(before, transport.LocalEndpoint);
        await Drive(() => !transport.LocalEndpoint.Equals(before)
                          && Online(a, IdOf(b)) is { } peer
                          && peer.Address == transport.LocalEndpoint.Address.ToString()
                          && peer.Port == transport.LocalEndpoint.Port);
        Assert.True(_time.GetUtcNow() - last <= TimeSpan.FromSeconds(5));
        await Settle(1000);
        Assert.Single(b.Logs.Messages, m => m.Contains("Network address changed") && m.Contains("rejoined the mesh"));
    }

    // L2-044 AC2-AC3: repeated notifications cannot suppress recovery after wake.
    [Fact]
    public async Task Continuous_address_notifications_do_not_starve_a_wake()
    {
        var (_, b) = await PairAsync();
        _network.Readdress("b");
        Raise(b, NetworkEventKind.Resumed);
        for (var i = 0; i < 12; i++)
        {
            await Settle(400);
            Raise(b, NetworkEventKind.AddressChanged);
        }

        Assert.Single(b.Logs.Messages, m => m.Contains("Woke from sleep") && m.Contains("rejoined the mesh"));
    }

    // L2-044 AC1: without a rebind the node is unreachable, which is what the watcher prevents.
    [Fact]
    public async Task Without_a_change_event_the_node_stays_cut_off()
    {
        var (a, b) = await PairAsync();
        _network.Readdress("b");
        await Settle(15_000);
        Assert.Null(Online(a, IdOf(b)));
    }

    // L2-044 AC2: after waking from sleep the node rejoins within 5 s, and its expired lease is handled by L2-025 AC4.
    [Fact]
    public async Task After_waking_from_sleep_the_node_rejoins_within_five_seconds_and_drops_its_requeued_run()
    {
        var (a, b) = await PairAsync(enableLeaseExpiry: true);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await b.InstallFakeAgentAsync();
        b.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) { stopped.TrySetResult(); throw; }
            return (["done"], new AgentRunResult(0, false));
        };
        var client = await b.CreateSessionClientAsync();
        (await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
        var response = await (await a.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement", ["title"] = "Overnight", ["prompt"] = "Run while the laptop sleeps",
        });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var ledger = a.Services.GetRequiredService<LedgerStore>();
        await Drive(() => ledger.GetJob(id)?.Status == JobStatus.Running && ledger.GetJob(id)?.Node == IdOf(b));

        _network.Sleep("b");
        await Drive(() => ledger.GetJob(id)?.Status == JobStatus.Queued); // a requeues the expired lease (L2-025)
        _network.Wake("b");
        var woke = _time.GetUtcNow();
        Raise(b, NetworkEventKind.Resumed);

        await Drive(() => Online(a, IdOf(b)) is not null && Online(b, IdOf(a)) is not null);
        Assert.True(_time.GetUtcNow() - woke <= TimeSpan.FromSeconds(5), $"took {(_time.GetUtcNow() - woke).TotalSeconds} s");
        Assert.Contains(b.Logs.Messages, m => m.Contains("Woke from sleep") && m.Contains("rejoined the mesh"));

        await Drive(() => stopped.Task.IsCompleted);
        Assert.NotEqual(IdOf(b), b.Services.GetRequiredService<LedgerStore>().GetJob(id)!.Node);
    }
}
