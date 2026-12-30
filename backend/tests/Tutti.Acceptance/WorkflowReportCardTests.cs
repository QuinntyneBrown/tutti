// Traces to: L2-335 AC1–6
using System.Net.Http.Json;
using System.Text.Json;
using Tutti.Node.Storage;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class WorkflowReportCardTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Restart_preserves_nested_tasks_and_isolates_damaged_reports(bool damaged)
    {
        var data = TestNode.NewDataDirectory();
        var factory = new FactoryMembership(Guid.NewGuid(), "Studio", new byte[32]);
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        TestNode Open() => TestNode.WithData(data).OnNetwork(new SimulatedNetwork(clock, 1), clock, "owner").JoinFactory(factory);
        const string legacy = """[{"title":"Inspect","kind":"task","prompt":"Check"}]""";
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<WorkflowTaskItem[]>(legacy, WorkflowDefinition.Json));
        Guid root, child, healthy, job;
        string artifact, updated;
        await using (var first = Open())
        {
            var client = await first.CreateSessionClientAsync();
            var service = first.Services.GetRequiredService<WorkflowService>();
            var nested = new WorkflowDefinition("Verify", [new(1, 0, 0, "Test", "Test prompt", [])]);
            var run = service.Start(new(Guid.NewGuid(), new("Parent", [new(1, 0, 0, "Verify", "", [], "workflow", Workflow: nested)])));
            root = run.Id;
            child = run.SubRuns!.Single().RunId;
            var saved = (await client.GetFromJsonAsync<JsonArray>("/api/workflows/report-cards"))!.Single()!;
            artifact = saved["artifactId"]!.ToString();
            updated = saved["updated"]!.ToString();
            var current = service.Start(new(Guid.NewGuid(), new("Current", [new(1, 0, 0, "Work", "Current prompt", [])])));
            healthy = current.Id;
            job = current.Jobs.Single().JobId;
            using var db = first.Services.GetRequiredService<NodeDatabase>().Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = """
                INSERT INTO workflow_generators(parent_id,run_id,card_id,mode,state,tasks)
                VALUES($parent,$child,1,'Auto','Queued',$tasks);
                UPDATE workflow_reports SET due=0;
                DELETE FROM workflow_reports WHERE run_id=$healthy;
                """;
            cmd.Parameters.AddWithValue("$parent", Guid.NewGuid().ToString());
            cmd.Parameters.AddWithValue("$child", child.ToString());
            cmd.Parameters.AddWithValue("$healthy", healthy.ToString());
            cmd.Parameters.AddWithValue("$tasks", damaged ? legacy.Replace("kind", "unexpectedSecret") : legacy);
            cmd.ExecuteNonQuery();
        }
        clock.Advance(TimeSpan.FromMinutes(6));
        await using (var owner = Open())
        {
            var client = await owner.CreateSessionClientAsync();
            async Task<JsonNode> Card(Guid id, string query = "") =>
                (await client.GetFromJsonAsync<JsonArray>("/api/workflows/report-cards" + query))!
                    .Single(c => c!["runId"]!.ToString() == id.ToString())!;
            Assert.Equal(artifact, (await Card(root))["artifactId"]!.ToString());
            var card = await Card(root, "?controls=true");
            Assert.Equal(damaged, card["controls"] is null);
            Assert.Equal(damaged, updated == card["updated"]!.ToString());
            Assert.NotNull((await Card(healthy, "?controls=true"))["controls"]);
            var ledger = owner.Services.GetRequiredService<LocalLedger>();
            ledger.Record(new JobClaimed { JobId = job, Node = ledger.NodeId });
            clock.Advance(TimeSpan.FromMinutes(6));
            Assert.Equal(1, (int)(await Card(healthy))["remaining"]!);
            ledger.Record(new JobCompleted { JobId = job, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded });
            var final = await Card(healthy);
            Assert.Equal("A", (string?)final["grade"]);
            Assert.Equal(1, (int)final["machines"]![0]!["completed"]!);
            if (damaged)
            {
                var warning = Assert.Single(owner.Logs.Messages, m => m.Contains("workflow_generators.tasks"));
                Assert.Contains(root.ToString(), warning);
                Assert.DoesNotContain("unexpectedSecret", warning);
                using var db = owner.Services.GetRequiredService<NodeDatabase>().Open();
                NodeDatabase.Execute(db, $"UPDATE workflow_generators SET tasks='{legacy}'");
                clock.Advance(TimeSpan.FromMinutes(6));
                await TestNode.Eventually(() => NodeDatabase.Scalar(db, "SELECT due FROM workflow_reports WHERE active=1") is long due && due > 0);
                Assert.NotNull((await Card(root, "?controls=true"))["controls"]);
            }
        }
        await using var last = Open();
        await last.CreateSessionClientAsync();
        var item = last.Services.GetRequiredService<WorkflowTaskStore>().ForRun(child).Single().Tasks.Single();
        Assert.Equal(("Inspect", "Check"), (item.Title, item.Prompt));
        using var connection = last.Services.GetRequiredService<NodeDatabase>().Open();
        Assert.Equal(legacy, NodeDatabase.Scalar(connection, "SELECT tasks FROM workflow_generators"));
        Assert.Equal(2L, NodeDatabase.Scalar(connection, "SELECT count(*) FROM jobs"));
    }

    [Fact]
    public async Task Coordinator_publishes_refreshes_and_finalizes_one_private_report()
    {
        var clock = new FakeTimeProvider();
        await using var node = new TestNode().OnNetwork(new SimulatedNetwork(clock, seed: 1), clock, "owner")
            .JoinFactory(new FactoryMembership(Guid.NewGuid(), "Studio", new byte[32]));
        var client = await node.CreateSessionClientAsync();
        var run = node.Services.GetRequiredService<WorkflowService>().Start(new(Guid.NewGuid(),
            new("Build", [new(1, 0, 0, "Test", "Private prompt", [])])));
        async Task<JsonObject> Read() =>
            (await client.GetFromJsonAsync<JsonArray>("/api/workflows/report-cards"))!.Single()!.AsObject();
        var first = await Read();
        Assert.Equal(run.Id.ToString(), first["runId"]!.ToString());
        Assert.Equal(1, (int)first["remaining"]!);
        Assert.Equal(1, (int)first["unassigned"]!);
        Assert.NotNull(first["machines"]![0]!["version"]);
        Assert.DoesNotContain("Private prompt", first.ToString());
        clock.Advance(TimeSpan.FromMinutes(4));
        Assert.Equal(first["updated"]!.ToString(), (await Read())["updated"]!.ToString());
        clock.Advance(TimeSpan.FromMinutes(1));
        var next = await Read();
        Assert.NotEqual(first["updated"]!.ToString(), next["updated"]!.ToString());
        Assert.Equal(first["artifactId"]!.ToString(), next["artifactId"]!.ToString());
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var id = run.Jobs.Single().JobId;
        ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = id, Node = ledger.NodeId, Outcome = JobOutcome.Failed });
        var final = await Read();
        Assert.Equal("F", (string?)final["grade"]);
        Assert.False((bool)final["active"]!);
        Assert.Equal(1, (int)final["failures"]![0]!["issue"]!);
        Assert.True(final["summary"]!.ToString().Split(' ').Length <= 50);
        var retry = node.Services.GetRequiredService<WorkflowService>().Resume(run.Id, new())!;
        var resumed = await Read();
        Assert.True((bool)resumed["active"]!);
        Assert.Equal(1, (int)resumed["failures"]![0]!["issue"]!);
        Assert.Equal(1, (int)resumed["remaining"]!);
        var replacement = retry.Jobs.Single().JobId;
        ledger.Record(new JobClaimed { JobId = replacement, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = replacement, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded });
        var complete = await Read();
        Assert.Equal("A", (string?)complete["grade"]);
        Assert.Equal(1, (int)complete["machines"]![0]!["completed"]!);
        Assert.Equal(0, (int)complete["remaining"]!);
    }

    [Fact]
    public async Task Deferred_nested_steps_are_unassigned_and_share_the_parent_report()
    {
        await using var node = new TestNode().JoinFactory(new FactoryMembership(Guid.NewGuid(), "Studio", new byte[32]));
        var client = await node.CreateSessionClientAsync();
        var nested = new WorkflowDefinition("Verify", [new(1, 0, 0, "Test", "Test prompt", [])]);
        node.Services.GetRequiredService<WorkflowService>().Start(new(Guid.NewGuid(),
            new("Build", [new(1, 0, 0, "Build", "Build prompt", []),
                new(2, 100, 0, "Verify", "", [1], "workflow", Workflow: nested)])));
        var report = (await client.GetFromJsonAsync<JsonArray>("/api/workflows/report-cards"))!.Single()!;
        Assert.Equal(2, (int)report["remaining"]!);
        Assert.Equal(2, (int)report["unassigned"]!);
    }

    [Fact]
    public async Task Remote_worker_confirms_its_own_issue_without_creating_a_second_report()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var network = new SimulatedNetwork(clock, seed: 44);
        var factory = new FactoryMembership(Guid.NewGuid(), "Studio", new byte[32]);
        await using var owner = new TestNode().OnNetwork(network, clock, "owner").JoinFactory(factory);
        await using var worker = new TestNode().OnNetwork(network, clock, "worker").JoinFactory(factory);
        var client = await owner.CreateSessionClientAsync();
        var remote = await worker.CreateSessionClientAsync();
        var ledger = worker.Services.GetRequiredService<LocalLedger>();
        async Task Until(Func<bool> ready)
        {
            for (int i = 0; i < 400 && !ready(); i++)
            {
                clock.Advance(TimeSpan.FromMilliseconds(100));
                await Task.Delay(5);
            }
            Assert.True(ready());
        }
        await Until(() => owner.Services.GetRequiredService<Tutti.Node.Presence.PeerTable>().Snapshot().Count > 0);
        var run = owner.Services.GetRequiredService<WorkflowService>().Start(new(Guid.NewGuid(),
            new("Build", [new(1, 0, 0, "Test", "Private prompt", [])])));
        var id = run.Jobs.Single().JobId;
        await Until(() => worker.Services.GetRequiredService<LedgerStore>().GetJob(id) != null);
        ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobCompleted { JobId = id, Node = ledger.NodeId, Outcome = JobOutcome.Failed });
        await Until(() => owner.Services.GetRequiredService<LedgerStore>().GetJob(id)?.Status == JobStatus.Failed);
        const string url = "/api/workflows/report-cards";
        var pending = (await client.GetFromJsonAsync<JsonArray>(url))!.Single()!;
        Assert.Equal(2, pending["machines"]!.AsArray().Count);
        Assert.Null(pending["failures"]![0]!["issue"]);
        JsonNode? number = null;
        for (int i = 0; i < 40 && number == null; i++)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(10);
            number = (await client.GetFromJsonAsync<JsonArray>(url))!.Single()!["failures"]![0]!["issue"];
        }
        Assert.Equal(1, (int?)number);
        Assert.Empty((await remote.GetFromJsonAsync<JsonArray>(url))!);
        Assert.Empty((await client.GetFromJsonAsync<JsonArray>("/api/issues"))!);
        Assert.Single((await remote.GetFromJsonAsync<JsonArray>("/api/issues"))!);
    }

    [Fact]
    public async Task Restart_catches_up_a_missed_deadline_and_keeps_the_artifact()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-report-");
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var factory = new FactoryMembership(Guid.NewGuid(), "Studio", new byte[32]);
        TestNode Open() => TestNode.WithData(dir.FullName)
            .OnNetwork(new SimulatedNetwork(clock, seed: 1), clock, "owner").JoinFactory(factory);
        try
        {
            const string url = "/api/workflows/report-cards";
            JsonNode first;
            await using (var node = Open())
            {
                var client = await node.CreateSessionClientAsync();
                node.Services.GetRequiredService<WorkflowService>().Start(new(Guid.NewGuid(),
                    new("Build", [new(1, 0, 0, "Test", "Private prompt", [])])));
                first = (await client.GetFromJsonAsync<JsonArray>(url))!.Single()!;
                var path = Assert.Single(Directory.GetFiles(Path.Combine(dir.FullName, "artifacts")));
                Assert.True(JsonNode.DeepEquals(first, JsonNode.Parse(File.ReadAllText(path))));
            }
            clock.Advance(TimeSpan.FromMinutes(7));
            await using var restarted = Open();
            var next = await restarted.CreateSessionClientAsync();
            var refreshed = (await next.GetFromJsonAsync<JsonArray>(url))!.Single()!;
            Assert.Equal(first["artifactId"]!.ToString(), refreshed["artifactId"]!.ToString());
            Assert.NotEqual(first["updated"]!.ToString(), refreshed["updated"]!.ToString());
        }
        finally { dir.Delete(true); }
    }
}
