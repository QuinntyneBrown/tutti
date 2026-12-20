// Traces to: L2-013, L2-069
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class ProtocolVersioningTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private readonly FactoryMembership _studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public ProtocolVersioningTests() => _network = new SimulatedNetwork(_time, seed: 13);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name)
    {
        var node = new TestNode().OnNetwork(_network, _time, name);
        _nodes.Add(node);
        node.JoinFactory(_studio);
        return node;
    }

    /// <summary>Waits until the node's presence is on the network, so datagrams sent to it are not lost.</summary>
    private static Task Ready(TestNode node) =>
        TestNode.Eventually(() => node.Services.GetRequiredService<MeshSession>().Current is not null);

    private async Task Advance(TimeSpan total)
    {
        for (var moved = TimeSpan.Zero; moved < total; moved += TimeSpan.FromMilliseconds(50))
        {
            _time.Advance(TimeSpan.FromMilliseconds(50));
            await Task.Delay(2);
        }
    }

    private static async Task<List<JsonElement>> Peers(TestNode node) =>
        (await node.CreateClient().GetFromJsonAsync<List<JsonElement>>("/api/peers"))!;

    private EnvelopeHeader Header(Guid sender, ulong sequence, byte version = EnvelopeLayout.ProtocolVersion, Guid? factory = null) =>
        new(factory ?? _studio.FactoryId, sender, sequence, HybridTimestamp.Pack(_time.GetUtcNow().ToUnixTimeMilliseconds(), 0), version);

    private static Announce SomeAnnounce(string name) =>
        new(name, 2, new IPEndPoint(IPAddress.Parse("10.77.0.99"), 47701), ["agent:claude"], 2, 2, true, [], []);

    // L2-013: the version byte is checked before decryption, and the clear header is reported.
    [Fact]
    public void A_datagram_on_another_major_version_is_rejected_without_decryption()
    {
        var codec = new EnvelopeCodec(MeshKey.Derive(_studio.Secret));
        var sender = Guid.NewGuid();
        var opened = codec.Open(codec.Seal(Header(sender, 1, version: 2), new Leave()));

        Assert.Equal(RejectionReasons.IncompatibleVersion, opened.Rejection);
        Assert.Equal(2, opened.Header!.Value.Version);
        Assert.Equal(sender, opened.Header.Value.Sender);
        Assert.Equal(_studio.FactoryId, opened.Header.Value.FactoryId);
        Assert.Null(opened.Message);
        Assert.Equal(0, codec.DecryptAttempts);
    }

    // L2-013 AC1: a version 2 peer is listed as incompatible with its version, and none of its messages are used.
    [Fact]
    public async Task A_version_two_peer_is_listed_as_incompatible_and_its_messages_are_not_used()
    {
        var a = Node("a");
        await Ready(a);
        var v2 = _network.Join("v2");
        var stranger = _network.Join("stranger");
        var codec = new EnvelopeCodec(MeshKey.Derive(_studio.Secret));
        var v2Id = Guid.NewGuid();

        await v2.SendMulticastAsync(codec.Seal(Header(v2Id, 1, version: 2), SomeAnnounce("Future Mac")));
        await stranger.SendMulticastAsync(codec.Seal(Header(Guid.NewGuid(), 1, version: 2, factory: Guid.NewGuid()), SomeAnnounce("Elsewhere")));
        await Advance(TimeSpan.FromSeconds(1));

        var peer = Assert.Single(await Peers(a));
        Assert.Equal(v2Id, peer.GetProperty("nodeId").GetGuid());
        Assert.Equal("incompatible", peer.GetProperty("status").GetString());
        Assert.Equal(2, peer.GetProperty("protocolVersion").GetInt32());
        Assert.Equal("", peer.GetProperty("name").GetString()); // the Announce body was never read
        Assert.Empty(peer.GetProperty("capabilities").EnumerateArray());
        Assert.Equal(0, peer.GetProperty("freeSlots").GetInt32()); // nothing to offer work to

        await Advance(TimeSpan.FromSeconds(16));
        Assert.Equal("offline", Assert.Single(await Peers(a)).GetProperty("status").GetString());
    }

    // L2-013: a spoofed other-version datagram cannot mark an authenticated peer incompatible.
    [Fact]
    public async Task A_spoofed_version_cannot_mark_an_online_peer_incompatible()
    {
        var a = Node("a");
        var b = Node("b");
        await Advance(TimeSpan.FromSeconds(3));
        var bId = b.Services.GetRequiredService<Tutti.Node.Storage.CurrentNode>().Identity!.NodeId;

        var spoofer = _network.Join("spoofer");
        await spoofer.SendMulticastAsync(new EnvelopeCodec(MeshKey.Derive(RandomNumberGenerator.GetBytes(32)))
            .Seal(Header(bId, 999, version: 2), new Leave()));
        await Advance(TimeSpan.FromMilliseconds(200));

        var peer = Assert.Single(await Peers(a));
        Assert.Equal("online", peer.GetProperty("status").GetString());
        Assert.Equal(1, peer.GetProperty("protocolVersion").GetInt32());
    }

    // L2-013 AC2: an unknown message type in the same major version is ignored without an error being logged.
    [Fact]
    public async Task An_unknown_message_type_is_ignored_quietly()
    {
        var a = Node("a");
        await Ready(a);
        var peer = _network.Join("newer");
        var codec = new EnvelopeCodec(MeshKey.Derive(_studio.Secret));
        var metrics = a.Services.GetRequiredService<MeshMetrics>();

        await peer.SendMulticastAsync(codec.SealBody(Header(Guid.NewGuid(), 1), (MeshMessageType)200, [1, 2, 3, 4]));
        await Advance(TimeSpan.FromMilliseconds(500));

        Assert.Empty(await Peers(a));
        Assert.Empty(metrics.RejectedTotals());
        Assert.DoesNotContain(a.Logs.Messages, m => m.StartsWith("Error:") || m.StartsWith("Warning:"));
    }

    // L2-013: unknown trailing fields in a known message type are ignored.
    [Fact]
    public void Unknown_trailing_fields_are_ignored()
    {
        var codec = new EnvelopeCodec(MeshKey.Derive(_studio.Secret));
        var announce = SomeAnnounce("Newer build");
        byte[] body = [.. MessageBodies.Write(announce), 0xAB, 0xCD, 0xEF];

        var opened = codec.Open(codec.SealBody(Header(Guid.NewGuid(), 1), MeshMessageType.Announce, body));

        Assert.True(opened.Accepted, opened.Rejection);
        Assert.Equal(announce, opened.Message);
    }

    // L2-013 with L2-069: a newer build's fields after the accepted kinds are ignored, and the kinds still read.
    [Fact]
    public void Fields_after_the_kinds_are_ignored()
    {
        var codec = new EnvelopeCodec(MeshKey.Derive(_studio.Secret));
        var announce = SomeAnnounce("Newer build") with { Kinds = ["review"] };
        byte[] body = [.. MessageBodies.Write(announce), 0xAB, 0xCD, 0xEF];

        var opened = codec.Open(codec.SealBody(Header(Guid.NewGuid(), 1), MeshMessageType.Announce, body));

        Assert.True(opened.Accepted, opened.Rejection);
        Assert.Equal(announce, opened.Message);
    }
}
