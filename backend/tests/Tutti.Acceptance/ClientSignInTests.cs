// Traces to: L2-060, L2-047, L2-048
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>A client program signs in with its token on every request (L2-060).</summary>
public class ClientSignInTests
{
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    /// <summary>A token-shaped value that no node made, built at run time so the source holds no token literal.</summary>
    private static string MadeUpToken() => "tutti" + "_" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static async Task<(Guid Id, string Token)> CreateToken(TestNode node, string name = "Invoice bot")
    {
        var session = await node.CreateSessionClientAsync();
        var body = await (await session.PostAsJsonAsync("/api/client-tokens", new { name })).Content.ReadFromJsonAsync<JsonElement>();
        return (body.GetProperty("id").GetGuid(), body.GetProperty("token").GetString()!);
    }

    private static HttpClient Bearer(TestNode node, string token)
    {
        var client = node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> LastUsed(TestNode node, Guid id)
    {
        var list = await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/client-tokens");
        var item = list.EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == id);
        return item.TryGetProperty("lastUsedAt", out var at) ? at : default;
    }

    // L2-060 AC1: a valid token, no cookie: 200 with the client's id and name, and Settings shows it as used.
    [Fact]
    public async Task A_valid_token_signs_the_client_in_and_marks_it_used()
    {
        await using var node = new TestNode();
        var (id, token) = await CreateToken(node);
        var time = node.Services.GetRequiredService<FakeTimeProvider>();

        var response = await Bearer(node, token).GetAsync("/api/client");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, body.GetProperty("id").GetGuid());
        Assert.Equal("Invoice bot", body.GetProperty("name").GetString());
        Assert.Equal(time.GetUtcNow().ToUnixTimeMilliseconds(), (await LastUsed(node, id)).GetDateTimeOffset().ToUnixTimeMilliseconds());
        // An open Settings page hears about it at once.
        Assert.Contains(node.Services.GetRequiredService<FakeRealtimeNotifier>().Published, s => s.Contains("client-tokens"));
    }

    // L2-060: lastUsedAt is written at most once a minute.
    [Fact]
    public async Task Last_used_is_written_at_most_once_a_minute()
    {
        await using var node = new TestNode();
        var (id, token) = await CreateToken(node);
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var client = Bearer(node, token);
        await client.GetAsync("/api/client");
        var first = (await LastUsed(node, id)).GetDateTimeOffset();

        time.Advance(TimeSpan.FromSeconds(30));
        await client.GetAsync("/api/client");
        Assert.Equal(first, (await LastUsed(node, id)).GetDateTimeOffset());

        time.Advance(TimeSpan.FromSeconds(31));
        await client.GetAsync("/api/client");
        Assert.Equal(time.GetUtcNow().ToUnixTimeMilliseconds(), (await LastUsed(node, id)).GetDateTimeOffset().ToUnixTimeMilliseconds());
    }

    // L2-060 AC2: no token, or one the node did not make.
    [Fact]
    public async Task No_token_gets_401_with_a_bearer_challenge()
    {
        await using var node = new TestNode();

        var response = await node.CreateClient().GetAsync("/api/client");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer realm=\"tutti\"", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task The_owner_session_is_not_a_client()
    {
        await using var node = new TestNode();

        var response = await (await node.CreateSessionClientAsync()).GetAsync("/api/client");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("made-up")]
    [InlineData("malformed")]
    [InlineData("basic")]
    public async Task An_unknown_or_malformed_token_gets_401_invalid_token(string kind)
    {
        await using var node = new TestNode();
        await CreateToken(node);
        var client = node.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", kind switch
        {
            "made-up" => $"Bearer {MadeUpToken()}",
            "malformed" => "Bearer not-a-token",
            _ => "Basic dXNlcjpwYXNz",
        });

        var response = await client.GetAsync("/api/client");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer realm=\"tutti\", error=\"invalid_token\"", response.Headers.WwwAuthenticate.ToString());
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("This token is not valid. Ask the owner of the computer for a new one.", problem.GetProperty("detail").GetString());
    }

    // L2-060 AC3: 10 failed checks from one address within 60 s, then 429 for 60 s, even with a valid token.
    [Fact]
    public async Task Ten_failed_checks_lock_the_address_out_for_a_minute()
    {
        await using var node = new TestNode();
        var (_, token) = await CreateToken(node);
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var wrong = Bearer(node, MadeUpToken());
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await wrong.GetAsync("/api/client")).StatusCode);
            time.Advance(TimeSpan.FromSeconds(1));
        }

        var locked = await Bearer(node, token).GetAsync("/api/client");

        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        var retry = locked.Headers.RetryAfter?.Delta;
        Assert.NotNull(retry);
        Assert.InRange(retry!.Value.TotalSeconds, 1, 60);

        time.Advance(retry.Value);
        Assert.Equal(HttpStatusCode.OK, (await Bearer(node, token).GetAsync("/api/client")).StatusCode);
    }

    [Fact]
    public async Task Failed_checks_spread_over_more_than_a_minute_do_not_lock_out()
    {
        await using var node = new TestNode();
        var (_, token) = await CreateToken(node);
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var wrong = Bearer(node, MadeUpToken());
        for (var i = 0; i < 10; i++)
        {
            await wrong.GetAsync("/api/client");
            time.Advance(TimeSpan.FromSeconds(7));
        }

        Assert.Equal(HttpStatusCode.OK, (await Bearer(node, token).GetAsync("/api/client")).StatusCode);
    }

    // L2-060 AC4: a token reaches only the client routes; nothing else answers it, and nothing changes.
    [Theory]
    [InlineData("GET", "/api/node/settings")]
    [InlineData("GET", "/api/peers")]
    [InlineData("POST", "/api/factory/leave")]
    [InlineData("GET", "/api/events")]
    [InlineData("PUT", "/api/node/settings")]
    public async Task A_token_is_refused_outside_the_client_routes(string method, string path)
    {
        await using var node = new TestNode();
        node.JoinFactory(Studio);
        var (_, token) = await CreateToken(node);

        var response = await Bearer(node, token).SendAsync(new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = method == "GET" ? null : JsonContent.Create(new { name = "taken over" }),
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Client tokens can't use this route", problem.GetProperty("title").GetString());
        Assert.Equal("Studio", node.Services.GetRequiredService<CurrentFactory>().Membership?.Name);
        var settings = await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/node/settings");
        Assert.NotEqual("taken over", settings.GetProperty("name").GetString());
    }

    // L2-060 AC5: the token alone decides; what the program says about itself does not.
    [Fact]
    public async Task The_user_agent_does_not_matter()
    {
        await using var node = new TestNode();
        var (_, token) = await CreateToken(node);
        var curl = Bearer(node, token);
        curl.DefaultRequestHeaders.UserAgent.ParseAdd("curl/8.7");
        var bare = Bearer(node, token);

        var a = await (await curl.GetAsync("/api/client")).Content.ReadAsStringAsync();
        var b = await (await bare.GetAsync("/api/client")).Content.ReadAsStringAsync();

        Assert.Equal(a, b);
    }

    // L2-060 AC6: an agent that prints a client token shows [REDACTED]; a failed sign-in logs no token.
    [Fact]
    public async Task Printed_client_tokens_are_redacted()
    {
        await using var node = new TestNode();
        var (_, token) = await CreateToken(node);
        await node.InstallFakeAgentAsync();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
            Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([$"using {token} now", "done"], new AgentRunResult(0, false)));
        var session = await node.CreateSessionClientAsync();
        var created = await session.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "test", ["title"] = "t", ["prompt"] = "p" });
        var jobId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var store = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(jobId)!.Status.IsTerminal());

        var output = await node.CreateClient().GetStringAsync($"/api/jobs/{jobId}/output");

        Assert.Equal("using [REDACTED] now\ndone\n", output);
        Assert.DoesNotContain(token, store.GetJob(jobId)!.Result!.Summary);
    }

    [Fact]
    public async Task A_failed_sign_in_logs_no_token()
    {
        await using var node = new TestNode();
        var sent = MadeUpToken();

        await Bearer(node, sent).GetAsync("/api/client");
        await Bearer(node, sent).GetAsync("/api/peers");

        Assert.DoesNotContain(node.Logs.Messages, m => m.Contains(sent) || m.Contains(sent["tutti_".Length..]));
    }

    // L2-047: a token request needs no CSRF token (a browser never sends the header by itself); the UI session still does.
    [Fact]
    public async Task A_token_request_skips_the_csrf_check_but_a_session_request_does_not()
    {
        await using var node = new TestNode();
        var (_, token) = await CreateToken(node);

        var withToken = await Bearer(node, token).PostAsJsonAsync("/api/factory/leave", new { });
        Assert.Equal("Client tokens can't use this route", (await withToken.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());

        var session = await node.CreateSessionClientAsync();
        session.DefaultRequestHeaders.Remove("X-CSRF-Token");
        var noCsrf = await session.PostAsJsonAsync("/api/client-tokens", new { name = "Sneaky" });
        Assert.Equal(HttpStatusCode.Forbidden, noCsrf.StatusCode);
        Assert.Equal("Missing or invalid CSRF token", (await noCsrf.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
    }
}
