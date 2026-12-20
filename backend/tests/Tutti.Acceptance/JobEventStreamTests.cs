// Traces to: L2-070, L2-053 AC2 (regression)
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>A client follows one of its jobs live over Server-Sent Events (L2-070).</summary>
public sealed class JobEventStreamTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    private readonly List<IDisposable> _open = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var d in _open) d.Dispose();
        await _node.DisposeAsync();
    }

    private LedgerStore Store => _node.Services.GetRequiredService<LedgerStore>();

    /// <summary>A client token's raw value and id, made in the owner's session.</summary>
    internal static async Task<(string Token, Guid Id)> TokenAsync(TestNode node, string name)
    {
        var session = await node.CreateSessionClientAsync();
        var created = await (await session.PostAsJsonAsync("/api/client-tokens", new { name })).Content.ReadFromJsonAsync<JsonElement>();
        return (created.GetProperty("token").GetString()!, created.GetProperty("id").GetGuid());
    }

    internal static HttpClient Bearer(TestNode node, string token)
    {
        var http = node.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    internal static async Task<Guid> SubmitAsync(HttpClient http)
    {
        var response = await http.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement", ["title"] = "Export invoices", ["prompt"] = $"Export the invoices {Guid.NewGuid()}",
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    internal static Task<HttpResponseMessage> OpenAsync(HttpClient http, string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        return http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
    }

    private async Task<SseReader> FollowAsync(HttpClient http, string url)
    {
        var response = await OpenAsync(http, url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reader = new SseReader(await response.Content.ReadAsStreamAsync());
        _open.Add(reader);
        _open.Add(response);
        return reader;
    }

    private async Task SetAcceptingAsync(bool accepting) =>
        (await (await _node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = accepting }))
        .EnsureSuccessStatusCode();

    private static JsonElement Data(string data) => JsonDocument.Parse(data).RootElement;

    /// <summary>The next event that is not a keep-alive comment or an output line (L2-071 has its own tests).</summary>
    private static async Task<(string Name, JsonElement Data)> NextEventAsync(SseReader reader)
    {
        while (true)
        {
            var (name, data) = await reader.NextAsync();
            if (!name.StartsWith(':') && name != "output") return (name, data.Length == 0 ? default : Data(data));
        }
    }

    /// <summary>Holds the agent until <c>release</c> completes, then prints "done".</summary>
    private TaskCompletionSource HoldAgent()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _node.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            await release.Task.WaitAsync(ct);
            return (["done"], new AgentRunResult(0, false));
        };
        return release;
    }

    // L2-070 AC1: Queued at once; Running on the computer within 1 s of the claim; the final status with the result; end; closed.
    [Fact]
    public async Task A_client_follows_its_job_from_queued_to_its_result()
    {
        await _node.InstallFakeAgentAsync();
        var release = HoldAgent();
        await SetAcceptingAsync(false);
        var (token, _) = await TokenAsync(_node, "Invoice bot");
        var bot = Bearer(_node, token);
        var id = await SubmitAsync(bot);

        var stream = await FollowAsync(bot, $"/api/jobs/{id}/events");
        var (name, queued) = await NextEventAsync(stream);
        Assert.Equal("status", name);
        Assert.Equal("Queued", queued.GetProperty("status").GetString());
        Assert.Equal(id, queued.GetProperty("jobId").GetGuid());
        Assert.False(string.IsNullOrEmpty(stream.Id));
        var firstId = stream.Id;

        await SetAcceptingAsync(true);
        await TestNode.Eventually(() => Store.GetJob(id)?.Status == JobStatus.Running);
        var claimed = Stopwatch.StartNew();
        // Turning Accept jobs on changes why the job waits, so another Queued event may come first (L2-069).
        (name, var running) = await NextEventAsync(stream);
        while (running.GetProperty("status").GetString() == "Queued") (name, running) = await NextEventAsync(stream);
        Assert.True(claimed.ElapsedMilliseconds < 1000, $"took {claimed.ElapsedMilliseconds} ms");
        Assert.Equal("status", name);
        Assert.Equal("Running", running.GetProperty("status").GetString());
        Assert.Equal(_node.Services.GetRequiredService<Tutti.Node.Settings.NodeSettingsStore>().Current.Name, running.GetProperty("computer").GetString());
        Assert.Equal(1, running.GetProperty("attempt").GetInt32());
        Assert.NotEqual(firstId, stream.Id);

        release.SetResult();
        (name, var done) = await NextEventAsync(stream);
        Assert.Equal("status", name);
        Assert.Equal("Succeeded", done.GetProperty("status").GetString());
        Assert.Equal("done", done.GetProperty("result").GetProperty("output").GetString());
        Assert.Equal("end", (await NextEventAsync(stream)).Name);
        await Assert.ThrowsAsync<EndOfStreamException>(() => stream.NextAsync());
    }

    // L2-070 AC1: a job that has already finished gives its final status and end at once.
    [Fact]
    public async Task A_finished_job_sends_its_result_and_end()
    {
        await _node.InstallFakeAgentAsync();
        var (token, _) = await TokenAsync(_node, "Invoice bot");
        var bot = Bearer(_node, token);
        var id = await SubmitAsync(bot);
        await TestNode.Eventually(() => Store.GetJob(id)?.Status == JobStatus.Succeeded);

        var stream = await FollowAsync(bot, $"/api/jobs/{id}/events");

        var (name, data) = await NextEventAsync(stream);
        Assert.Equal("Succeeded", data.GetProperty("status").GetString());
        Assert.Equal("end", (await NextEventAsync(stream)).Name);
    }

    // L2-070 AC2: the token in the address works on the stream, and nowhere else.
    [Fact]
    public async Task A_browser_puts_the_token_in_the_stream_address()
    {
        await SetAcceptingAsync(false);
        var (token, _) = await TokenAsync(_node, "Phone app");
        var id = await SubmitAsync(Bearer(_node, token));
        var anonymous = _node.CreateClient();

        var stream = await FollowAsync(anonymous, $"/api/jobs/{id}/events?access_token={token}");
        Assert.Equal("Queued", (await NextEventAsync(stream)).Data.GetProperty("status").GetString());

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/jobs?access_token={token}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/jobs/{id}/events?access_token={token}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await OpenAsync(anonymous, $"/api/jobs/{id}/events?access_token=tutti_not_a_real_token")).StatusCode);
    }

    // L2-070 AC3: a keep-alive comment after 20 s without changes; the stream's headers.
    [Fact]
    public async Task An_idle_stream_keeps_alive_every_20_seconds()
    {
        await SetAcceptingAsync(false);
        var (token, _) = await TokenAsync(_node, "Invoice bot");
        var bot = Bearer(_node, token);
        var id = await SubmitAsync(bot);
        var response = await OpenAsync(bot, $"/api/jobs/{id}/events");
        _open.Add(response);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        var stream = new SseReader(await response.Content.ReadAsStreamAsync());
        _open.Add(stream);
        Assert.Equal("status", (await stream.NextAsync()).Name);

        var next = stream.NextAsync();
        await Task.Delay(100);
        Assert.False(next.IsCompleted);
        _node.Services.GetRequiredService<FakeTimeProvider>().Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(": keepalive", (await next).Name);
    }

    // L2-070 AC4: another client's job, or the owner's, does not exist for this client.
    [Fact]
    public async Task Another_clients_job_has_no_stream()
    {
        var (mine, _) = await TokenAsync(_node, "Invoice bot");
        var (theirs, _) = await TokenAsync(_node, "Release bot");
        var id = await SubmitAsync(Bearer(_node, theirs));
        var owners = await SubmitAsync(await _node.CreateSessionClientAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync(Bearer(_node, mine), $"/api/jobs/{id}/events")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync(Bearer(_node, mine), $"/api/jobs/{owners}/events")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await OpenAsync(Bearer(_node, mine), $"/api/jobs/{Guid.NewGuid()}/events")).StatusCode);
    }

    // L2-070: the owner's session follows any job.
    [Fact]
    public async Task The_owner_follows_any_job()
    {
        await SetAcceptingAsync(false);
        var (token, _) = await TokenAsync(_node, "Invoice bot");
        var id = await SubmitAsync(Bearer(_node, token));

        var stream = await FollowAsync(await _node.CreateSessionClientAsync(), $"/api/jobs/{id}/events");

        Assert.Equal("Queued", (await NextEventAsync(stream)).Data.GetProperty("status").GetString());
    }

    // L2-070 AC5: Tutti offers no WebSocket.
    [Fact]
    public async Task A_websocket_upgrade_is_not_accepted()
    {
        var (token, _) = await TokenAsync(_node, "Invoice bot");
        var bot = Bearer(_node, token);
        var id = await SubmitAsync(bot);
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/jobs/{id}/events");
        request.Headers.Connection.Add("Upgrade");
        request.Headers.Upgrade.Add(new ProductHeaderValue("websocket"));
        request.Headers.Add("Sec-WebSocket-Version", "13");
        request.Headers.Add("Sec-WebSocket-Key", Convert.ToBase64String(Guid.NewGuid().ToByteArray()));

        var response = await bot.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);

        Assert.NotEqual(HttpStatusCode.SwitchingProtocols, response.StatusCode);
    }

    // L2-070 AC6: at most 20 open streams per token.
    [Fact]
    public async Task A_token_holds_at_most_20_streams()
    {
        await SetAcceptingAsync(false);
        var (token, _) = await TokenAsync(_node, "Invoice bot");
        var bot = Bearer(_node, token);
        var id = await SubmitAsync(bot);
        for (var i = 0; i < 20; i++) Assert.Equal("status", (await NextEventAsync(await FollowAsync(bot, $"/api/jobs/{id}/events"))).Name);

        var refused = await OpenAsync(bot, $"/api/jobs/{id}/events");

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        var (other, _) = await TokenAsync(_node, "Release bot");
        var theirs = await SubmitAsync(Bearer(_node, other));
        Assert.Equal(HttpStatusCode.OK, (await OpenAsync(Bearer(_node, other), $"/api/jobs/{theirs}/events")).StatusCode);
    }

    // L2-070 AC6: a closed stream frees its place.
    [Fact]
    public async Task A_closed_stream_frees_its_place()
    {
        await SetAcceptingAsync(false);
        var (token, _) = await TokenAsync(_node, "Invoice bot");
        var bot = Bearer(_node, token);
        var id = await SubmitAsync(bot);
        var responses = new List<HttpResponseMessage>();
        for (var i = 0; i < 20; i++) responses.Add(await OpenAsync(bot, $"/api/jobs/{id}/events"));

        responses[0].Dispose();

        await TestNode.Eventually(() => OpenAsync(bot, $"/api/jobs/{id}/events").Result is { StatusCode: HttpStatusCode.OK } r && Keep(r));
        foreach (var r in responses) r.Dispose();
    }

    private bool Keep(HttpResponseMessage response)
    {
        _open.Add(response);
        return true;
    }

    // L2-070 AC7: revoking the token closes its streams within 1 s.
    [Fact]
    public async Task Revoking_the_token_closes_its_streams()
    {
        await SetAcceptingAsync(false);
        var (token, tokenId) = await TokenAsync(_node, "Invoice bot");
        var bot = Bearer(_node, token);
        var id = await SubmitAsync(bot);
        var stream = await FollowAsync(bot, $"/api/jobs/{id}/events");
        await NextEventAsync(stream);

        var revoked = Stopwatch.StartNew();
        (await (await _node.CreateSessionClientAsync()).DeleteAsync($"/api/client-tokens/{tokenId}")).EnsureSuccessStatusCode();

        await Assert.ThrowsAsync<EndOfStreamException>(() => stream.NextAsync(timeoutMs: 1000));
        Assert.True(revoked.ElapsedMilliseconds < 1000, $"took {revoked.ElapsedMilliseconds} ms");
    }

    // L2-070 AC8: the token in the address never reaches the logs; the address is logged with it masked.
    [Fact]
    public async Task The_token_in_the_address_is_not_logged()
    {
        await SetAcceptingAsync(false);
        var (token, _) = await TokenAsync(_node, "Phone app");
        var id = await SubmitAsync(Bearer(_node, token));

        var stream = await FollowAsync(_node.CreateClient(), $"/api/jobs/{id}/events?access_token={token}");
        await NextEventAsync(stream);

        var logs = _node.Logs.Messages.ToArray();
        Assert.DoesNotContain(logs, m => m.Contains(token, StringComparison.Ordinal));
        Assert.Contains(logs, m => m.Contains($"/api/jobs/{id}/events?access_token=[REDACTED]", StringComparison.Ordinal));
    }

    // L2-053 AC2 (regression): without Accept: text/event-stream the route still gives the JSON history.
    [Fact]
    public async Task Without_the_stream_header_the_route_gives_the_history()
    {
        var (token, _) = await TokenAsync(_node, "Invoice bot");
        var bot = Bearer(_node, token);
        var id = await SubmitAsync(bot);

        var history = await bot.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}/events");

        Assert.Equal(JsonValueKind.Array, history.ValueKind);
        Assert.Equal("JobCreated", history[0].GetProperty("type").GetString());
    }
}

/// <summary>L2-070: changes made anywhere in the factory reach the stream; the job runs on a peer.</summary>
public sealed class JobEventStreamReplicationTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private readonly List<IDisposable> _open = [];
    private static readonly Tutti.Node.Factory.FactoryMembership Studio =
        new(Guid.NewGuid(), "Studio", System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    public JobEventStreamReplicationTests() => _network = new SimulatedNetwork(_time, seed: 70);

    public async ValueTask DisposeAsync()
    {
        foreach (var d in _open) d.Dispose();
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
        for (var moved = 0; !task.IsCompleted; moved += stepMs)
        {
            await Task.Delay(2);
            if (task.IsCompleted) break;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
        }
        return await task;
    }

    private static async Task<(string Name, JsonElement Data)> NextEventAsync(SseReader reader)
    {
        while (true)
        {
            var (name, data) = await reader.NextAsync(timeoutMs: 30_000);
            if (!name.StartsWith(':') && name != "output") return (name, data.Length == 0 ? default : JsonDocument.Parse(data).RootElement);
        }
    }

    [Fact]
    public async Task A_job_running_on_a_peer_shows_that_computer()
    {
        var a = Node("a");
        var b = Node("b");
        await Drive(Task.Run(async () =>
        {
            while (!a.Services.GetRequiredService<Tutti.Node.Presence.PeerTable>().Snapshot().Any(p => p.Status == Tutti.Node.Presence.PeerStatus.Online))
                await Task.Delay(5);
            return true;
        }));
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        b.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            await release.Task.WaitAsync(ct);
            return (["done"], new AgentRunResult(0, false));
        };
        await b.InstallFakeAgentAsync();
        var (token, _) = await JobEventStreamTests.TokenAsync(a, "Invoice bot");
        var bot = JobEventStreamTests.Bearer(a, token);
        var id = await JobEventStreamTests.SubmitAsync(bot);
        var response = await JobEventStreamTests.OpenAsync(bot, $"/api/jobs/{id}/events");
        var stream = new SseReader(await response.Content.ReadAsStreamAsync());
        _open.Add(stream);
        _open.Add(response);
        Assert.Equal("Queued", (await NextEventAsync(stream)).Data.GetProperty("status").GetString());

        (await (await b.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();

        var (name, running) = await Drive(NextEventAsync(stream));
        while (running.GetProperty("status").GetString() == "Queued") (name, running) = await Drive(NextEventAsync(stream));
        Assert.Equal("Running", running.GetProperty("status").GetString());
        Assert.Equal(b.Services.GetRequiredService<Tutti.Node.Settings.NodeSettingsStore>().Current.Name, running.GetProperty("computer").GetString());
        release.SetResult();
        (name, var done) = await Drive(NextEventAsync(stream));
        Assert.Equal("Succeeded", done.GetProperty("status").GetString());
        Assert.Equal("end", (await Drive(NextEventAsync(stream))).Name);
    }
}
