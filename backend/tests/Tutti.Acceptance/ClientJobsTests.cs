// Traces to: L2-062, L2-020, L2-021, L2-310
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
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>Client programs submit jobs with their token and see only the jobs they sent (L2-062).</summary>
public sealed class ClientJobsTests : IAsyncDisposable
{
    private readonly TestNode _node = new();

    public ValueTask DisposeAsync() => _node.DisposeAsync();

    /// <summary>A client named <paramref name="name"/> on <paramref name="node"/>, signed in with its token only: no cookie, no CSRF token.</summary>
    private static async Task<(HttpClient Http, Guid Id)> ClientAsync(TestNode node, string name)
    {
        var session = await node.CreateSessionClientAsync();
        var created = await (await session.PostAsJsonAsync("/api/client-tokens", new { name })).Content.ReadFromJsonAsync<JsonElement>();
        var http = node.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", created.GetProperty("token").GetString());
        return (http, created.GetProperty("id").GetGuid());
    }

    private static JsonObject Draft(string? prompt = null) => new()
    {
        ["title"] = "Export invoices",
        ["prompt"] = prompt ?? $"Export the invoices {Guid.NewGuid()}",
    };

    [Fact]
    public async Task Publication_cannot_be_enabled_by_a_token_or_a_scratch_job()
    {
        var (client, _) = await ClientAsync(_node, "Invoice bot");
        var owner = await _node.CreateSessionClientAsync();
        var draft = Draft();
        draft["requiredCapabilities"] = new JsonArray("git:publish");
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/jobs", draft)).StatusCode);
        draft["repository"] = new JsonObject { ["url"] = "https://github.com/example/project.git" };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/jobs", draft)).StatusCode);
    }

    private static async Task<JsonElement> PostAsync(HttpClient http, JsonObject draft)
    {
        var response = await http.PostAsJsonAsync("/api/jobs", draft);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<Guid> SubmitAsync(HttpClient http, JsonObject? draft = null) =>
        (await PostAsync(http, draft ?? Draft())).GetProperty("jobId").GetGuid();

    private static async Task<Guid[]> ListAsync(HttpClient http, string query = "")
    {
        var page = await http.GetFromJsonAsync<JsonElement>($"/api/jobs{query}");
        return page.GetProperty("items").EnumerateArray().Select(j => j.GetProperty("jobId").GetGuid()).ToArray();
    }

    private JobState? Job(Guid id) => _node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    // L2-062 AC1 (this computer): a token posts a job without cookie or CSRF token; the job records its client.
    [Fact]
    public async Task A_client_submits_a_job_with_its_token_alone()
    {
        var (bot, botId) = await ClientAsync(_node, "Invoice bot");

        var response = await bot.PostAsJsonAsync("/api/jobs", Draft());

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("jobId").GetGuid();
        Assert.Equal("Queued", body.GetProperty("status").GetString());
        Assert.False(body.GetProperty("deduplicated").GetBoolean());
        Assert.Equal($"/api/jobs/{id}", response.Headers.Location?.OriginalString);

        var job = await bot.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        var client = job.GetProperty("client");
        Assert.Equal(botId, client.GetProperty("id").GetGuid());
        Assert.Equal("Invoice bot", client.GetProperty("name").GetString());
        Assert.Equal("cli", client.GetProperty("kind").GetString());
        var created = Assert.IsType<JobCreated>(_node.Services.GetRequiredService<LedgerStore>().EventsFor(id)[0]);
        Assert.Equal(new Tutti.Node.Jobs.JobClient(botId, "Invoice bot", Tutti.Node.Jobs.ClientKind.Cli), created.Client);
    }

    [Fact]
    public async Task A_job_from_the_ui_has_no_client()
    {
        var session = await _node.CreateSessionClientAsync();
        var id = (await PostAsync(session, Draft())).GetProperty("jobId").GetGuid();

        var job = await session.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");

        Assert.False(job.TryGetProperty("client", out _));
    }

    [Fact]
    public async Task The_job_keeps_the_name_the_client_had_when_it_sent_it()
    {
        var (bot, botId) = await ClientAsync(_node, "Invoice bot");
        var id = await SubmitAsync(bot);
        var session = await _node.CreateSessionClientAsync();
        (await session.PatchAsJsonAsync($"/api/client-tokens/{botId}", new { name = "Billing bot" })).EnsureSuccessStatusCode();

        Assert.Equal("Invoice bot", Job(id)!.Client!.Name);
        var next = await SubmitAsync(bot);
        Assert.Equal("Billing bot", Job(next)!.Client!.Name);
    }

    // L2-062 AC2: a client lists exactly its own jobs, newest first; the UI session lists all of them.
    [Fact]
    public async Task A_client_lists_only_its_own_jobs_and_the_ui_lists_all()
    {
        var (invoice, _) = await ClientAsync(_node, "Invoice bot");
        var (report, _) = await ClientAsync(_node, "Report bot");
        var session = await _node.CreateSessionClientAsync();
        var time = _node.Services.GetRequiredService<FakeTimeProvider>();
        var mine = new List<Guid>();
        async Task Tick() { time.Advance(TimeSpan.FromSeconds(1)); await Task.CompletedTask; }

        mine.Add(await SubmitAsync(invoice)); await Tick();
        await SubmitAsync(report); await Tick();
        mine.Add(await SubmitAsync(invoice)); await Tick();
        await SubmitAsync(session); await Tick();
        await SubmitAsync(report); await Tick();
        mine.Add(await SubmitAsync(invoice));

        Assert.Equal(Enumerable.Reverse(mine), await ListAsync(invoice));
        Assert.Equal(6, (await ListAsync(session)).Length);
    }

    [Fact]
    public async Task A_client_pages_through_its_own_jobs_with_the_usual_filters()
    {
        var (invoice, _) = await ClientAsync(_node, "Invoice bot");
        var (report, _) = await ClientAsync(_node, "Report bot");
        var time = _node.Services.GetRequiredService<FakeTimeProvider>();
        var mine = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            mine.Add(await SubmitAsync(invoice));
            await SubmitAsync(report);
            time.Advance(TimeSpan.FromSeconds(1));
        }

        var first = await invoice.GetFromJsonAsync<JsonElement>("/api/jobs?status=active&limit=2");
        var cursor = first.GetProperty("nextCursor").GetString();
        var second = await invoice.GetFromJsonAsync<JsonElement>($"/api/jobs?status=active&limit=2&cursor={Uri.EscapeDataString(cursor!)}");

        var paged = first.GetProperty("items").EnumerateArray().Concat(second.GetProperty("items").EnumerateArray())
            .Select(j => j.GetProperty("jobId").GetGuid());
        Assert.Equal(Enumerable.Reverse(mine), paged);
        Assert.Equal(3, first.GetProperty("total").GetInt32());
        Assert.False(second.TryGetProperty("nextCursor", out var more) && more.ValueKind != JsonValueKind.Null); // the last page
        Assert.Empty(await ListAsync(invoice, "?status=done"));
    }

    // L2-062 AC3: another client's job, or a UI job, does not exist for a client.
    [Fact]
    public async Task A_client_gets_404_for_jobs_it_did_not_send()
    {
        var (invoice, _) = await ClientAsync(_node, "Invoice bot");
        var (report, _) = await ClientAsync(_node, "Report bot");
        var session = await _node.CreateSessionClientAsync();
        var theirs = await SubmitAsync(report);
        var ui = await SubmitAsync(session);
        var unknown = Guid.NewGuid();

        foreach (var id in new[] { theirs, ui, unknown })
        {
            var job = await invoice.GetAsync($"/api/jobs/{id}");
            var events = await invoice.GetAsync($"/api/jobs/{id}/events");
            Assert.Equal(HttpStatusCode.NotFound, job.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, events.StatusCode);
            Assert.Equal($"There is no job {id}.", (await job.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        }

        Assert.Equal(HttpStatusCode.OK, (await report.GetAsync($"/api/jobs/{theirs}/events")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await session.GetAsync($"/api/jobs/{theirs}")).StatusCode);
    }

    // L2-062 AC4: the client is part of the deduplication identity.
    [Fact]
    public async Task Two_clients_sending_the_same_draft_get_a_job_each()
    {
        var (invoice, _) = await ClientAsync(_node, "Invoice bot");
        var (report, _) = await ClientAsync(_node, "Report bot");
        var draft = Draft($"Export the invoices for March {Guid.NewGuid()}");

        var first = await PostAsync(invoice, draft.DeepClone().AsObject());
        var second = await PostAsync(report, draft.DeepClone().AsObject());
        var again = await PostAsync(invoice, draft.DeepClone().AsObject());

        Assert.NotEqual(first.GetProperty("jobId").GetGuid(), second.GetProperty("jobId").GetGuid());
        Assert.False(second.GetProperty("deduplicated").GetBoolean());
        Assert.Equal(first.GetProperty("jobId").GetGuid(), again.GetProperty("jobId").GetGuid());
        Assert.True(again.GetProperty("deduplicated").GetBoolean());
    }

    [Fact]
    public async Task A_ui_job_and_a_client_job_with_the_same_draft_are_different_jobs()
    {
        var (invoice, _) = await ClientAsync(_node, "Invoice bot");
        var session = await _node.CreateSessionClientAsync();
        var draft = Draft();

        var ui = await PostAsync(session, draft.DeepClone().AsObject());
        var bot = await PostAsync(invoice, draft.DeepClone().AsObject());
        var uiAgain = await PostAsync(session, draft.DeepClone().AsObject());

        Assert.NotEqual(ui.GetProperty("jobId").GetGuid(), bot.GetProperty("jobId").GetGuid());
        Assert.Equal(ui.GetProperty("jobId").GetGuid(), uiAgain.GetProperty("jobId").GetGuid()); // L2-021 still holds for the UI
        Assert.True(uiAgain.GetProperty("deduplicated").GetBoolean());
    }

    // L2-062 AC5: a client's dependsOn can name only its own jobs, without learning that others exist.
    [Fact]
    public async Task A_client_cannot_depend_on_another_clients_job()
    {
        var (invoice, _) = await ClientAsync(_node, "Invoice bot");
        var (report, _) = await ClientAsync(_node, "Report bot");
        var session = await _node.CreateSessionClientAsync();
        var theirs = await SubmitAsync(report);
        var ui = await SubmitAsync(session);
        var own = await SubmitAsync(invoice);

        foreach (var other in new[] { theirs, ui })
        {
            var draft = Draft();
            draft["dependsOn"] = new JsonArray(other.ToString());
            var response = await invoice.PostAsJsonAsync("/api/jobs", draft);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("unknown-dependency", problem.GetProperty("code").GetString());
            Assert.Equal($"There is no job {other}.", problem.GetProperty("errors").GetProperty("dependsOn")[0].GetString());
        }

        var ok = Draft();
        ok["dependsOn"] = new JsonArray(own.ToString());
        Assert.Equal("Blocked", (await PostAsync(invoice, ok)).GetProperty("status").GetString());

        // The UI may still name any job.
        var fromUi = Draft();
        fromUi["dependsOn"] = new JsonArray(theirs.ToString());
        Assert.Equal(HttpStatusCode.Accepted, (await session.PostAsJsonAsync("/api/jobs", fromUi)).StatusCode);
    }

    // L2-062 AC6: retry stays an owner route.
    [Fact]
    public async Task A_client_cannot_retry_its_failed_job()
    {
        var (invoice, _) = await ClientAsync(_node, "Invoice bot");
        var draft = Draft();
        draft["maxAttempts"] = 1;
        var id = await SubmitAsync(invoice, draft);
        // Replay a historical failure. Live workers now repair these automatically (L2-351).
        var ledger = _node.Services.GetRequiredService<LocalLedger>();
        var worker = Guid.NewGuid();
        ledger.Record(new JobClaimed { JobId = id, Node = worker });
        ledger.Record(new JobCompleted { JobId = id, Node = worker, Outcome = JobOutcome.Failed, Summary = "boom" });
        Assert.Equal(JobStatus.Failed, Job(id)!.Status);

        // L2-310 AC2: a client cannot erase even its own failed job.
        Assert.Equal(HttpStatusCode.Forbidden, (await invoice.DeleteAsync("/api/node/job-history")).StatusCode);
        Assert.Equal(JobStatus.Failed, Job(id)!.Status);
        var response = await invoice.PostAsync($"/api/jobs/{id}/retry", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Client tokens can't use this route", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        // L2-067 (104): cancel is a client route now; its own finished job is a conflict.
        Assert.Equal(HttpStatusCode.Conflict, (await invoice.PostAsync($"/api/jobs/{id}/cancel", null)).StatusCode);
    }

    // A revoked client is refused at once; the jobs it sent stay (L2-061 AC3 with L2-062).
    [Fact]
    public async Task A_revoked_client_can_no_longer_submit()
    {
        var (invoice, id) = await ClientAsync(_node, "Invoice bot");
        var job = await SubmitAsync(invoice);
        var session = await _node.CreateSessionClientAsync();
        (await session.DeleteAsync($"/api/client-tokens/{id}")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await invoice.PostAsJsonAsync("/api/jobs", Draft())).StatusCode);
        Assert.Equal("Invoice bot", Job(job)!.Client!.Name);
    }
}

/// <summary>L2-062 AC1 across the factory: every online peer knows which client sent the job within 1 s.</summary>
public sealed class ClientJobReplicationTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public ClientJobReplicationTests() => _network = new SimulatedNetwork(_time, seed: 62);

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

    /// <summary>Moves node time in 20 ms steps, letting real work settle before each step, until the condition holds.</summary>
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
    public async Task Every_online_peer_records_the_client_within_one_second()
    {
        var nodes = new[] { Node("a"), Node("b"), Node("c") };
        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 2));
        var a = nodes[0];
        var session = await a.CreateSessionClientAsync();
        var created = await (await session.PostAsJsonAsync("/api/client-tokens", new { name = "Invoice bot" })).Content.ReadFromJsonAsync<JsonElement>();
        var bot = a.CreateClient();
        bot.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", created.GetProperty("token").GetString());

        var posted = _time.GetUtcNow();
        var response = await bot.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "Export invoices", ["prompt"] = $"Export {Guid.NewGuid()}",
        });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        JobState? On(TestNode n) => n.Services.GetRequiredService<LedgerStore>().GetJob(id);
        await _time.DriveSettled(() => On(nodes[1]) is not null && On(nodes[2]) is not null);

        Assert.True(_time.GetUtcNow() - posted < TimeSpan.FromSeconds(1), $"took {(_time.GetUtcNow() - posted).TotalMilliseconds} ms of node time");
        var expected = new Tutti.Node.Jobs.JobClient(created.GetProperty("id").GetGuid(), "Invoice bot", Tutti.Node.Jobs.ClientKind.Cli);
        Assert.All(nodes, n => Assert.Equal(expected, On(n)!.Client));
    }
}
