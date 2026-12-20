// Traces to: L2-073 (AC1-AC4, AC6-AC8), L2-048
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>Signed callbacks when a client's job ends (L2-073), on one computer.</summary>
public sealed class CallbackTests : IAsyncDisposable
{
    internal const string Secret = "whsec-invoice-bot-0123456789";
    private readonly TestNode _node;
    private CallbackReceiver? _receiver;

    public CallbackTests() : this(new TestNode()) { }

    private CallbackTests(TestNode node) => _node = node;

    public async ValueTask DisposeAsync()
    {
        if (_receiver is not null) await _receiver.DisposeAsync();
        await _node.DisposeAsync();
    }

    private LedgerStore Store => _node.Services.GetRequiredService<LedgerStore>();

    private async Task<CallbackReceiver> ReceiverAsync() => _receiver ??= await CallbackReceiver.StartAsync();

    private async Task<(HttpClient Bot, Guid TokenId)> BotAsync()
    {
        await _node.InstallFakeAgentAsync();
        var (token, id) = await JobEventStreamTests.TokenAsync(_node, "Invoice bot");
        return (JobEventStreamTests.Bearer(_node, token), id);
    }

    internal static JsonObject Draft(string url, string secret = Secret, int maxAttempts = 3) => new()
    {
        ["kind"] = "implement",
        ["title"] = "Export invoices",
        ["prompt"] = $"Export the invoices {Guid.NewGuid()}",
        ["maxAttempts"] = maxAttempts,
        ["callback"] = new JsonObject { ["url"] = url, ["secret"] = secret },
    };

    private static async Task<Guid> SubmitAsync(HttpClient http, JsonObject draft)
    {
        var response = await http.PostAsJsonAsync("/api/jobs", draft);
        Assert.True(response.StatusCode == HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private async Task<JsonElement> CallbackOf(Guid id, string state)
    {
        await TestNode.Eventually(() => Store.GetJob(id)?.Callback?.State == state, timeoutMs: 15_000);
        var job = await (await _node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        return job.GetProperty("callback");
    }

    // L2-073 AC1: one signed POST within 2 s of the job succeeding, with the result and its output.
    [Fact]
    public async Task A_finished_job_posts_one_signed_callback()
    {
        var receiver = await ReceiverAsync();
        var (bot, _) = await BotAsync();
        _node.Services.GetRequiredService<FakeAgentRunner>().Script = JobOutputTests.Writes("Exported 42 invoices");

        var id = await SubmitAsync(bot, Draft(receiver.Url()));
        await TestNode.Eventually(() => Store.GetJob(id)?.Status == JobStatus.Succeeded);
        var finished = DateTimeOffset.UtcNow;
        await TestNode.Eventually(() => !receiver.Requests.IsEmpty, timeoutMs: 2_000);
        var callback = await CallbackOf(id, "sent");

        var request = Assert.Single(receiver.Requests);
        Assert.True(request.At - finished < TimeSpan.FromSeconds(2));
        Assert.Equal("/hook", request.Path);
        Assert.StartsWith("application/json", request.Header("Content-Type"));
        Assert.True(Guid.TryParse(request.Header("Tutti-Delivery"), out _));
        Assert.True(CallbackReceiver.Verifies(request.Header("Tutti-Signature"), request.Body, Secret), request.Header("Tutti-Signature"));
        var body = JsonDocument.Parse(request.Body).RootElement;
        Assert.Equal("job.succeeded", body.GetProperty("type").GetString());
        Assert.Equal(id, body.GetProperty("jobId").GetGuid());
        Assert.Equal("Succeeded", body.GetProperty("status").GetString());
        Assert.Equal("Exported 42 invoices", body.GetProperty("result").GetProperty("output").GetString());
        Assert.True(body.TryGetProperty("occurredAt", out _));

        // L2-073 AC8 (here): the job shows the address, Sent and the attempt with its time.
        Assert.Equal(receiver.Url(), callback.GetProperty("url").GetString());
        var attempt = Assert.Single(callback.GetProperty("attempts").EnumerateArray());
        Assert.Matches(@"^200 OK in \d+ ms$", attempt.GetProperty("result").GetString());
        Assert.True(attempt.GetProperty("delivered").GetBoolean());
        Assert.True(attempt.TryGetProperty("at", out _));
        Assert.DoesNotContain(Secret, callback.GetRawText());
    }

    // L2-073 AC2: a failed job and a cancelled job say so in type.
    [Fact]
    public async Task Failed_and_cancelled_jobs_post_their_own_types()
    {
        var receiver = await ReceiverAsync();
        var (bot, _) = await BotAsync();
        var agent = _node.Services.GetRequiredService<FakeAgentRunner>();
        agent.Script = (_, _) => Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["boom"], new AgentRunResult(1, false)));
        var failed = await SubmitAsync(bot, Draft(receiver.Url("/failed"), maxAttempts: 1));
        await CallbackOf(failed, "sent");

        (await (await _node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = false })).EnsureSuccessStatusCode();
        var cancelled = await SubmitAsync(bot, Draft(receiver.Url("/cancelled")));
        (await bot.PostAsync($"/api/jobs/{cancelled}/cancel", null)).EnsureSuccessStatusCode();
        await CallbackOf(cancelled, "sent");

        string TypeAt(string path) => JsonDocument.Parse(receiver.Requests.Single(r => r.Path == path).Body).RootElement.GetProperty("type").GetString()!;
        Assert.Equal("job.failed", TypeAt("/failed"));
        Assert.Equal("job.cancelled", TypeAt("/cancelled"));
    }

    // L2-073 AC3: one changed byte and the signature no longer verifies.
    [Fact]
    public async Task A_changed_body_does_not_verify()
    {
        var receiver = await ReceiverAsync();
        var (bot, _) = await BotAsync();
        var id = await SubmitAsync(bot, Draft(receiver.Url()));
        await CallbackOf(id, "sent");
        var request = Assert.Single(receiver.Requests);
        var changed = request.Body.ToCharArray();
        var at = request.Body.IndexOf("Succeeded", StringComparison.Ordinal);
        changed[at] = 's';

        Assert.True(CallbackReceiver.Verifies(request.Header("Tutti-Signature"), request.Body, Secret));
        Assert.False(CallbackReceiver.Verifies(request.Header("Tutti-Signature"), new string(changed), Secret));
        Assert.False(CallbackReceiver.Verifies(request.Header("Tutti-Signature"), request.Body, Secret + "x"));
    }

    // L2-073 AC4: an address outside this computer and the home network is refused when the draft is posted.
    [Theory]
    [InlineData("https://example.com/hook")]
    [InlineData("http://8.8.8.8/hook")]
    [InlineData("http://[2001:4860:4860::8888]/hook")]
    [InlineData("http://172.32.0.1/hook")]
    public async Task A_public_address_is_refused(string url)
    {
        var (bot, _) = await BotAsync();

        var response = await bot.PostAsJsonAsync("/api/jobs", Draft(url));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("callback-url-not-local", problem.GetProperty("code").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty("callback.url", out _));
    }

    // L2-073: the addresses of this computer and the home network are accepted.
    [Theory]
    [InlineData("http://127.0.0.1:9000/hook")]
    [InlineData("http://localhost:7070/tutti")]
    [InlineData("https://10.0.0.5/hook")]
    [InlineData("http://172.16.4.2/hook")]
    [InlineData("http://192.168.1.20:8080/done")]
    [InlineData("http://169.254.10.1/hook")]
    [InlineData("http://[::1]:9000/hook")]
    [InlineData("http://[fd12:3456::1]/hook")]
    [InlineData("http://[fe80::1]/hook")]
    [InlineData("http://invoices.local:8080/tutti/done")]
    public async Task A_local_address_is_accepted(string url)
    {
        var (bot, _) = await BotAsync();
        (await (await _node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = false })).EnsureSuccessStatusCode();

        var id = await SubmitAsync(bot, Draft(url));

        Assert.Equal(url, Store.GetJob(id)!.Callback!.Url);
        Assert.Equal("waiting", Store.GetJob(id)!.Callback!.State);
    }

    // L2-073: the draft's callback is checked field by field.
    [Theory]
    [InlineData("ftp://192.168.1.2/hook", Secret, "callback.url")]
    [InlineData("not a url", Secret, "callback.url")]
    [InlineData("http://192.168.1.2/hook", "short", "callback.secret")]
    public async Task A_bad_callback_is_refused(string url, string secret, string field)
    {
        var (bot, _) = await BotAsync();

        var response = await bot.PostAsJsonAsync("/api/jobs", Draft(url, secret));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty(field, out _));
    }

    // L2-073: the Tutti app's own jobs have no callback.
    [Fact]
    public async Task The_app_cannot_ask_for_a_callback()
    {
        await _node.InstallFakeAgentAsync();
        var session = await _node.CreateSessionClientAsync();

        var response = await session.PostAsJsonAsync("/api/jobs", Draft("http://127.0.0.1:9000/hook"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("callback", out _));
    }

    // L2-073 AC4: a .local name that resolves to a public address when the job ends gets nothing, and the state is failed.
    [Fact]
    public async Task A_local_name_that_resolves_outside_is_not_sent()
    {
        var receiver = await ReceiverAsync();
        _node.Services.GetRequiredService<FakeHostResolver>().Names["invoices.local"] = [IPAddress.Parse("8.8.8.8")];
        var (bot, _) = await BotAsync();

        var id = await SubmitAsync(bot, Draft($"http://invoices.local:{receiver.Port}/hook"));
        var callback = await CallbackOf(id, "failed");

        Assert.Empty(receiver.Requests);
        var attempt = Assert.Single(callback.GetProperty("attempts").EnumerateArray());
        Assert.Equal("Not sent: invoices.local is at 8.8.8.8, which is not on this computer or the home network", attempt.GetProperty("result").GetString());
        Assert.False(attempt.GetProperty("sent").GetBoolean());
    }

    // L2-073: a .local name that resolves to this computer is sent there.
    [Fact]
    public async Task A_local_name_that_resolves_here_is_sent()
    {
        var receiver = await ReceiverAsync();
        _node.Services.GetRequiredService<FakeHostResolver>().Names["invoices.local"] = [IPAddress.Loopback];
        var (bot, _) = await BotAsync();

        var id = await SubmitAsync(bot, Draft($"http://invoices.local:{receiver.Port}/hook"));
        await CallbackOf(id, "sent");

        var request = Assert.Single(receiver.Requests);
        Assert.Equal($"invoices.local:{receiver.Port}", request.Header("Host"));
    }

    // L2-073 AC6: a redirect is not followed.
    [Fact]
    public async Task A_redirect_is_not_followed()
    {
        var receiver = await ReceiverAsync();
        receiver.Answer = context =>
        {
            if (context.Request.Path == "/hook")
            {
                context.Response.StatusCode = StatusCodes.Status302Found;
                context.Response.Headers.Location = receiver.Url("/elsewhere");
            }
            return Task.CompletedTask;
        };
        var (bot, _) = await BotAsync();

        var id = await SubmitAsync(bot, Draft(receiver.Url()));
        // Not a 2xx, so it is tried again later (L2-074), never at the address it was sent to.
        var callback = await CallbackOf(id, "retrying");

        Assert.Equal(["/hook"], receiver.Requests.Select(r => r.Path));
        Assert.Equal("302 Found", callback.GetProperty("attempts")[0].GetProperty("result").GetString());
    }

    // L2-073: what went wrong, in plain words: an error answer, a refused connection and no answer in time.
    [Fact]
    public async Task Each_failure_reads_in_plain_words()
    {
        var receiver = await ReceiverAsync();
        receiver.Answer = context =>
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Task.CompletedTask;
        };
        var (bot, _) = await BotAsync();
        var unavailable = await SubmitAsync(bot, Draft(receiver.Url()));
        Assert.Equal("503 Service Unavailable", (await CallbackOf(unavailable, "retrying")).GetProperty("attempts")[0].GetProperty("result").GetString());

        var closed = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        closed.Start();
        var port = ((IPEndPoint)closed.LocalEndpoint).Port;
        closed.Stop();
        var refused = await SubmitAsync(bot, Draft($"http://127.0.0.1:{port}/hook"));
        Assert.Equal("Connection refused", (await CallbackOf(refused, "retrying")).GetProperty("attempts")[0].GetProperty("result").GetString());
    }

    // L2-073 AC7: no callback for the job of a client whose token was revoked before the job ended.
    [Fact]
    public async Task A_revoked_clients_job_gets_no_callback()
    {
        var receiver = await ReceiverAsync();
        var (bot, tokenId) = await BotAsync();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _node.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, ct) =>
        {
            await write("working");
            await gate.Task.WaitAsync(ct);
            return new AgentRunResult(0, false);
        };
        var id = await SubmitAsync(bot, Draft(receiver.Url()));
        await TestNode.Eventually(() => Store.GetJob(id)?.Status == JobStatus.Running);

        (await (await _node.CreateSessionClientAsync()).DeleteAsync($"/api/client-tokens/{tokenId}")).EnsureSuccessStatusCode();
        gate.SetResult();
        var callback = await CallbackOf(id, "failed");

        Assert.Empty(receiver.Requests);
        Assert.Equal("Not sent: the client's token was revoked", callback.GetProperty("attempts")[0].GetProperty("result").GetString());
    }

    // L2-073, L2-048: the secret is never in the ledger, a log or an answer on the computer that took the job.
    [Fact]
    public async Task The_secret_stays_out_of_the_ledger_logs_and_answers()
    {
        var receiver = await ReceiverAsync();
        var (bot, _) = await BotAsync();
        var id = await SubmitAsync(bot, Draft(receiver.Url()));
        await CallbackOf(id, "sent");
        var session = await _node.CreateSessionClientAsync();

        var answers = new[]
        {
            await session.GetStringAsync($"/api/jobs/{id}"),
            await session.GetStringAsync("/api/jobs"),
            await session.GetStringAsync($"/api/jobs/{id}/events"),
            await bot.GetStringAsync($"/api/jobs/{id}"),
            await bot.GetStringAsync("/api/jobs"),
        };
        foreach (var answer in answers) Assert.DoesNotContain(Secret, answer);
        foreach (var e in Store.EventsFor(id)) Assert.DoesNotContain(Secret, JsonSerializer.Serialize(e, LedgerJson.Options));
        Assert.DoesNotContain(_node.Logs.Messages, l => l.Contains(Secret, StringComparison.Ordinal));
    }
}

/// <summary>L2-073 AC5, AC8: a job with a callback runs on a peer; the computer that took it sends the callback.</summary>
public sealed class CallbackPeerTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private CallbackReceiver? _receiver;
    private static readonly Tutti.Node.Factory.FactoryMembership Studio =
        new(Guid.NewGuid(), "Studio", System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    public CallbackPeerTests() => _network = new SimulatedNetwork(_time, seed: 73);

    public async ValueTask DisposeAsync()
    {
        if (_receiver is not null) await _receiver.DisposeAsync();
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
        for (var moved = 0; !condition(); moved += 20)
        {
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
            await Task.Delay(2);
            _time.Advance(TimeSpan.FromMilliseconds(20));
        }
    }

    private static string Everything(TestNode node)
    {
        var text = new System.Text.StringBuilder();
        // Every file the peer keeps: the database with its write-ahead log, the logs and the output; not the instance lock.
        foreach (var file in Directory.EnumerateFiles(node.DataDirectory, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".lock", StringComparison.Ordinal)))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
            text.Append(reader.ReadToEnd());
        }
        return text.ToString();
    }

    [Fact]
    public async Task The_secret_never_leaves_the_computer_that_took_the_job()
    {
        _receiver = await CallbackReceiver.StartAsync();
        var a = Node("a");
        var b = Node("b");
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online));
        await b.InstallFakeAgentAsync();
        (await (await b.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
        var (token, _) = await JobEventStreamTests.TokenAsync(a, "Invoice bot");
        var bot = JobEventStreamTests.Bearer(a, token);
        var response = await bot.PostAsJsonAsync("/api/jobs", CallbackTests.Draft(_receiver.Url()));
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        var storeA = a.Services.GetRequiredService<LedgerStore>();
        var storeB = b.Services.GetRequiredService<LedgerStore>();
        await Drive(() => storeA.GetJob(id)?.Callback?.State == "sent" && storeB.GetJob(id)?.Callback?.State == "sent");

        var request = Assert.Single(_receiver.Requests);
        Assert.True(CallbackReceiver.Verifies(request.Header("Tutti-Signature"), request.Body, CallbackTests.Secret));
        Assert.Equal(b.Services.GetRequiredService<Tutti.Node.Storage.CurrentNode>().Identity!.NodeId, storeA.GetJob(id)!.Node);

        // AC8: the peer's job page reads Sent, with the address and the attempt.
        var sessionB = await b.CreateSessionClientAsync();
        var onPeer = (await sessionB.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}")).GetProperty("callback");
        Assert.Equal("sent", onPeer.GetProperty("state").GetString());
        Assert.Equal(_receiver.Url(), onPeer.GetProperty("url").GetString());
        Assert.Matches(@"^200 OK in \d+ ms$", onPeer.GetProperty("attempts")[0].GetProperty("result").GetString());

        // AC5: not in the peer's ledger, database files or logs, nor in any answer on either computer.
        Assert.DoesNotContain(CallbackTests.Secret, Everything(b));
        foreach (var e in storeB.EventsFor(id).Concat(storeA.EventsFor(id)))
            Assert.DoesNotContain(CallbackTests.Secret, JsonSerializer.Serialize(e, LedgerJson.Options));
        foreach (var node in new[] { a, b })
        {
            Assert.DoesNotContain(node.Logs.Messages, l => l.Contains(CallbackTests.Secret, StringComparison.Ordinal));
            var session = await node.CreateSessionClientAsync();
            foreach (var path in new[] { $"/api/jobs/{id}", "/api/jobs", $"/api/jobs/{id}/events" })
                Assert.DoesNotContain(CallbackTests.Secret, await session.GetStringAsync(path));
        }
        Assert.DoesNotContain(CallbackTests.Secret, await bot.GetStringAsync($"/api/jobs/{id}"));
    }
}
