// Traces to: L2-068, L2-021
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Storage;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>A client's Idempotency-Key gets one job, however often the request is sent (slice 105).</summary>
public sealed class IdempotencyKeyTests : IAsyncDisposable
{
    private readonly TestNode _node = new();

    public ValueTask DisposeAsync() => _node.DisposeAsync();

    /// <summary>The token of a new client named <paramref name="name"/> on <paramref name="node"/>.</summary>
    internal static async Task<string> TokenAsync(TestNode node, string name)
    {
        var session = await node.CreateSessionClientAsync();
        var created = await (await session.PostAsJsonAsync("/api/client-tokens", new { name })).Content.ReadFromJsonAsync<JsonElement>();
        return created.GetProperty("token").GetString()!;
    }

    internal static HttpClient Client(TestNode node, string token)
    {
        var http = node.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    internal static string Draft(string prompt = "Export the March invoices") =>
        new JsonObject { ["kind"] = "implement", ["title"] = "Export invoices", ["prompt"] = prompt }.ToJsonString();

    internal static Task<HttpResponseMessage> PostAsync(HttpClient http, string body, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/jobs") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (key is not null) request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        return http.SendAsync(request);
    }

    private static async Task<JsonElement> Accepted(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static bool Replayed(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Idempotency-Replayed", out var values) && values.Single() == "true";

    private LedgerStore Store => _node.Services.GetRequiredService<LedgerStore>();

    /// <summary>How many jobs this computer has: every status, as the owner lists them.</summary>
    private int CreatedCount() =>
        _node.CreateSessionClientAsync().Result.GetFromJsonAsync<JsonElement>("/api/jobs?limit=200").Result.GetProperty("total").GetInt32();

    // L2-068 AC1: the same key and draft again, even after the job succeeded, answers the first job.
    [Fact]
    public async Task The_same_key_and_draft_again_returns_the_first_job_even_after_it_succeeded()
    {
        await _node.InstallFakeAgentAsync();
        var bot = Client(_node, await TokenAsync(_node, "Invoice bot"));

        var first = await PostAsync(bot, Draft(), "inv-2041");
        var id = (await Accepted(first)).GetProperty("jobId").GetGuid();
        Assert.False(Replayed(first));
        await TestNode.Eventually(() => Store.GetJob(id)!.Status == JobStatus.Succeeded);

        var again = await PostAsync(bot, Draft(), "inv-2041");

        var body = await Accepted(again);
        Assert.Equal(id, body.GetProperty("jobId").GetGuid());
        Assert.True(body.GetProperty("deduplicated").GetBoolean());
        Assert.Equal("Succeeded", body.GetProperty("status").GetString());
        Assert.True(Replayed(again));
        Assert.Equal(1, CreatedCount());
    }

    // L2-068 AC2: ten identical requests at the same moment make one job.
    [Fact]
    public async Task Ten_requests_at_once_with_one_key_make_one_job()
    {
        var bot = Client(_node, await TokenAsync(_node, "Invoice bot"));

        var answers = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => PostAsync(bot, Draft(), "inv-2041")));

        var ids = new List<Guid>();
        foreach (var answer in answers) ids.Add((await Accepted(answer)).GetProperty("jobId").GetGuid());
        Assert.Single(ids.Distinct());
        Assert.Equal(1, CreatedCount());
        Assert.Equal(9, answers.Count(Replayed));
        Assert.Equal(10, Store.GetJob(ids[0])!.ReceivedAt!.Count);
    }

    // L2-068 AC3: the same key with another draft is refused, and no job is made.
    [Fact]
    public async Task The_same_key_with_another_draft_is_refused()
    {
        var bot = Client(_node, await TokenAsync(_node, "Invoice bot"));
        await Accepted(await PostAsync(bot, Draft(), "inv-2041"));

        var response = await PostAsync(bot, Draft("Export the April invoices"), "inv-2041");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("idempotency-key-reused", problem.GetProperty("code").GetString());
        Assert.Equal(1, CreatedCount());
    }

    // L2-068 AC4: two clients' keys never clash.
    [Fact]
    public async Task Another_client_with_the_same_key_gets_its_own_job()
    {
        var invoice = Client(_node, await TokenAsync(_node, "Invoice bot"));
        var report = Client(_node, await TokenAsync(_node, "Report bot"));
        var first = (await Accepted(await PostAsync(invoice, Draft(), "inv-2041"))).GetProperty("jobId").GetGuid();

        var response = await PostAsync(report, Draft(), "inv-2041");

        var body = await Accepted(response);
        Assert.NotEqual(first, body.GetProperty("jobId").GetGuid());
        Assert.False(Replayed(response));
        Assert.Equal("Report bot", Store.GetJob(body.GetProperty("jobId").GetGuid())!.Client!.Name);
    }

    // L2-068 AC5: a key first used more than 24 h ago makes a new job.
    [Fact]
    public async Task A_key_older_than_24_hours_makes_a_new_job()
    {
        var bot = Client(_node, await TokenAsync(_node, "Invoice bot"));
        var first = (await Accepted(await PostAsync(bot, Draft(), "inv-2041"))).GetProperty("jobId").GetGuid();
        // Cancelled, so the draft's own deduplication (L2-021) cannot return it either.
        await (await _node.CreateSessionClientAsync()).PostAsync($"/api/jobs/{first}/cancel", null);

        // The key was first used 24 h and 1 minute ago.
        var then = DateTimeOffset.UtcNow - TimeSpan.FromHours(24) - TimeSpan.FromMinutes(1);
        using (var connection = _node.Services.GetRequiredService<NodeDatabase>().Open())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE idempotency_keys SET created_at = $then";
            command.Parameters.AddWithValue("$then", then.ToUnixTimeMilliseconds());
            Assert.Equal(1, command.ExecuteNonQuery());
        }

        var response = await PostAsync(bot, Draft(), "inv-2041");

        var body = await Accepted(response);
        Assert.NotEqual(first, body.GetProperty("jobId").GetGuid());
        Assert.False(Replayed(response));
    }

    // L2-068 AC5: keys survive a restart.
    [Fact]
    public async Task A_key_is_kept_across_a_restart()
    {
        var data = TestNode.NewDataDirectory();
        string token;
        Guid first;
        await using (var node = TestNode.WithData(data))
        {
            token = await TokenAsync(node, "Invoice bot");
            first = (await Accepted(await PostAsync(Client(node, token), Draft(), "inv-2041"))).GetProperty("jobId").GetGuid();
        }

        await using var again = TestNode.WithData(data);
        var response = await PostAsync(Client(again, token), Draft(), "inv-2041");

        Assert.Equal(first, (await Accepted(response)).GetProperty("jobId").GetGuid());
        Assert.True(Replayed(response));
    }

    // L2-068 AC6: a key that is too long or has a space is refused.
    [Theory]
    [InlineData(129)]
    [InlineData(-1)]
    public async Task A_malformed_key_is_refused(int length)
    {
        var bot = Client(_node, await TokenAsync(_node, "Invoice bot"));
        var key = length > 0 ? new string('k', length) : "inv 2041";

        var response = await PostAsync(bot, Draft(), key);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("Idempotency-Key", out _));
        Assert.Equal(0, CreatedCount());
    }

    [Fact]
    public async Task A_key_of_128_allowed_characters_is_accepted()
    {
        var bot = Client(_node, await TokenAsync(_node, "Invoice bot"));
        var key = ("AZaz09._:-" + new string('k', 128))[..128];

        Assert.Equal(HttpStatusCode.Accepted, (await PostAsync(bot, Draft(), key)).StatusCode);
    }

    // L2-068 AC7: the job carries its key and each arrival; the list row says how many times it was sent.
    [Fact]
    public async Task The_job_shows_its_key_and_each_arrival()
    {
        var bot = Client(_node, await TokenAsync(_node, "Invoice bot"));
        var id = (await Accepted(await PostAsync(bot, Draft(), "inv-2041"))).GetProperty("jobId").GetGuid();
        await Accepted(await PostAsync(bot, Draft(), "inv-2041"));

        var session = await _node.CreateSessionClientAsync();
        var detail = await session.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        Assert.Equal("inv-2041", detail.GetProperty("idempotencyKey").GetString());
        Assert.Equal(2, detail.GetProperty("receivedAt").GetArrayLength());
        var row = (await session.GetFromJsonAsync<JsonElement>("/api/jobs")).GetProperty("items").EnumerateArray().Single(j => j.GetProperty("jobId").GetGuid() == id);
        Assert.Equal(2, row.GetProperty("received").GetInt32());
        var events = await session.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}/events");
        Assert.Single(events.EnumerateArray(), e => e.GetProperty("type").GetString() == "JobKeyReceived");
    }

    // A job sent once has no "received" count, and the key from the app session is not used (out of scope).
    [Fact]
    public async Task A_job_sent_once_has_no_count_and_the_app_ignores_keys()
    {
        var session = await _node.CreateSessionClientAsync();
        var a = (await Accepted(await PostAsync(session, Draft("one"), "app-1"))).GetProperty("jobId").GetGuid();
        var b = (await Accepted(await PostAsync(session, Draft("two"), "app-1"))).GetProperty("jobId").GetGuid();

        Assert.NotEqual(a, b);
        var row = (await session.GetFromJsonAsync<JsonElement>("/api/jobs")).GetProperty("items").EnumerateArray().First(j => j.GetProperty("jobId").GetGuid() == a);
        Assert.False(row.TryGetProperty("received", out _));
        Assert.Null(Store.GetJob(a)!.IdempotencyKey);
    }
}

/// <summary>L2-068 AC7 on a peer: the key and both arrivals reach every computer.</summary>
public sealed class IdempotencyKeyReplicationTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public IdempotencyKeyReplicationTests() => _network = new SimulatedNetwork(_time, seed: 68);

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

    private async Task Drive(Func<bool> condition, int maxMs = 30_000)
    {
        var moved = 0;
        while (!condition())
        {
            await Task.Delay(100);
            if (condition()) break;
            _time.Advance(TimeSpan.FromMilliseconds(20));
            moved += 20;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
        }
    }

    [Fact]
    public async Task A_peer_shows_the_key_and_both_arrivals()
    {
        var (a, b) = (Node("a"), Node("b"));
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)
            && b.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online));
        var bot = IdempotencyKeyTests.Client(a, await IdempotencyKeyTests.TokenAsync(a, "Invoice bot"));

        var first = await IdempotencyKeyTests.PostAsync(bot, IdempotencyKeyTests.Draft(), "inv-2041");
        var id = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        _time.Advance(TimeSpan.FromSeconds(4));
        JobState? On(TestNode n) => n.Services.GetRequiredService<LedgerStore>().GetJob(id);
        await Drive(() => On(b) is not null);
        var sent = _time.GetUtcNow();
        (await IdempotencyKeyTests.PostAsync(bot, IdempotencyKeyTests.Draft(), "inv-2041")).EnsureSuccessStatusCode();

        await _time.DriveSettled(() => On(b)?.ReceivedAt?.Count == 2);
        Assert.True(_time.GetUtcNow() - sent < TimeSpan.FromSeconds(1), $"took {(_time.GetUtcNow() - sent).TotalMilliseconds} ms of node time");
        Assert.Equal("inv-2041", On(b)!.IdempotencyKey);
        Assert.Equal(On(a)!.ReceivedAt, On(b)!.ReceivedAt);
        Assert.True(On(b)!.ReceivedAt![1] - On(b)!.ReceivedAt![0] >= TimeSpan.FromSeconds(4));
    }
}
