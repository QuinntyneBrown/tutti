// Traces to: L2-093
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private const string TaskJson = """{"title":"Build export","kind":"implement","prompt":"Implement invoice export."}""";
    private static JsonElement Tasks(int count = 2) =>
        JsonSerializer.Deserialize<JsonElement>("{\"tasks\":[" + string.Join(",", Enumerable.Repeat(TaskJson, count)) + "]}");

    private static JsonObject Generator(string mode = "auto", bool loop = false)
    {
        var card = loop ? Loop(1) : Card(1);
        card["generation"] = mode;
        return card;
    }

    private static async Task<JsonObject> ReadRun(HttpClient owner, JsonObject initial) =>
        (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{initial["id"]}"))!;

    private static JsonNode Batch(JsonObject run) => Assert.Single(run["taskLists"]!.AsArray())!;

    [Fact]
    public async Task Generator_queues_distinct_children_preserving_the_repository_and_links()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var generator = Generator();
        generator["repository"] = new JsonObject { ["url"] = "https://example.org/repo.git", ["ref"] = "release" };
        generator["pushBranch"] = true;
        var run = await Start(owner, Request(generator, Card(2, 1)));
        var store = node.Services.GetRequiredService<LedgerStore>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var parent = JobId(run, 1);
        var draft = store.GetJob(parent)!.Draft;
        Assert.Equal("Waiting", Batch(run)["state"]!.ToString());
        Assert.Equal(OutputFormat.Json, draft.Output!.Format);
        Assert.True(OutputSchemas.IsValid(draft.Output.Schema!.Value));
        Assert.Null(store.GetJob(JobId(run, 2))!.Draft.Output);
        Succeed(node, parent, Tasks());
        service.Tick();
        service.Tick();
        var detail = await ReadRun(owner, run);
        Assert.Equal(4, detail["count"]!.GetValue<int>());
        Assert.Equal("Queued", detail["status"]!.ToString());
        Assert.Equal("Queued", Batch(detail)["state"]!.ToString());
        Assert.Equal(parent, Batch(detail)["parentId"]!.GetValue<Guid>());
        var children = Batch(detail)["tasks"]!.AsArray().Select(t => t!["jobId"]!.GetValue<Guid>()).ToArray();
        Assert.Equal(2, children.Distinct().Count());
        Assert.Equal([parent], store.GetJob(JobId(run, 2))!.Draft.DependsOn);
        Succeed(node, JobId(run, 2));
        foreach (var id in children)
        {
            var child = store.GetJob(id)!;
            Assert.Equal(JobStatus.Queued, child.Status);
            Assert.Equal([parent], child.Draft.DependsOn);
            Assert.Equal(draft.Repository, child.Draft.Repository);
            Assert.True(child.Draft.PushBranch);
            Assert.Equal("Build export", child.Draft.Title);
            Assert.Equal(JobKind.Implement, child.Draft.Kind);
            Assert.Equal("Implement invoice export.", child.Draft.Prompt);
            Assert.Equal($"workflow:{id:N}", child.Draft.DedupKey);
            Assert.Null(child.Draft.Output);
            Assert.Empty(child.Draft.RequiredCapabilities);
            Assert.Null(child.Callback);
        }
        var summary = Assert.Single((await owner.GetFromJsonAsync<JsonArray>(Url))!)!;
        Assert.Equal(4, summary["count"]!.GetValue<int>());
        Assert.Equal("Queued", summary["status"]!.ToString());
        Succeed(node, children[0], Tasks());
        Succeed(node, children[1]);
        service.Tick();
        var done = await ReadRun(owner, run);
        Assert.All(Batch(done)["tasks"]!.AsArray(), t => Assert.Equal("Succeeded", t!["status"]!.ToString()));
        Assert.Equal("Succeeded", done["status"]!.ToString());
        Assert.Equal(4, (await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray().Count);
    }

    [Fact]
    public async Task Generator_accepts_the_worker_output_file_only_for_an_enabled_card()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        runner.Script = (request, ct) => JobOutputTests.Writes(
            runner.Runs.Count == 1 ? Tasks(1).GetRawText() : "TUTTI_OK\nBuilt export")(request, ct);
        var run = await Start(owner, Request(Generator()));
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        (await owner.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => runs.Recent().Single() is { Status: "Succeeded", Count: 2 },
            node.Services.GetRequiredService<FakeTimeProvider>());
        Assert.Equal(2, runner.Runs.Count);
        var prompt = string.Join(" ", runner.Runs.First().Arguments);
        Assert.Contains("TUTTI_OUTPUT_FILE", prompt);
        Assert.Contains("tasks", prompt);
        Assert.Contains("Review the changes", prompt);
        Assert.Equal("Succeeded", Batch(await ReadRun(owner, run))["tasks"]![0]!["status"]!.ToString());
    }

    [Fact]
    public async Task Generator_rejects_the_entire_list_when_any_task_is_invalid_and_handles_empty_and_cancelled_results()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, Request(Generator("other")))).StatusCode);
        var outputs = new List<JsonElement?> { null, Tasks(21), JsonSerializer.SerializeToElement("tasks"),
            JsonSerializer.Deserialize<JsonElement>("""{"tasks":[],"tasks":[]}""") };
        outputs.Add(JsonSerializer.SerializeToElement(new
        {
            tasks = Enumerable.Repeat(new { title = "Review", kind = "review", prompt = new string('字', 8192) }, 20),
        }));
        foreach (var (name, value) in new[] {
            ("kind","unknown"), ("title",new string('t',201)), ("prompt"," "), ("prompt",new string('a',8193)),
            ("callback","url"), ("repository","other"), ("generation","auto"), ("dependsOn","id"), ("requiredCapabilities","agent:x")
        })
        {
            var output = JsonNode.Parse(Tasks().GetRawText())!;
            output["tasks"]![1]![name] = value;
            outputs.Add(output.Deserialize<JsonElement>());
        }
        foreach (var output in outputs)
        {
            var run = await Start(owner, Request(Generator()));
            Succeed(node, JobId(run, 1), output);
            service.Tick();
            var detail = await ReadRun(owner, run);
            Assert.Equal("Failed", Batch(detail)["state"]!.ToString());
            Assert.Equal("Failed", detail["status"]!.ToString());
            Assert.Empty(Batch(detail)["tasks"]!.AsArray());
        }
        var empty = await Start(owner, Request(Generator("review")));
        Succeed(node, JobId(empty, 1), Tasks(0));
        var cancelled = await Start(owner, Request(Generator()));
        (await owner.PostAsync($"/api/jobs/{JobId(cancelled, 1)}/cancel", null)).EnsureSuccessStatusCode();
        service.Tick();
        Assert.Equal("Empty", Batch(await ReadRun(owner, empty))["state"]!.ToString());
        Assert.Equal("Cancelled", Batch(await ReadRun(owner, cancelled))["state"]!.ToString());
        Assert.Equal(outputs.Count + 2, (await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray().Count);
    }

    [Fact]
    public async Task Generator_review_is_owner_only_and_applies_one_decision_even_with_multiple_tabs()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var body = Request(Generator("review"));
        var saved = (await owner.PostAsJsonAsync(Templates, body)).EnsureSuccessStatusCode();
        var template = (await saved.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("review", template["definition"]!["cards"]![0]!["generation"]!.ToString());
        Assert.Null(template["taskLists"]);
        var run = await Start(owner, body);
        var path = $"{Url}/{run["id"]}/tasks/1";
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync(path + "/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsync($"{Url}/{run["id"]}/tasks/2/approve", null)).StatusCode);
        Succeed(node, JobId(run, 1), Tasks(20));
        service.Tick();
        var review = await ReadRun(owner, run);
        Assert.Equal("Needs review", review["status"]!.ToString());
        Assert.Equal("Needs review", Assert.Single((await owner.GetFromJsonAsync<JsonArray>(Url))!)!["status"]!.ToString());
        Assert.Equal("Review", Batch(review)["state"]!.ToString());
        var tasks = Batch(review)["tasks"]!.AsArray();
        Assert.Equal(20, tasks.Count);
        Assert.All(tasks, task => Assert.Null(task!["jobId"]));
        Assert.Equal("Implement invoice export.", tasks[0]!["prompt"]!.ToString());
        Assert.Single((await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
        var anonymous = node.CreateClient();
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.PostAsync(path + "/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.PostAsync(path + "/dismiss", null)).StatusCode);
        var decisions = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => owner.PostAsync(path + "/approve", null)));
        Assert.All(decisions, reply => Assert.Equal(HttpStatusCode.NoContent, reply.StatusCode));
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync(path + "/dismiss", null)).StatusCode);
        Assert.Equal(21, (await ReadRun(owner, run))["count"]!.GetValue<int>());
        var other = await Start(owner, Request(Generator("review")));
        Succeed(node, JobId(other, 1), Tasks());
        service.Tick();
        path = $"{Url}/{other["id"]}/tasks/1";
        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync(path + "/dismiss", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync(path + "/approve", null)).StatusCode);
        Assert.Equal("Dismissed", Batch(await ReadRun(owner, other))["state"]!.ToString());
        Assert.Equal(22, (await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray().Count);
    }

    [Fact]
    public async Task Generator_waits_for_review_and_children_between_iterations()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var first = await Start(owner, Request(Generator("review", loop: true)));
        Succeed(node, JobId(first, 1), Tasks(1));
        time.Advance(TimeSpan.FromMinutes(1));
        service.Tick();
        Assert.Equal("Needs review", Assert.Single(runs.Recent()).Status);
        (await owner.PostAsync($"{Url}/{first["id"]}/tasks/1/approve", null)).EnsureSuccessStatusCode();
        time.Advance(TimeSpan.FromMinutes(1));
        service.Tick();
        Assert.Equal("Queued", Assert.Single(runs.Recent()).Status);
        var job = Batch(await ReadRun(owner, first))["tasks"]![0]!["jobId"]!.GetValue<Guid>();
        Succeed(node, job);
        time.Advance(TimeSpan.FromMinutes(1));
        service.Tick();
        Assert.Equal(2, runs.Recent().Count);
        var second = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{runs.Recent()[0].Id}"))!;
        Assert.Equal("Waiting", Batch(second)["state"]!.ToString());
        Assert.NotEqual(JobId(first, 1), JobId(second, 1));
        Assert.Empty(Batch(second)["tasks"]!.AsArray());
    }

    [Fact]
    public async Task Generator_only_the_origin_dispatches_children_after_a_peer_runs_the_parent()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var network = new SimulatedNetwork(time, seed: 93);
        await using var origin = new TestNode().OnNetwork(network, time, "origin").JoinFactory(Factory);
        await using var peer = new TestNode().OnNetwork(network, time, "peer").JoinFactory(Factory);
        await peer.InstallFakeAgentAsync();
        var runner = peer.Services.GetRequiredService<FakeAgentRunner>();
        runner.Script = (request, ct) => JobOutputTests.Writes(
            runner.Runs.Count == 1 ? Tasks(1).GetRawText() : "TUTTI_OK\nBuilt export")(request, ct);
        var worker = await peer.CreateSessionClientAsync();
        (await worker.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        var owner = await origin.CreateSessionClientAsync();
        var runs = origin.Services.GetRequiredService<WorkflowStore>();
        var run = await Start(owner, Request(Generator()));
        await TestNode.Eventually(() => runs.Recent().Single() is { Count: 2, Status: "Succeeded" }, time, 15_000);
        var child = Batch(await ReadRun(owner, run))["tasks"]![0]!["jobId"]!.GetValue<Guid>();
        var state = origin.Services.GetRequiredService<LedgerStore>().GetJob(child)!;
        Assert.Equal(origin.Services.GetRequiredService<LocalLedger>().NodeId, state.CreatedBy);
        Assert.Equal(peer.Services.GetRequiredService<LocalLedger>().NodeId, state.Node);
        Assert.Empty(peer.Services.GetRequiredService<WorkflowStore>().Recent());
        Assert.Equal(2, runner.Runs.Count);
    }

    [Fact]
    public async Task Generator_recovers_an_interrupted_batch_across_restarts_and_clears_on_leave()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-generator-");
        try
        {
            JsonObject run, review;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                var service = node.Services.GetRequiredService<WorkflowService>();
                run = await Start(owner, Request(Generator()));
                review = await Start(owner, Request(Generator("review")));
                Succeed(node, JobId(review, 1), Tasks(1));
                Succeed(node, JobId(run, 1), Tasks());
                using var db = node.Services.GetRequiredService<NodeDatabase>().Open();
                NodeDatabase.Execute(db, """
                    CREATE TRIGGER child_failure BEFORE INSERT ON ledger_events
                    WHEN (SELECT count(*) FROM ledger_events WHERE type = 'JobCreated') = 3
                    BEGIN SELECT RAISE(ABORT, 'Interrupted dispatch'); END;
                    """);
                service.Tick();
                Assert.Equal(2, (await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray().Count);
                Assert.Equal("Waiting", Batch(await ReadRun(owner, run))["state"]!.ToString());
                Assert.Equal("Review", Batch(await ReadRun(owner, review))["state"]!.ToString());
                NodeDatabase.Execute(db, "DROP TRIGGER child_failure;");
            }
            JsonNode first;
            await using (var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await restarted.CreateSessionClientAsync();
                restarted.Services.GetRequiredService<WorkflowService>().Tick();
                first = Batch(await ReadRun(owner, run));
                Assert.Equal("Queued", first["state"]!.ToString());
                Assert.Equal("Review", Batch(await ReadRun(owner, review))["state"]!.ToString());
            }
            await using var last = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await last.CreateSessionClientAsync();
            last.Services.GetRequiredService<WorkflowService>().Tick();
            Assert.True(JsonNode.DeepEquals(first, Batch(await ReadRun(client, run))));
            Assert.Equal(4, (await client.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray().Count);
            last.Services.GetRequiredService<LedgerStore>().ClearAll();
            var path = $"{Url}/{review["id"]}/tasks/1/approve";
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(path, null)).StatusCode);
            using var connection = last.Services.GetRequiredService<NodeDatabase>().Open();
            using var query = connection.CreateCommand();
            query.CommandText = "SELECT COUNT(*) FROM workflow_generators;";
            Assert.Equal(0L, query.ExecuteScalar());
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Generator_handles_a_failed_worker_and_an_independent_multilingual_list_in_the_same_run()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var other = Card(2);
        other["generation"] = "review";
        var run = await Start(owner, Request(Generator(), other));
        var parent = JobId(run, 1);
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        ledger.Record(new JobClaimed { JobId = parent, Node = ledger.NodeId });
        ledger.Record(new JobStarted { JobId = parent, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = parent, Node = ledger.NodeId, Outcome = JobOutcome.Failed, ExitCode = 1, Output = Tasks() });
        // The original file is below 100 KiB. Unicode escapes in the replicated event take more than 256 KiB.
        var content = new string('é', 2300);
        var output = JsonSerializer.SerializeToElement(new
        {
            tasks = Enumerable.Repeat(new { title = "Étudier les frais", kind = "review", prompt = content }, 20),
        });
        Succeed(node, JobId(run, 2), output);
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var detail = await ReadRun(owner, run);
        Assert.Equal(2, detail["count"]!.GetValue<int>());
        Assert.Equal("Failed", detail["taskLists"]![0]!["state"]!.ToString());
        Assert.Equal("Review", detail["taskLists"]![1]!["state"]!.ToString());
        Assert.Equal(content, detail["taskLists"]![1]!["tasks"]![0]!["prompt"]!.ToString());
        (await owner.PostAsync($"{Url}/{run["id"]}/tasks/2/dismiss", null)).EnsureSuccessStatusCode();
        Assert.Equal("Failed", (await ReadRun(owner, run))["status"]!.ToString());
    }

    [Fact]
    public async Task Generator_keeps_pending_reviews_reachable_as_newer_runs_fill_the_history()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var first = await Start(owner, Request(Generator("review")));
        Succeed(node, JobId(first, 1), Tasks(1));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        Assert.Single((await owner.GetFromJsonAsync<JsonArray>(Url))!);
        time.Advance(TimeSpan.FromSeconds(1));
        for (var i = 0; i < 100; i++) await Start(owner, Request(Card(1)));
        var list = (await owner.GetFromJsonAsync<JsonArray>(Url))!;
        Assert.Equal(101, list.Count);
        Assert.Equal(first["id"]!.ToString(), list[0]!["id"]!.ToString());
        Assert.Equal("Needs review", list[0]!["status"]!.ToString());
        (await owner.PostAsync($"{Url}/{first["id"]}/tasks/1/dismiss", null)).EnsureSuccessStatusCode();
        Assert.Equal(100, (await owner.GetFromJsonAsync<JsonArray>(Url))!.Count);
        Assert.Equal("Dismissed", Batch(await ReadRun(owner, first))["state"]!.ToString());
    }
}
