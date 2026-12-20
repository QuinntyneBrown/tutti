// Traces to: L2-005
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class JoinFactoryTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];

    public JoinFactoryTests() => _network = new SimulatedNetwork(_time, seed: 5);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name)
    {
        var node = new TestNode().OnNetwork(_network, _time, name);
        _nodes.Add(node);
        return node;
    }

    private async Task Advance(TimeSpan total)
    {
        for (var moved = TimeSpan.Zero; moved < total; moved += TimeSpan.FromMilliseconds(50))
        {
            _time.Advance(TimeSpan.FromMilliseconds(50));
            await Task.Delay(2);
        }
    }

    private static Guid IdOf(TestNode node) => node.Services.GetRequiredService<Tutti.Node.Storage.CurrentNode>().Identity!.NodeId;

    private static async Task<string?> StatusOn(TestNode observer, TestNode peer)
    {
        var peers = await observer.CreateClient().GetFromJsonAsync<List<JsonElement>>("/api/peers");
        return peers!.Where(p => p.GetProperty("nodeId").GetGuid() == IdOf(peer)).Select(p => p.GetProperty("status").GetString()).FirstOrDefault();
    }

    private static async Task<HttpResponseMessage> Join(TestNode node, string code) =>
        await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/factory/join", new { joinCode = code });

    private async Task<(TestNode Member, string Code)> Member(string name)
    {
        var member = Node(name);
        var client = await member.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/factory", new { name = "Studio" })).StatusCode);
        var response = await client.GetAsync("/api/factory/join-code");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var code = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("joinCode").GetString()!;
        return (member, code);
    }

    // L2-005 AC1: a member shows its join code, never cached.
    [Fact]
    public async Task A_member_shows_a_grouped_checksummed_join_code_that_is_not_cached()
    {
        var member = Node("a");
        var client = await member.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/factory/join-code")).StatusCode); // not yet a member
        await client.PostAsJsonAsync("/api/factory", new { name = "Studio" });

        var response = await client.GetAsync("/api/factory/join-code");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var code = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("joinCode").GetString()!;
        Assert.Matches("^[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{1,4})+$", code);
        Assert.True(JoinCode.TryDecode(code, out var name, out var secret));
        Assert.Equal("Studio", name);
        Assert.Equal(Assert.Single(member.Secrets.FactorySecrets).Value, secret);
        Assert.DoesNotContain(member.Logs.Messages, m => m.Contains(code) || m.Contains(code.Replace("-", "")));
    }

    // L2-005 AC2: a node that enters the code joins, and both list each other as online within 5 s.
    [Fact]
    public async Task A_node_that_enters_the_code_joins_and_is_online_on_every_member_within_five_seconds()
    {
        var (a, code) = await Member("a");
        var b = Node("b");
        var c = Node("c");
        Assert.Equal(HttpStatusCode.OK, (await Join(b, code)).StatusCode);

        var response = await Join(c, code);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var factoryId = a.Services.GetRequiredService<CurrentFactory>().Membership!.FactoryId;
        Assert.Equal(factoryId, body.GetProperty("factoryId").GetGuid());
        Assert.Equal("Studio", body.GetProperty("name").GetString());
        Assert.Equal(a.Secrets.FactorySecrets.Single().Value, c.Secrets.FactorySecrets.Single().Value); // stored as L2-004 does

        await Advance(TimeSpan.FromSeconds(5));
        Assert.Equal("online", await StatusOn(a, c));
        Assert.Equal("online", await StatusOn(b, c));
        Assert.Equal("online", await StatusOn(c, a));
    }

    // L2-005 AC3: a code with any one character changed is refused as join-code-invalid, and the node does not join.
    [Fact]
    public async Task A_code_with_one_character_changed_is_refused()
    {
        var (_, code) = await Member("a");
        var b = Node("b");
        var index = code.IndexOf('-') + 3;
        var changed = code[..index] + (code[index] == 'Z' ? 'Y' : 'Z') + code[(index + 1)..];

        var response = await Join(b, changed);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("join-code-invalid", problem.GetProperty("code").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty("joinCode", out _));
        Assert.Null(b.Services.GetRequiredService<CurrentFactory>().Membership);
        Assert.Empty(b.Secrets.FactorySecrets);
    }

    // L2-005 AC3: the checksum catches every single-character change.
    [Fact]
    public void Every_single_character_change_is_detected()
    {
        var code = JoinCode.Encode("Studio", Enumerable.Range(0, 32).Select(i => (byte)(i * 7)).ToArray());
        const string alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        for (var i = 0; i < code.Length; i++)
        {
            if (code[i] == '-') continue;
            foreach (var c in alphabet.Where(c => c != code[i]))
                Assert.False(JoinCode.TryDecode(code[..i] + c + code[(i + 1)..], out _, out _), $"{c} at {i} was not detected");
        }
    }

    // L2-005: decoding forgives case, spaces and the look-alike letters O, I and L.
    [Fact]
    public void Decoding_ignores_case_spaces_and_look_alike_letters()
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        var code = JoinCode.Encode("Café ☕", secret);
        var typed = code.ToLowerInvariant().Replace("-", " ").Replace('0', 'o').Replace('1', 'l');

        Assert.True(JoinCode.TryDecode(typed, out var name, out var decoded));
        Assert.Equal("Café ☕", name);
        Assert.Equal(secret, decoded);
        Assert.False(JoinCode.TryDecode("", out _, out _));
        Assert.False(JoinCode.TryDecode("UUUU-UUUU", out _, out _)); // U is not in the alphabet
    }

    // L2-005 AC4: a valid code joins even when no member is online.
    [Fact]
    public async Task A_valid_code_joins_with_no_member_online()
    {
        var code = JoinCode.Encode("Remote", RandomNumberGenerator.GetBytes(32));
        var b = Node("b");

        var response = await Join(b, code);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Remote", b.Services.GetRequiredService<CurrentFactory>().Membership!.Name);
        Assert.Empty(await b.CreateClient().GetFromJsonAsync<List<JsonElement>>("/api/peers") ?? []);
    }

    // L2-005: a node already in a factory gets 409.
    [Fact]
    public async Task A_member_cannot_join_another_factory()
    {
        var (a, _) = await Member("a");

        var response = await Join(a, JoinCode.Encode("Other", RandomNumberGenerator.GetBytes(32)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // L2-005 AC5: after 5 failures in 60 s, the 6th attempt gets 429 with Retry-After, even with a valid code.
    [Fact]
    public async Task Five_failed_attempts_in_a_minute_lock_joining_with_retry_after()
    {
        var b = Node("b");
        var valid = JoinCode.Encode("Studio", RandomNumberGenerator.GetBytes(32));
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Join(b, "ABCD-EFGH")).StatusCode);
            _time.Advance(TimeSpan.FromSeconds(5));
        }

        var sixth = await Join(b, valid);

        Assert.Equal((HttpStatusCode)429, sixth.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(35), sixth.Headers.RetryAfter?.Delta); // the first failure is 25 s old
        Assert.Null(b.Services.GetRequiredService<CurrentFactory>().Membership);

        _time.Advance(TimeSpan.FromSeconds(36));
        Assert.Equal(HttpStatusCode.OK, (await Join(b, valid)).StatusCode);
    }

    // L2-005: a body that is not a join code is refused as join-code-invalid.
    [Fact]
    public async Task A_malformed_body_is_refused_as_join_code_invalid()
    {
        var b = Node("b");
        var client = await b.CreateSessionClientAsync();

        var response = await client.PostAsync("/api/factory/join", new StringContent("{\"joinCode\":7}", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("join-code-invalid", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }
}
