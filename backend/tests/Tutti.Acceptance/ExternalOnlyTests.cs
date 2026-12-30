// Traces to: L2-346 AC1–AC5. Real HTTP requests, SQLite, simulated mesh, workflow coordinator and CLI.
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Scheduling;
using Tutti.Node.Seams;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class ExternalOnlyTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public ExternalOnlyTests() => _network = new SimulatedNetwork(_time, seed: 346);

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

    private async Task<T> Drive<T>(Task<T> task, int stepMs = 20, int maxMs = 30_000)
    {
        var moved = 0;
        while (!task.IsCompleted)
        {
            await Task.Delay(2);
            if (task.IsCompleted) break;
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            moved += stepMs;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
        }
        return await task;
    }

    private Task Drive(Func<bool> condition) => Drive(Task.Run(async () =>
    {
        while (!condition()) await Task.Delay(5);
        return true;
    }));

    private static JobState? JobOn(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    private static JsonObject WorkflowRequest(params JsonObject[] cards) => new()
    {
        ["id"] = Guid.NewGuid(),
        ["definition"] = new JsonObject
        {
            ["title"] = "External run",
            ["externalOnly"] = true,
            ["cards"] = new JsonArray(cards),
        },
    };

    private static JsonObject Card(int id, params int[] after) => new()
    {
        ["id"] = id,
        ["x"] = id * 200,
        ["y"] = 40,
        ["title"] = $"Step {id}",
        ["prompt"] = $"Run step {id}",
        ["after"] = new JsonArray(after.Select(a => JsonValue.Create(a)).ToArray()),
    };

    [Fact]
    public async Task Named_computer_alone_can_take_jobs_and_workflow_steps()
    {
        var a = Node("a");
        var b = Node("b");
        var c = Node("c");
        foreach (var machine in new[] { a, b, c })
        {
            await machine.InstallFakeAgentAsync();
            var session = await machine.CreateSessionClientAsync();
            (await session.PutAsJsonAsync("/api/node/settings", new { accepting = machine != b })).EnsureSuccessStatusCode();
        }
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 2);
        var client = await a.CreateSessionClientAsync();
        var peer = b.Services.GetRequiredService<LocalLedger>().NodeId;
        var target = new { nodeId = peer, name = "Studio" };
        var body = new { prompt = "Named work", title = "Named", externalOnly = true, targetComputer = target };
        var reply = await client.PostAsJsonAsync("/api/jobs", body);
        Assert.Equal(HttpStatusCode.Accepted, reply.StatusCode);
        var id = (await reply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await Drive(() => JobOn(c, id) != null);
        var other = await client.PostAsJsonAsync("/api/jobs", new { body.prompt, body.title, externalOnly = true,
            targetComputer = new { nodeId = Guid.NewGuid(), name = "Studio" } });
        var otherId = (await other.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        Assert.NotEqual(id, otherId);
        var offline = await client.GetFromJsonAsync<JsonObject>($"/api/jobs/{otherId}");
        Assert.Equal("target-offline", offline!["waiting"]!["reason"]!.GetValue<string>());
        var wf = WorkflowRequest(Card(1));
        wf["definition"]!["targetComputer"] = JsonSerializer.SerializeToNode(target);
        var preview = await client.PostAsJsonAsync("/api/diagnostics/preview", wf["definition"]);
        var matrix = (await preview.Content.ReadFromJsonAsync<JsonObject>())!["cards"]![0]!["matrix"]!.AsArray();
        Assert.Equal(peer, Assert.Single(matrix)!["id"]!.GetValue<Guid>());
        var run = await client.PostAsJsonAsync("/api/workflows", wf);
        Assert.Equal(HttpStatusCode.Accepted, run.StatusCode);
        var step = (await run.Content.ReadFromJsonAsync<JsonObject>())!["jobs"]![0]!["jobId"]!.GetValue<Guid>();
        await Drive(() => JobOn(c, step) != null);
        Assert.Equal(JobStatus.Queued, JobOn(a, id)!.Status);
        b.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (req, write, _) =>
        {
            if (req.Environment?.TryGetValue("TUTTI_OUTPUT_FILE", out var file) == true && file is not null)
                File.WriteAllText(file, "TUTTI_OK\ndone");
            await write("done");
            return new AgentRunResult(0, false);
        };
        var clientB = await b.CreateSessionClientAsync();
        (await clientB.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Succeeded && JobOn(a, step)?.Status == JobStatus.Succeeded);
        Assert.Equal(peer, JobOn(a, id)!.Node);
        Assert.Equal(peer, JobOn(a, step)!.Node);
        Assert.Equal(JobStatus.Queued, JobOn(a, otherId)!.Status);
    }

    [Fact]
    public async Task Rejects_mutually_exclusive_and_malformed_external_only_values()
    {
        await using var node = new TestNode().JoinFactory(Studio);
        var client = await node.CreateSessionClientAsync();

        var malformed = await client.PostAsJsonAsync("/api/jobs", new
        {
            title = "Invalid", prompt = "Invalid", externalOnly = true,
            targetComputer = new { nodeId = Guid.Empty, name = "Studio" },
        });
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);

        var both = await client.PostAsJsonAsync("/api/jobs", new
        {
            title = "Both",
            prompt = "Invalid",
            localOnly = true,
            externalOnly = true,
        });
        Assert.Equal(HttpStatusCode.BadRequest, both.StatusCode);

        var nonBool = await client.PostAsJsonAsync("/api/jobs", new
        {
            title = "NonBool",
            prompt = "Invalid",
            externalOnly = "yes",
        });
        Assert.Equal(HttpStatusCode.BadRequest, nonBool.StatusCode);

        var wfBoth = WorkflowRequest(Card(1));
        wfBoth["definition"]!["localOnly"] = true;
        var wfResp = await client.PostAsJsonAsync("/api/workflows", wfBoth);
        Assert.Equal(HttpStatusCode.BadRequest, wfResp.StatusCode);
    }

    [Fact]
    public async Task Single_accepting_node_never_claims_its_own_external_only_job_and_reports_no_other_computer()
    {
        await using var node = new TestNode().JoinFactory(Studio);
        await node.InstallFakeAgentAsync();
        var client = await node.CreateSessionClientAsync();
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true, slots = 2 })).EnsureSuccessStatusCode();

        var reply = await client.PostAsJsonAsync("/api/jobs", new
        {
            title = "External work",
            prompt = "Run somewhere else",
            externalOnly = true,
        });
        Assert.Equal(HttpStatusCode.Accepted, reply.StatusCode);
        var id = (await reply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        // Give the worker plenty of opportunity to claim it if eligibility were wrong.
        await Task.Delay(150);
        var detail = (await client.GetFromJsonAsync<JsonObject>($"/api/jobs/{id}"))!;
        Assert.Equal("Queued", detail["status"]!.GetValue<string>());
        Assert.True(detail["draft"]!["externalOnly"]!.GetValue<bool>());
        Assert.Equal("no-other-computer", detail["waiting"]!["reason"]!.GetValue<string>());
        Assert.Contains("No other computer", detail["waiting"]!["message"]!.GetValue<string>());
    }

    [Fact]
    public async Task Peer_claims_and_runs_external_only_job_while_origin_never_does()
    {
        var a = Node("a");
        var b = Node("b");
        await a.InstallFakeAgentAsync();
        await b.InstallFakeAgentAsync();
        await Drive(() =>
            a.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 1 &&
            b.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 1);

        var originId = a.Services.GetRequiredService<LocalLedger>().NodeId;
        var peerId = b.Services.GetRequiredService<LocalLedger>().NodeId;
        var clientA = await a.CreateSessionClientAsync();
        var clientB = await b.CreateSessionClientAsync();

        // Only origin is accepting initially -> stays Queued with other-computer waiting message.
        (await clientA.PutAsJsonAsync("/api/node/settings", new { accepting = true, slots = 2 })).EnsureSuccessStatusCode();
        (await clientB.PutAsJsonAsync("/api/node/settings", new { accepting = false, slots = 2 })).EnsureSuccessStatusCode();
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.NodeId == peerId && !p.Accepting));

        var reply = await clientA.PostAsJsonAsync("/api/jobs", new
        {
            title = "External peer run",
            prompt = "Run on B",
            externalOnly = true,
        });
        Assert.Equal(HttpStatusCode.Accepted, reply.StatusCode);
        var id = (await reply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        await Drive(() => JobOn(b, id) != null);
        var waiting = (await clientA.GetFromJsonAsync<JsonObject>($"/api/jobs/{id}"))!["waiting"]!;
        Assert.Equal("no-computer-accepting", waiting["reason"]!.GetValue<string>());
        Assert.Contains("No other computer", waiting["message"]!.GetValue<string>());
        Assert.Equal(JobStatus.Queued, JobOn(a, id)!.Status);

        // Now B accepts -> B runs it and A converges to Succeeded with B as the worker.
        b.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, _) =>
        {
            await write("Ran externally");
            return new AgentRunResult(0, false);
        };
        (await clientB.PutAsJsonAsync("/api/node/settings", new { accepting = true, slots = 2 })).EnsureSuccessStatusCode();
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Succeeded);
        var done = JobOn(a, id)!;
        Assert.Equal(peerId, done.Node);
        Assert.NotEqual(originId, done.Node);
    }

    [Fact]
    public async Task External_only_waiting_reports_missing_capabilities_when_peer_lacks_them()
    {
        var a = Node("a");
        var b = Node("b");
        await a.InstallFakeAgentAsync();
        await b.InstallFakeAgentAsync();
        var clientA = await a.CreateSessionClientAsync();
        var clientB = await b.CreateSessionClientAsync();
        (await clientA.PutAsJsonAsync("/api/node/settings", new { accepting = true, labels = new[] { "cuda" } })).EnsureSuccessStatusCode();
        (await clientB.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online && p.Accepting) == 1);

        var reply = await clientA.PostAsJsonAsync("/api/jobs", new
        {
            title = "Needs remote GPU",
            prompt = "Run on another GPU box",
            requiredCapabilities = new[] { "label:cuda" },
            externalOnly = true,
        });
        Assert.Equal(HttpStatusCode.Accepted, reply.StatusCode);
        var id = (await reply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var waiting = (await clientA.GetFromJsonAsync<JsonObject>($"/api/jobs/{id}"))!["waiting"]!;
        Assert.Equal("missing-capabilities", waiting["reason"]!.GetValue<string>());
        Assert.Contains("No other computer", waiting["message"]!.GetValue<string>());
    }

    [Fact]
    public async Task Deduplicates_independently_preserves_on_retry_blocks_local_dependency_and_filters_queries_and_templates()
    {
        await using var node = new TestNode().JoinFactory(Studio);
        var client = await node.CreateSessionClientAsync();
        const string prompt = "Same prompt everywhere";

        async Task<Guid> Submit(bool local, bool external)
        {
            var body = new JsonObject { ["title"] = "Job", ["prompt"] = prompt };
            if (local) body["localOnly"] = true;
            if (external) body["externalOnly"] = true;
            var resp = await client.PostAsJsonAsync("/api/jobs", body);
            Assert.Equal(HttpStatusCode.Accepted, resp.StatusCode);
            return (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        }

        var sharedId = await Submit(false, false);
        var localId = await Submit(true, false);
        var externalId = await Submit(false, true);
        var externalDup = await Submit(false, true);
        Assert.Equal(3, new[] { sharedId, localId, externalId }.Distinct().Count());
        Assert.Equal(externalId, externalDup);

        // External cannot depend on LocalOnly.
        var badDep = await client.PostAsJsonAsync("/api/jobs", new
        {
            title = "Leak",
            prompt = "Try reading local",
            externalOnly = true,
            dependsOn = new[] { localId },
        });
        Assert.Equal(HttpStatusCode.BadRequest, badDep.StatusCode);

        // Any scope can depend on ExternalOnly.
        var okDep = await client.PostAsJsonAsync("/api/jobs", new
        {
            title = "After external",
            prompt = "Follow external",
            dependsOn = new[] { externalId },
        });
        Assert.Equal(HttpStatusCode.Accepted, okDep.StatusCode);

        // Query filter place=external-only returns only external jobs.
        var filtered = (await client.GetFromJsonAsync<JsonObject>("/api/jobs?place=external-only"))!;
        Assert.Equal(1, filtered["total"]!.GetValue<int>());
        Assert.Equal(externalId, filtered["items"]![0]!["jobId"]!.GetValue<Guid>());
        Assert.True(filtered["items"]![0]!["externalOnly"]!.GetValue<bool>());

        // Retry preserves externalOnly.
        (await client.PostAsync($"/api/jobs/{externalId}/cancel", null)).EnsureSuccessStatusCode();
        var retryResp = await client.PostAsync($"/api/jobs/{externalId}/retry", null);
        Assert.Equal(HttpStatusCode.Accepted, retryResp.StatusCode);
        var retryId = (await retryResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        Assert.True(node.Services.GetRequiredService<LedgerStore>().GetJob(retryId)!.Draft.ExternalOnly);

        // Job template persists and lists externalOnly.
        var templateId = Guid.NewGuid();
        var save = await client.PostAsJsonAsync("/api/jobs/templates", new
        {
            id = templateId,
            revision = 0,
            definition = new { title = "Remote template", prompt = "Do remotely", externalOnly = true },
        });
        save.EnsureSuccessStatusCode();
        var list = (await client.GetFromJsonAsync<JsonArray>("/api/jobs/templates"))!;
        Assert.True(list.Single(t => t!["id"]!.GetValue<Guid>() == templateId)!["externalOnly"]!.GetValue<bool>());
    }

    [Fact]
    public async Task External_only_workflow_propagates_rejects_conflicts_and_excludes_origin_in_preview_and_forecast()
    {
        await using var node = new TestNode().JoinFactory(Studio);
        await node.InstallFakeAgentAsync();
        var client = await node.CreateSessionClientAsync();
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true, slots = 2 })).EnsureSuccessStatusCode();
        var originId = node.Services.GetRequiredService<LocalLedger>().NodeId;

        var childDef = new JsonObject
        {
            ["title"] = "Child",
            ["cards"] = new JsonArray(Card(1)),
        };
        var req = WorkflowRequest(
            Card(1),
            new JsonObject
            {
                ["id"] = 2,
                ["x"] = 400,
                ["y"] = 40,
                ["title"] = "Nested",
                ["prompt"] = "",
                ["kind"] = "workflow",
                ["after"] = new JsonArray(1),
                ["workflow"] = childDef,
            });

        // Preview excludes local computer.
        var previewResp = await client.PostAsJsonAsync("/api/diagnostics/preview", req["definition"]);
        previewResp.EnsureSuccessStatusCode();
        var preview = (await previewResp.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.All(preview["cards"]!.AsArray(), c => Assert.Empty(c!["matrix"]!.AsArray()));

        // Nested conflict rejected (ExternalOnly parent with LocalOnly child, and vice versa).
        var conflictChild = JsonNode.Parse(req.ToJsonString())!.AsObject();
        conflictChild["id"] = Guid.NewGuid();
        conflictChild["definition"]!["cards"]![1]!["workflow"]!["localOnly"] = true;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/workflows", conflictChild)).StatusCode);

        var conflictParent = JsonNode.Parse(req.ToJsonString())!.AsObject();
        conflictParent["id"] = Guid.NewGuid();
        conflictParent["definition"]!["localOnly"] = true;
        conflictParent["definition"]!["externalOnly"] = false;
        conflictParent["definition"]!["cards"]![1]!["workflow"]!["externalOnly"] = true;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/workflows", conflictParent)).StatusCode);

        // Start workflow -> root job has externalOnly and cannot be reused with different scope.
        var started = await client.PostAsJsonAsync("/api/workflows", req);
        started.EnsureSuccessStatusCode();
        var run = (await started.Content.ReadFromJsonAsync<JsonObject>())!;
        var rootJobId = run["jobs"]![0]!["jobId"]!.GetValue<Guid>();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        Assert.True(ledger.GetJob(rootJobId)!.Draft.ExternalOnly);

        // Forecast excludes origin node for externalOnly job.
        using (var scope = node.Services.CreateScope())
        {
            var forecast = scope.ServiceProvider.GetRequiredService<QueueForecast>().Read(60, CancellationToken.None);
            Assert.DoesNotContain(forecast.Attempts, a => a.JobId == rootJobId && a.Node == originId);
        }

        // Cannot reuse run ID with different scope.
        var mutated = JsonNode.Parse(req.ToJsonString())!.AsObject();
        mutated["definition"]!["externalOnly"] = false;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/workflows", mutated)).StatusCode);

        // Completing root job launches nested child whose job inherits externalOnly.
        var local = node.Services.GetRequiredService<LocalLedger>();
        var peer = Guid.NewGuid();
        local.Record(new JobClaimed { JobId = rootJobId, Node = peer });
        local.Record(new JobCompleted { JobId = rootJobId, Node = peer, Outcome = JobOutcome.Succeeded, ExitCode = 0 });
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var updatedRun = (await client.GetFromJsonAsync<JsonObject>($"/api/workflows/{req["id"]!.GetValue<Guid>()}"))!;
        var childRunId = updatedRun["subRuns"]![0]!["runId"]!.GetValue<Guid>();
        var childRun = (await client.GetFromJsonAsync<JsonObject>($"/api/workflows/{childRunId}"))!;
        var childJobId = childRun["jobs"]![0]!["jobId"]!.GetValue<Guid>();
        Assert.True(ledger.GetJob(childJobId)!.Draft.ExternalOnly);
    }

    [Fact]
    public async Task Cli_submit_external_only_sets_flag_and_rejects_local_plus_external()
    {
        await using var node = new TestNode();
        var url = node.OnRealPort();
        node.JoinFactory(Studio);
        var (secret, _) = await JobEventStreamTests.TokenAsync(node, "cli");
        var env = new Dictionary<string, string> { ["TUTTI_URL"] = url, ["TUTTI_TOKEN"] = secret };
        var folder = Directory.CreateTempSubdirectory("tutti-cli-ext-").FullName;
        try
        {
            var both = await TuttiCliTests.TuttiAsync(["submit", "--local-only", "--external-only", "Bad"], env, folder);
            Assert.NotEqual(0, both.Exit);

            var ok = await TuttiCliTests.TuttiAsync(["submit", "--external-only", "Run remotely"], env, folder);
            Assert.Equal(0, ok.Exit);
            var id = Guid.Parse(ok.Out.Trim());
            Assert.True(node.Services.GetRequiredService<LedgerStore>().GetJob(id)!.Draft.ExternalOnly);
        }
        finally
        {
            try { Directory.Delete(folder, true); } catch (IOException) { }
        }
    }
}
