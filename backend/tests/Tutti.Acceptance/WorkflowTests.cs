// Traces to: L2-090 AC4–6, L2-092 AC3. Owner API with the real job ledger and a private data directory.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Storage;
using Tutti.Node.Workflows;
using Tutti.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private const string Url = "/api/workflows";
    private static readonly FactoryMembership Factory = new(Guid.NewGuid(), "Studio", new byte[32]);

    private static JsonObject Card(int id, params int[] after) => new()
    {
        ["id"] = id, ["title"] = $"Job {id}", ["kind"] = "review", ["prompt"] = "Review the changes",
        ["x"] = id * 20, ["y"] = 44, ["after"] = new JsonArray(after.Select(i => (JsonNode)i).ToArray()),
    };

    private static JsonObject Request(params JsonObject[] cards) => new()
    {
        ["id"] = Guid.NewGuid(),
        ["definition"] = new JsonObject { ["title"] = "Invoice export", ["cards"] = new JsonArray(cards) },
    };

    private static async Task<JsonObject> Start(HttpClient client, JsonObject request)
    {
        var response = await client.PostAsJsonAsync(Url, request);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    private static Guid JobId(JsonObject run, int card) =>
        run["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == card)!["jobId"]!.GetValue<Guid>();

    [Fact]
    public async Task A_run_persists_positions_and_distinct_jobs_in_dependency_order()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        var root = Card(1);
        root["repository"] = new JsonObject { ["url"] = "https://example.org/repo.git", ["ref"] = "release" };
        root["pushBranch"] = true;
        var body = Request(Card(4, 2, 3), Card(3, 1), root, Card(2, 1));
        var run = await Start(client, body);
        Assert.Equal(4, run["jobs"]!.AsArray().Count);
        var first = JobId(run, 1);
        var job = ledger.GetJob(first)!;
        Assert.Equal(JobStatus.Queued, job.Status);
        Assert.Equal("release", job.Draft.Repository!.Ref);
        Assert.True(job.Draft.PushBranch);
        Assert.Equal("Review the changes", job.Draft.Prompt);
        Assert.Equal(JobStatus.Blocked, ledger.GetJob(JobId(run, 3))!.Status);
        Assert.Equal([JobId(run, 2), JobId(run, 3)], ledger.GetJob(JobId(run, 4))!.Draft.DependsOn);
        Assert.Equal(4, run["jobs"]!.AsArray().Select(j => j!["jobId"]!.ToString()).Distinct().Count());
        var list = (await client.GetFromJsonAsync<JsonArray>(Url))!;
        Assert.Equal("Invoice export", Assert.Single(list)!["title"]!.GetValue<string>());
        await client.PostAsync($"/api/jobs/{first}/cancel", null);
        var detail = (await client.GetFromJsonAsync<JsonObject>($"{Url}/{body["id"]!.GetValue<Guid>()}"))!;
        Assert.Equal(80, detail["definition"]!["cards"]![0]!["x"]!.GetValue<int>());
        Assert.All(detail["jobs"]!.AsArray(), j => Assert.Equal("Cancelled", j!["status"]!.ToString()));
    }

    [Fact]
    public async Task Concurrent_retries_and_a_restart_return_the_original_run_but_a_new_run_is_distinct()
    {
        var body = Request(Card(1), Card(2, 1));
        var dir = Directory.CreateTempSubdirectory("tutti-workflows-");
        try
        {
            Guid first;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var client = await node.CreateSessionClientAsync();
                var replies = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Start(client, body)));
                first = JobId(replies[0], 1);
                Assert.All(replies, r => Assert.Equal(first, JobId(r, 1)));
                Assert.Single((await client.GetFromJsonAsync<JsonArray>(Url))!);
            }
            await using var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var next = await restarted.CreateSessionClientAsync();
            Assert.Equal(first, JobId(await Start(next, body), 1));
            body["definition"]!["title"] = "Different";
            Assert.Equal(HttpStatusCode.Conflict, (await next.PostAsJsonAsync(Url, body)).StatusCode);
            body["id"] = Guid.NewGuid();
            Assert.NotEqual(first, JobId(await Start(next, body), 1));
            restarted.Services.GetRequiredService<LedgerStore>().ClearAll();
            Assert.Empty((await next.GetFromJsonAsync<JsonArray>(Url))!);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Invalid_graphs_do_not_create_even_the_first_job()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var invalid = Card(2);
        invalid["prompt"] = " ";
        foreach (var request in new[] {
            Request(), Request(Card(1), invalid), Request(Card(1), Card(1)), Request(Card(1, 1)),
            Request(Card(1), Card(2, 3), Card(3, 2)), Request(Card(1), Card(2, 1, 1)), Request(Card(2, 8)),
            Request(Enumerable.Range(1, 33).Select(i => Card(i)).ToArray()),
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Url, request)).StatusCode);
        var huge = Card(1);
        huge["prompt"] = new string('a', 1024 * 1024);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await client.PostAsJsonAsync(Url, Request(huge))).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
        Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Url))!);
    }

    // L2-090 AC7
    [Theory]
    [InlineData("Repository creation blocked", "creation blocked", false)]
    [InlineData("TUTTI_FAILED\nMissing template", "Missing template", false)]
    [InlineData(null, "no output", false)]
    [InlineData("TUTTI_OK\n ", "completion", false)]
    [InlineData("{\"failure\":\"No implementation plan\"}", "No implementation plan", true)]
    public async Task Incomplete_work_fails_despite_zero_exit(string? answer, string reason, bool generator)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        agent.Script = JobOutputTests.Writes(answer, "TUTTI_OK\npretend success");
        var client = await node.CreateSessionClientAsync();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var run = await Start(client, Request(generator ? Generator() : Card(1), Card(2, 1)));
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => store.GetJob(JobId(run, 2))!.Status.IsTerminal(),
            node.Services.GetRequiredService<FakeTimeProvider>(), step: TimeSpan.FromMilliseconds(500)); // past the wait before a second try (L2-270)
        var job = store.GetJob(JobId(run, 1))!;
        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Contains(reason, job.Result!.Summary);
        Assert.Equal(JobStatus.Cancelled, store.GetJob(JobId(run, 2))!.Status);
        Assert.Equal("Failed", (await ReadRun(client, run))["status"]!.ToString());
        Assert.Equal("Failed", node.Services.GetRequiredService<WorkflowStore>().Recent().Single().Status);
        // A reported blocker ends the job; an answer Tutti can't use gets one more try.
        Assert.Equal(answer?.Contains("TUTTI_FAILED") == true || generator ? 1 : 2, agent.Runs.Count);
    }

    // L2-090 AC4–5. Exercise the real worker, including prerequisites and the join point.
    [Fact]
    public async Task The_join_waits_for_both_branches_and_receives_their_results()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = JobOutputTests.Writes("TUTTI_OK\nVerified output");
        var client = await node.CreateSessionClientAsync();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var run = await Start(client, Request(Card(1), Card(2, 1), Card(3, 1), Card(4, 2, 3)));
        Assert.Equal(JobStatus.Blocked, store.GetJob(JobId(run, 4))!.Status);
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => store.GetJob(JobId(run, 4))!.Status == JobStatus.Succeeded, clock);
        var calls = node.Services.GetRequiredService<FakeAgentRunner>().Runs.ToArray();
        Assert.Equal(4, calls.Length);
        Assert.Contains("Verified output", string.Join(" ", calls[^1].Arguments));
        var last = string.Join("\n", calls[^1].Arguments);
        Assert.Contains(JobId(run, 2).ToString(), last);
        Assert.Contains(JobId(run, 3).ToString(), last);
        var detail = (await client.GetFromJsonAsync<JsonObject>($"{Url}/{run["id"]}"))!;
        Assert.Equal("Succeeded", detail["status"]!.ToString());
    }

    // L2-090 AC4. Fail the second insert, after the run row and first event have been written.
    [Fact]
    public async Task A_failed_batch_leaves_no_jobs_run_or_sequence_gap()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        using var connection = node.Services.GetRequiredService<NodeDatabase>().Open();
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var request = Request(Loop(1), Card(2, 1)).Deserialize<WorkflowRequest>(WorkflowDefinition.Json)!;
        var seq = store.MaxSequence(ledger.NodeId);
        NodeDatabase.Execute(connection, """
            CREATE TRIGGER workflow_failure BEFORE INSERT ON ledger_events
            WHEN (SELECT count(*) FROM ledger_events WHERE type = 'JobCreated') = 1
            BEGIN SELECT RAISE(ABORT, 'Simulated batch failure'); END;
            """);
        Assert.Throws<SqliteException>(() => service.Start(request));
        Assert.Null(node.Services.GetRequiredService<WorkflowStore>().Get(request.Id));
        Assert.Empty(node.Services.GetRequiredService<WorkflowSchedules>().Active());
        Assert.Equal(seq, store.MaxSequence(ledger.NodeId));
        NodeDatabase.Execute(connection, "DROP TRIGGER workflow_failure;");
        var run = service.Start(request);
        Assert.Equal(seq + 1, Assert.Single(store.EventsFor(run.Jobs[0].JobId)).Sequence);
        Assert.Equal(seq + 2, Assert.Single(store.EventsFor(run.Jobs[1].JobId)).Sequence);
    }

    [Fact]
    public async Task Only_a_factory_owner_can_read_and_submit()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        var request = Request(Card(1));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(Url, request)).StatusCode);
        node.JoinFactory(Factory);
        var anonymous = node.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.PostAsJsonAsync(Url, request)).StatusCode);
        var created = await client.PostAsJsonAsync("/api/client-tokens", new { name = "Workflow test" });
        var token = (await created.Content.ReadFromJsonAsync<JsonObject>())!["token"]!.ToString();
        anonymous.DefaultRequestHeaders.Authorization = new("Bearer", token);
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.PostAsJsonAsync(Url, request)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Url}/{Guid.NewGuid()}")).StatusCode);
    }
}
