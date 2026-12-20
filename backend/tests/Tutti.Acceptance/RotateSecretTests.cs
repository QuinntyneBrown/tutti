// Traces to: L2-007
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Mesh;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class RotateSecretTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];

    public RotateSecretTests() => _network = new SimulatedNetwork(_time, seed: 7);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name, TestNode? node = null)
    {
        node ??= new TestNode();
        node.OnNetwork(_network, _time, name);
        _nodes.Add(node);
        return node;
    }

    private async Task Advance(TimeSpan total, int stepMs = 50)
    {
        for (var moved = TimeSpan.Zero; moved < total; moved += TimeSpan.FromMilliseconds(stepMs))
        {
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            await Task.Delay(2);
        }
    }

    private static FactoryMembership MembershipOf(TestNode node) => node.Services.GetRequiredService<CurrentFactory>().Membership!;

    private static Guid IdOf(TestNode node) => node.Services.GetRequiredService<Tutti.Node.Storage.CurrentNode>().Identity!.NodeId;

    private static async Task<string?> StatusOn(TestNode observer, TestNode peer)
    {
        var peers = await observer.CreateClient().GetFromJsonAsync<List<JsonElement>>("/api/peers");
        return peers!.Where(p => p.GetProperty("nodeId").GetGuid() == IdOf(peer)).Select(p => p.GetProperty("status").GetString()).FirstOrDefault();
    }

    private async Task<string> CodeOf(TestNode member) =>
        (await (await member.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/factory/join-code")).GetProperty("joinCode").GetString()!;

    /// <summary>A creates a factory and the others join; all are online to each other.</summary>
    private async Task<TestNode[]> Factory(params TestNode[] nodes)
    {
        var client = await nodes[0].CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/factory", new { name = "Studio" })).StatusCode);
        var code = await CodeOf(nodes[0]);
        foreach (var n in nodes.Skip(1))
            Assert.Equal(HttpStatusCode.OK, (await (await n.CreateSessionClientAsync()).PostAsJsonAsync("/api/factory/join", new { joinCode = code })).StatusCode);
        await Advance(TimeSpan.FromSeconds(5));
        foreach (var a in nodes)
            foreach (var b in nodes.Where(b => b != a))
                Assert.Equal("online", await StatusOn(a, b));
        return nodes;
    }

    /// <summary>Calls rotate-secret while the shared clock moves, as reliable delivery waits on it.</summary>
    private async Task<HttpResponseMessage> Rotate(TestNode node)
    {
        var client = await node.CreateSessionClientAsync();
        var call = client.PostAsync("/api/factory/rotate-secret", null);
        for (var i = 0; i < 200 && !call.IsCompleted; i++) await Advance(TimeSpan.FromMilliseconds(50));
        return await call;
    }

    // L2-007 AC1: with 3 online members, a rotation reaches all within 5 s, and every later message uses the new key.
    [Fact]
    public async Task A_rotation_reaches_every_online_member_and_later_traffic_uses_the_new_key()
    {
        var (a, b, c) = (Node("a"), Node("b"), Node("c"));
        await Factory(a, b, c);
        var oldId = MembershipOf(a).FactoryId;
        var oldSecret = MembershipOf(a).Secret;
        var started = _time.GetUtcNow();

        var response = await Rotate(b);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var newId = body.GetProperty("factoryId").GetGuid();
        Assert.NotEqual(oldId, newId);
        Assert.Equal("Studio", body.GetProperty("name").GetString());
        Assert.Empty(body.GetProperty("unreachable").EnumerateArray());
        Assert.True(_time.GetUtcNow() - started <= TimeSpan.FromSeconds(5));

        foreach (var n in new[] { a, b, c })
        {
            var m = MembershipOf(n);
            Assert.Equal(newId, m.FactoryId);
            Assert.Equal(newId, FactoryService.DeriveId(m.Secret));
            Assert.NotEqual(oldSecret, m.Secret);
            Assert.Contains(n.Secrets.FactorySecrets.Values, s => s.AsSpan().SequenceEqual(m.Secret)); // stored as L2-004 does
        }
        Assert.Equal(MembershipOf(a).Secret, MembershipOf(c).Secret);

        // From now on every datagram is sealed with the new key.
        var sniffer = _network.Join("sniffer");
        var newCodec = new EnvelopeCodec(MeshKey.Derive(MembershipOf(a).Secret));
        var headers = new List<EnvelopeHeader>();
        using var stop = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            try
            {
                await foreach (var d in sniffer.ReceiveAllAsync(stop.Token))
                {
                    var opened = newCodec.Open(d.Payload.Span);
                    lock (headers) headers.Add(opened.Header ?? default);
                }
            }
            catch (OperationCanceledException) { }
        });
        await Advance(TimeSpan.FromSeconds(5));
        stop.Cancel();
        lock (headers)
        {
            Assert.True(headers.Count >= 6);
            Assert.All(headers, h => Assert.Equal(newId, h.FactoryId));
        }
        foreach (var x in new[] { a, b, c })
            foreach (var y in new[] { a, b, c }.Where(y => y != x))
                Assert.Equal("online", await StatusOn(x, y)); // no one dropped out
    }

    // L2-007 AC2: the old key works during the 60 s grace period, then is discarded as stale-key.
    [Fact]
    public async Task The_old_key_is_accepted_for_sixty_seconds_then_counted_as_stale()
    {
        var (a, b) = (Node("a"), Node("b"));
        await Factory(a, b);
        var old = MembershipOf(a);
        var oldCodec = new EnvelopeCodec(MeshKey.Derive(old.Secret));
        var straggler = _network.Join("straggler");
        var stragglerId = Guid.NewGuid();
        ulong seq = 0;
        Task SendOld() => straggler.SendMulticastAsync(oldCodec.Seal(
            new EnvelopeHeader(old.FactoryId, stragglerId, ++seq, Tutti.Node.Ledger.HybridTimestamp.Pack(_time.GetUtcNow().ToUnixTimeMilliseconds(), 0)), new Leave())).AsTask();
        var metrics = a.Services.GetRequiredService<MeshMetrics>();

        Assert.Equal(HttpStatusCode.OK, (await Rotate(a)).StatusCode);
        await SendOld();
        await Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0, metrics.RejectedCount("stale-key")); // within the grace period

        await Advance(TimeSpan.FromSeconds(60), stepMs: 500);
        await SendOld();
        await TestNode.Eventually(() => metrics.RejectedCount("stale-key") == 1);
        Assert.Equal(0, metrics.RejectedCount(RejectionReasons.AuthFailed));
    }

    // L2-007 AC3: a member that was away cannot read the factory, learns the secret changed, and can rejoin with a new code.
    [Fact]
    public async Task A_member_that_missed_the_rotation_is_told_the_secret_changed_and_can_rejoin()
    {
        var secrets = new FakeSecretStore();
        var (a, b) = (Node("a"), Node("b"));
        var away = Node("away", new TestNode().WithSecrets(secrets));
        await Factory(a, b, away);
        var data = away.DataDirectory;
        await away.DisposeAsync(); // the computer is asleep during the rotation

        Assert.Equal(HttpStatusCode.OK, (await Rotate(a)).StatusCode);
        await Advance(TimeSpan.FromSeconds(65), stepMs: 500);

        var back = Node("back", TestNode.WithData(data).WithSecrets(secrets));
        _ = back.Server;
        await Advance(TimeSpan.FromSeconds(5));
        var client = await back.CreateSessionClientAsync();
        var factory = await client.GetFromJsonAsync<JsonElement>("/api/factory");
        Assert.Equal("secret-changed", factory.GetProperty("status").GetString());
        Assert.Null(await StatusOn(back, a)); // it cannot read the factory's traffic
        Assert.Equal("member", (await (await a.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/factory")).GetProperty("status").GetString());

        // Rotating is refused; entering the new join code replaces the old membership.
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/factory/rotate-secret", null)).StatusCode);
        var rejoin = await client.PostAsJsonAsync("/api/factory/join", new { joinCode = await CodeOf(a) });
        Assert.Equal(HttpStatusCode.OK, rejoin.StatusCode);
        await Advance(TimeSpan.FromSeconds(5));
        Assert.Equal("member", (await client.GetFromJsonAsync<JsonElement>("/api/factory")).GetProperty("status").GetString());
        Assert.Equal("online", await StatusOn(back, a));
        Assert.Equal("online", await StatusOn(a, back));
    }

    // L2-007: when two members rotate at once, every node settles on the same secret.
    [Fact]
    public async Task Two_concurrent_rotations_settle_on_one_secret()
    {
        var (a, b, c) = (Node("a"), Node("b"), Node("c"));
        await Factory(a, b, c);
        var ca = await a.CreateSessionClientAsync();
        var cb = await b.CreateSessionClientAsync();

        var first = ca.PostAsync("/api/factory/rotate-secret", null);
        var second = cb.PostAsync("/api/factory/rotate-secret", null);
        for (var i = 0; i < 200 && !(first.IsCompleted && second.IsCompleted); i++) await Advance(TimeSpan.FromMilliseconds(50));
        Assert.Equal(HttpStatusCode.OK, (await first).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second).StatusCode);
        await Advance(TimeSpan.FromSeconds(5));

        var id = MembershipOf(a).FactoryId;
        Assert.Equal(id, MembershipOf(b).FactoryId);
        Assert.Equal(id, MembershipOf(c).FactoryId);
        Assert.Equal("online", await StatusOn(a, b));
        Assert.Equal("online", await StatusOn(c, a));
    }

    // L2-007: a node in no factory has nothing to rotate.
    [Fact]
    public async Task A_node_in_no_factory_gets_not_found()
    {
        var client = await Node("a").CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/factory/rotate-secret", null)).StatusCode);
    }

    // L2-007: after a restart the previous key is still recognised as stale, not as noise.
    [Fact]
    public async Task A_restarted_member_still_recognises_the_retired_key()
    {
        var secrets = new FakeSecretStore();
        var a = Node("a", new TestNode().WithSecrets(secrets));
        await (await a.CreateSessionClientAsync()).PostAsJsonAsync("/api/factory", new { name = "Studio" });
        var old = MembershipOf(a);
        Assert.Equal(HttpStatusCode.OK, (await Rotate(a)).StatusCode);
        var data = a.DataDirectory;
        await a.DisposeAsync();

        var restarted = Node("a2", TestNode.WithData(data).WithSecrets(secrets));
        _ = restarted.Server;
        await TestNode.Eventually(() => restarted.Services.GetRequiredService<MeshSession>().Current is not null);
        Assert.Equal(old.FactoryId, MembershipOf(restarted).RetiredFactoryId);
        Assert.Equal(2, secrets.FactorySecrets.Count); // the current and the previous secret, no more
    }
}
