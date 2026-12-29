// Traces to: L2-257 AC1–4, AC7. Real owner API, SQLite and ledger. No live agents or mail.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private static JsonObject Pause(int id, params int[] after)
    {
        var card = Card(id, after);
        card["kind"] = "pause";
        card["prompt"] = "Fix the staging configuration.";
        return card;
    }

    private static string ContinueUrl(Guid id, int card) => $"{Url}/{id}/pauses/{card}/continue";

    [Fact]
    public async Task Pause_waits_for_success_survives_restart_and_releases_connected_work_once()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-pause-");
        var request = Request(Card(3, 2), Pause(2, 1), Card(1), Card(4));
        var id = request["id"]!.GetValue<Guid>();
        var action = ContinueUrl(id, 2);
        try
        {
            Guid before, after;
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                var run = await Start(owner, request);
                var ledger = node.Services.GetRequiredService<LedgerStore>();
                before = JobId(run, 1);
                after = JobId(run, 3);
                Assert.Equal(3, run["count"]!.GetValue<int>());
                Assert.Equal("Blocked", run["pauses"]![0]!["status"]!.ToString());
                Assert.Equal(JobStatus.Queued, ledger.GetJob(JobId(run, 4))!.Status);
                Assert.Null(ledger.GetJob(after));
                Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync(action, null)).StatusCode);

                Succeed(node, before);
                node.Services.GetRequiredService<WorkflowService>().Tick();
                var detail = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{id}"))!;
                Assert.Equal("Paused", detail["status"]!.ToString());
                Assert.Equal("Paused", Assert.Single(node.Services.GetRequiredService<WorkflowStore>().Recent()).Status);
                Assert.Equal("Off", detail["pauses"]![0]!["email"]!.ToString());
                Assert.Null(ledger.GetJob(after));
            }

            await using var next = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await next.CreateSessionClientAsync();
            var store = next.Services.GetRequiredService<LedgerStore>();
            Assert.Equal("Paused", (await Start(client, request))["status"]!.ToString());
            Assert.Equal(HttpStatusCode.Forbidden, (await next.CreateClient().PostAsync(action, null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(ContinueUrl(id, 3), null)).StatusCode);
            var replies = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.PostAsync(action, null)));
            Assert.All(replies, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
            Assert.Single(store.EventsFor(after));
            Assert.Equal(JobStatus.Queued, store.GetJob(after)!.Status);
            Assert.Equal([before], store.GetJob(after)!.Draft.DependsOn);
            Assert.Equal(JobStatus.Succeeded, store.GetJob(before)!.Status);
            var continued = await Start(client, request);
            Assert.Equal("Continued", continued["pauses"]![0]!["status"]!.ToString());
            Assert.Equal("Queued", continued["status"]!.ToString());
            Assert.Equal(after, JobId(continued, 3));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Pause_round_trips_as_instructions_without_an_agent_and_rejects_job_settings()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var pause = Pause(1);
        pause["emailWhenPaused"] = true;
        var body = Request(pause, Card(2, 1));
        var preview = await owner.PostAsJsonAsync("/api/diagnostics/preview", body["definition"]);
        preview.EnsureSuccessStatusCode();
        var report = (await preview.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal(2, Assert.Single(report["cards"]!.AsArray())!["id"]!.GetValue<int>());
        Assert.Equal(0, report["now"]!.GetValue<int>());
        Assert.Equal(1, report["dependent"]!.GetValue<int>());
        (await owner.PostAsJsonAsync(Templates, body)).EnsureSuccessStatusCode();
        var templates = await owner.GetFromJsonAsync<JsonArray>(Templates);
        Assert.Equal(2, templates!.Count);
        Assert.True(templates.Single(t => t!["title"]!.ToString() != SoftwareDevelopment)!["hasPauses"]!.GetValue<bool>());
        var file = await owner.GetFromJsonAsync<JsonObject>($"{Templates}/{body["id"]!.GetValue<Guid>()}/download");
        var upload = await owner.PostAsJsonAsync(Upload, file);
        upload.EnsureSuccessStatusCode();
        var opened = (await upload.Content.ReadFromJsonAsync<JsonObject>())!["cards"]![0]!;
        Assert.Equal("pause", opened["kind"]!.ToString());
        Assert.True(opened["emailWhenPaused"]!.GetValue<bool>());
        Assert.Equal(pause["prompt"]!.ToString(), opened["prompt"]!.ToString());

        foreach (var (key, value) in new (string, JsonNode?)[]
        {
            ("kind", "implement"), ("prompt", "   "), ("generation", "auto"), ("pushBranch", true),
            ("loop", Loop(1)["loop"]!.DeepClone()), ("repository", new JsonObject { ["url"] = "https://example.org/demo" }),
            ("email", "someone@example.org"),
        })
        {
            var invalid = pause.DeepClone().AsObject();
            invalid[key] = value;
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, Request(invalid))).StatusCode);
        }
        Assert.Empty(node.Services.GetRequiredService<WorkflowStore>().Recent());
    }

    [Fact]
    public async Task Pause_only_runs_and_parallel_pauses_wait_for_each_decision()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        var run = await Start(owner, Request(Pause(1), Pause(2), Pause(3, 1, 2)));
        var id = run["id"]!.GetValue<Guid>();
        Assert.Equal(0, ledger.CountEvents());
        Assert.Equal("Paused", Assert.Single(runs.Recent()).Status);
        Assert.Empty(run["jobs"]!.AsArray());
        (await owner.PostAsync(ContinueUrl(id, 2), null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync(ContinueUrl(id, 3), null)).StatusCode);
        (await owner.PostAsync(ContinueUrl(id, 1), null)).EnsureSuccessStatusCode();
        Assert.Equal("Paused", runs.Get(id)!.Status);
        (await owner.PostAsync(ContinueUrl(id, 3), null)).EnsureSuccessStatusCode();
        Assert.Equal("Succeeded", runs.Get(id)!.Status);
        Assert.Equal("Succeeded", Assert.Single(runs.Recent()).Status);
        Assert.Equal(0, ledger.CountEvents());
        ledger.ClearAll();
        Assert.Empty(runs.Recent());
        Assert.Null(runs.Get(id));
    }

    [Fact]
    public async Task Pause_cancels_its_branch_after_a_failed_prerequisite_without_consuming_a_slot()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var run = await Start(owner, Request(Card(1), Pause(2, 1), Card(3, 2), Pause(4, 3), Pause(5)));
        var id = run["id"]!.GetValue<Guid>();
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var job = JobId(run, 1);
        ledger.Record(new JobClaimed { JobId = job, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = job, Node = ledger.NodeId, Outcome = JobOutcome.Failed });
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var detail = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{id}"))!;
        Assert.Equal("Failed", detail["status"]!.ToString());
        Assert.Equal(["Cancelled", "Cancelled", "Paused"], detail["pauses"]!.AsArray().Select(p => p!["status"]!.ToString()));
        Assert.Equal("Cancelled", detail["jobs"]![1]!["status"]!.ToString());
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync(ContinueUrl(id, 2), null)).StatusCode);
        (await owner.PostAsync(ContinueUrl(id, 5), null)).EnsureSuccessStatusCode();
        Assert.Equal("Failed", Assert.Single(node.Services.GetRequiredService<WorkflowStore>().Recent()).Status);
        Assert.Null(node.Services.GetRequiredService<LedgerStore>().GetJob(JobId(run, 3)));
    }

    [Fact]
    public async Task Pause_pending_on_a_healthy_branch_keeps_a_failed_run_live_in_the_list()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var run = await Start(client, Request(Card(1), Card(2), Pause(3, 2)));
        var job = JobId(run, 1);
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        ledger.Record(new JobClaimed { JobId = job, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = job, Node = ledger.NodeId, Outcome = JobOutcome.Failed });
        async Task<JsonNode> Summary() => Assert.Single((await client.GetFromJsonAsync<JsonArray>(Url))!)!;
        var waiting = await Summary();
        Assert.Equal("Failed", waiting["status"]!.ToString());
        Assert.True(waiting["hasPendingWork"]?.GetValue<bool>());
        Assert.Null(waiting["hasPauses"]);
        Succeed(node, JobId(run, 2));
        node.Services.GetRequiredService<WorkflowService>().Tick();
        Assert.True((await Summary())["hasPauses"]!.GetValue<bool>());
        (await client.PostAsync(ContinueUrl(run["id"]!.GetValue<Guid>(), 3), null)).EnsureSuccessStatusCode();
        Assert.False((await Summary())["hasPendingWork"]?.GetValue<bool>() ?? false);
    }

    [Fact]
    public async Task Pause_survives_a_failed_release_and_registers_generated_tasks_once()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var generator = Card(2, 1);
        generator["generation"] = "auto";
        var run = await Start(client, Request(Pause(1), generator, Card(3, 1)));
        var id = run["id"]!.GetValue<Guid>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        Assert.Empty(run["taskLists"]!.AsArray());
        using var connection = node.Services.GetRequiredService<NodeDatabase>().Open();
        NodeDatabase.Execute(connection, """
            CREATE TRIGGER release_failure BEFORE INSERT ON ledger_events
            WHEN (SELECT count(*) FROM ledger_events WHERE type = 'JobCreated') = 1
            BEGIN SELECT RAISE(ABORT, 'Simulated release failure'); END;
            """);
        Assert.Throws<SqliteException>(() => service.Continue(id, 1));
        Assert.Equal("Paused", runs.Get(id)!.Status);
        Assert.Empty(runs.Get(id)!.TaskLists!);
        Assert.Equal(0, ledger.CountEvents());
        NodeDatabase.Execute(connection, "DROP TRIGGER release_failure;");
        Assert.True(service.Continue(id, 1));
        Assert.True(service.Continue(id, 1));
        var parent = JobId(run, 2);
        Assert.Equal(parent, Assert.Single(runs.Get(id)!.TaskLists!).ParentId);
        Succeed(node, parent, Tasks());
        service.Tick();
        Assert.Equal(2, Assert.Single(runs.Get(id)!.TaskLists!).Tasks.Length);
    }

    [Fact]
    public async Task Pause_only_schedule_skips_while_waiting_and_starts_a_fresh_pause_next_time()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        await Schedule(owner, new { startAt = time.GetUtcNow().AddHours(1), everySeconds = 3600,
            definition = Request(Pause(1))["definition"] });
        time.Advance(TimeSpan.FromHours(1));
        service.Tick();
        var first = Assert.Single(runs.Recent());
        time.Advance(TimeSpan.FromHours(2));
        service.Tick();
        Assert.Equal(first.Id, Assert.Single(runs.Recent()).Id);
        (await owner.PostAsync(ContinueUrl(first.Id, 1), null)).EnsureSuccessStatusCode();
        time.Advance(TimeSpan.FromHours(1));
        service.Tick();
        var second = Assert.Single(runs.Recent(), r => r.Id != first.Id);
        Assert.Equal("Paused", second.Status);
        Assert.Equal("Succeeded", runs.Get(first.Id)!.Status);
    }

    [Fact]
    public async Task Pause_in_a_repeated_branch_preserves_external_dependencies_and_prevents_overlap()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var first = await Start(owner, Request(Card(1), Loop(2), Pause(3, 1, 2), Card(4, 3, 2)));
        var id = first["id"]!.GetValue<Guid>();
        Succeed(node, JobId(first, 1));
        Succeed(node, JobId(first, 2));
        time.Advance(TimeSpan.FromMinutes(2));
        service.Tick();
        Assert.Equal("Paused", Assert.Single(runs.Recent()).Status);
        (await owner.PostAsync(ContinueUrl(id, 3), null)).EnsureSuccessStatusCode();
        Succeed(node, JobId(first, 4));
        time.Advance(TimeSpan.FromMinutes(1));
        service.Tick();
        var next = runs.Get(Assert.Single(runs.Recent(), r => r.Id != id).Id)!;
        Assert.Equal("Blocked", Assert.Single(next.Pauses!).Status);
        var loopJob = next.Jobs.Single(j => j.CardId == 2).JobId;
        Succeed(node, loopJob);
        service.Tick();
        Assert.Equal("Paused", runs.Get(next.Id)!.Status);
        (await owner.PostAsync(ContinueUrl(next.Id, 3), null)).EnsureSuccessStatusCode();
        var last = next.Jobs.Single(j => j.CardId == 4).JobId;
        Assert.Equal([JobId(first, 1), loopJob], node.Services.GetRequiredService<LedgerStore>().GetJob(last)!.Draft.DependsOn);
    }

    [Fact]
    public async Task Pause_keeps_earlier_results_available_to_the_worker_and_instructions_local()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        agent.Script = JobOutputTests.Writes("TUTTI_OK\nVerified output");
        var client = await node.CreateSessionClientAsync();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        var pause = Pause(2, 1);
        pause["prompt"] = "Fix {{environment}}.";
        var body = Request(Card(1), pause, Pause(3, 2), Card(4, 3, 1));
        body["definition"]!["parameters"] = new JsonArray(Parameter("environment"));
        body["values"] = new JsonArray(Binding("environment", "private-environment"));
        var run = await Start(client, body);
        var id = run["id"]!.GetValue<Guid>();
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => runs.Get(id)!.Status == "Paused", clock);
        Assert.Equal("Fix private-environment.", runs.Get(id)!.Definition.Cards[1].Prompt);
        Assert.Single(agent.Runs);
        (await client.PostAsync(ContinueUrl(id, 2), null)).EnsureSuccessStatusCode();
        Assert.Equal("Paused", runs.Get(id)!.Status);
        (await client.PostAsync(ContinueUrl(id, 3), null)).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => runs.Get(id)!.Status == "Succeeded", clock);
        Assert.Equal(2, agent.Runs.Count);
        var args = string.Join("\n", agent.Runs.Last().Arguments);
        Assert.Contains("Verified output", args);
        Assert.DoesNotContain("Fix private-environment.", args);
        var file = await client.GetFromJsonAsync<JsonObject>($"{Url}/{id}/download");
        Assert.DoesNotContain("private-environment", file!.ToJsonString());
        Assert.StartsWith("Pause 2", file["definition"]!["cards"]![1]!["title"]!.ToString());
    }

    [Fact]
    public async Task Pause_stays_at_the_top_beyond_the_latest_hundred_runs_until_continued()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        var paused = await Start(owner, Request(Pause(1)));
        var id = paused["id"]!.GetValue<Guid>();
        time.Advance(TimeSpan.FromMinutes(1));
        for (var i = 0; i < 100; i++) await Start(owner, Request(Card(1)));
        var list = runs.Recent();
        Assert.Equal(101, list.Count);
        Assert.True(list[0].HasPauses);
        Assert.Equal(id, list[0].Id);
        (await owner.PostAsync(ContinueUrl(id, 1), null)).EnsureSuccessStatusCode();
        Assert.DoesNotContain(runs.Recent(), r => r.Id == id);
    }
}
