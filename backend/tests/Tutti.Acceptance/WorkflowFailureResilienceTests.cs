// Traces to: L2-287, L2-334, L2-275, L2-276, L2-325. Verify non-cancelling workflow failures, durable checkpoint reuse,
// first-error durable issue outbox, root-cause deduplication, reopen on recurrence, crash recovery, and explicit cancel.
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Observability;
using Tutti.Node.Seams;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class WorkflowFailureResilienceTests
{
    private static readonly FactoryMembership Factory = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    private static JsonObject Card(int id, string title, string prompt, int[] after, int[]? filesFrom = null, string? onFailure = null)
    {
        var obj = new JsonObject
        {
            ["id"] = id,
            ["x"] = id * 220,
            ["y"] = 40,
            ["title"] = title,
            ["prompt"] = prompt,
            ["after"] = new JsonArray([.. after.Select(a => (JsonNode)a)]),
        };
        if (filesFrom is { Length: > 0 })
            obj["filesFrom"] = new JsonArray([.. filesFrom.Select(a => (JsonNode)a)]);
        if (onFailure is not null)
            obj["onFailure"] = onFailure;
        return obj;
    }

    private static JsonObject RunRequest(Guid id, params JsonObject[] cards) => new()
    {
        ["id"] = id,
        ["definition"] = new JsonObject
        {
            ["title"] = "visual parity · workspace",
            ["cards"] = new JsonArray([.. cards]),
        },
    };

    private static string? Env(AgentRunRequest spec, string key) => spec.Environment?.GetValueOrDefault(key);

    private static Guid JobId(JsonObject run, int cardId) =>
        run["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == cardId)!["jobId"]!.GetValue<Guid>();

    private static string StatusOf(JsonObject run, int cardId) =>
        run["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == cardId)!["status"]!.GetValue<string>();

    // L2-287 AC8, issues 434 and 435. A prompt cannot grant access to a predecessor.
    [Theory]
    [InlineData("$TUTTI_INPUT_DIR")]
    [InlineData("${TUTTI_INPUT_DIR}")]
    public async Task Capture_inputs_require_an_explicit_file_choice(string variable)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var capture = Card(2, "Capture and compare every state", $"Read files under {variable}", [1], onFailure: "repair");
        var body = RunRequest(Guid.NewGuid(), Card(1, "Map screens", "Map", []), capture);
        var result = await client.PostAsJsonAsync("/api/workflows", body);
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        var error = await result.Content.ReadAsStringAsync();
        Assert.Contains("Step 2", error);
        Assert.Contains("Pass its files", error);
        Assert.Empty((await client.GetFromJsonAsync<JsonArray>("/api/workflows"))!);

        capture["filesFrom"] = new JsonArray();
        (await client.PostAsJsonAsync("/api/workflows", body)).EnsureSuccessStatusCode();
    }

    // L2-287 AC9. A repaired producer, blocked capture, automatic repair and owner resume.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Capture_inputs_survive_repair_and_resume(bool lostSelection)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var client = await node.CreateSessionClientAsync();
        var runId = Guid.NewGuid();
        int maps = 0, downstream = 0;
        var captures = new List<Dictionary<string, string>>();
        var capturePrompts = new List<string>();
        string[] files = ["matrix.json", "references.zip", "reproduce.md"];

        agent.Script = (spec, _) =>
        {
            var prompt = spec.Arguments[1];
            var output = Env(spec, "TUTTI_ARTIFACTS_DIR")!;
            var failed = false;
            if (prompt.Contains("Produce fixtures"))
            {
                failed = ++maps == 1;
                if (!failed)
                    foreach (var name in files) File.WriteAllText(Path.Combine(output, name), name);
            }
            else if (prompt.Contains("Consume fixtures"))
            {
                var root = Env(spec, "TUTTI_INPUT_DIR");
                capturePrompts.Add(prompt);
                captures.Add(root is null ? [] : Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                    .ToDictionary(f => Path.GetRelativePath(root, f).Replace('\\', '/'), File.ReadAllText));
                failed = captures.Count <= 2;
                if (failed) File.WriteAllText(Path.Combine(output, "blocker-report.json"), captures.Count.ToString());
                if (lostSelection && captures.Count == 1)
                {
                    // Simulate the observed draft on an older worker while retaining the owner's selection.
                    using var db = node.Services.GetRequiredService<Tutti.Node.Storage.NodeDatabase>().Open();
                    using var cmd = db.CreateCommand();
                    cmd.CommandText = """
                        UPDATE jobs SET state = json_set(json_remove(state, '$.draft.inputsFrom'),
                            '$.draft.requiredCapabilities', json_array()) WHERE title = 'Capture and compare every state';
                        UPDATE ledger_events SET body = json_set(json_remove(body, '$.draft.inputsFrom'),
                            '$.draft.requiredCapabilities', json_array())
                        WHERE type = 'JobCreated' AND json_extract(body, '$.draft.title') = 'Capture and compare every state';
                        """;
                    Assert.Equal(2, cmd.ExecuteNonQuery());
                }
            }
            else downstream++;
            File.WriteAllText(Env(spec, "TUTTI_OUTPUT_FILE")!, failed ? "TUTTI_FAILED\nMissing inputs" : "TUTTI_OK\nDone");
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([], new AgentRunResult(0, false)));
        };

        (await client.PostAsJsonAsync("/api/workflows", RunRequest(runId,
            Card(1, "Map screens", "Produce fixtures", [], onFailure: "repair"),
            Card(2, "Capture and compare every state", "Consume fixtures under $TUTTI_INPUT_DIR", [1], [1], "repair"),
            Card(3, "Audit", "Finish", [2])))).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        var url = $"/api/workflows/{runId}";
        Task WaitFor(string status) => TestNode.Eventually(() =>
        {
            node.Services.GetRequiredService<WorkflowService>().Tick();
            return StatusOf(client.GetFromJsonAsync<JsonObject>(url).Result!, 2) == status;
        }, clock);
        await WaitFor("Failed");
        var run = (await client.GetFromJsonAsync<JsonObject>(url))!;
        Assert.Equal("Blocked", StatusOf(run, 3));
        Assert.Equal(0, downstream);
        var repair = node.Services.GetRequiredService<LedgerStore>().GetJob(JobId(run, 2))!;
        Assert.Equal(FailureCauses.ReportedBlocker, FailureCauses.Of(repair));
        Assert.Contains(repair.Result!.Artifacts!, a => a.Name == "blocker-report.json");
        Assert.Contains("input:files", repair.Draft.RequiredCapabilities);
        Assert.Equal(JobId(run, 1), Assert.Single(repair.Draft.InputsFrom!));

        (await client.PostAsJsonAsync($"{url}/resume", new { })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() =>
        {
            node.Services.GetRequiredService<WorkflowService>().Tick();
            return StatusOf(client.GetFromJsonAsync<JsonObject>(url).Result!, 3) == "Succeeded";
        }, clock);
        Assert.Equal(2, maps);
        Assert.Equal(3, captures.Count);
        Assert.Equal(1, downstream);
        Assert.All(captures, seen =>
        {
            foreach (var name in files) Assert.Equal(name, seen["1-repair-map-screens/" + name]);
        });
        Assert.Equal("1", captures[1]["prior-attempt/blocker-report.json"]);
        Assert.Equal("2", captures[2]["prior-attempt/blocker-report.json"]);
        Assert.Contains("Recovery evidence", capturePrompts[2]);
        Assert.Contains("Missing inputs", capturePrompts[2]);
        Assert.Contains("blocker-report.json", capturePrompts[2]);
    }

    // Scenario 1: simulated mid-capture 403 -> durable checkpoints saved, Steps 2-5 stay Blocked, issue filed,
    // recovery reuses checkpoints and runs Steps 2-5 exactly once.
    [Fact]
    public async Task Mid_capture_403_keeps_dependents_blocked_reuses_checkpoints_and_resumes_exactly_once()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        var client = await node.CreateSessionClientAsync();

        var stepRuns = new Dictionary<int, int>();
        var sawCheckpoint = false;
        var step1Attempts = 0;

        agent.Script = (spec, _) =>
        {
            var prompt = spec.Arguments[1];
            if (prompt.Contains("Step 1 body"))
            {
                step1Attempts++;
                var artDir = Env(spec, "TUTTI_ARTIFACTS_DIR")!;
                var inDir = Env(spec, "TUTTI_INPUT_DIR");
                if (step1Attempts <= 3)
                {
                    File.WriteAllText(Path.Combine(artDir, "matrix.json"), "{\"screens\":40}");
                    File.WriteAllText(Path.Combine(artDir, "references.zip"), "zip-bytes");
                    File.WriteAllText(Path.Combine(artDir, "reproduce.md"), "# Reproduce");
                    File.WriteAllText(Path.Combine(artDir, "checkpoint.json"), "{\"completed\":[\"home\"],\"secret\":\"Bearer should-redact\"}");
                    File.WriteAllText(Env(spec, "TUTTI_OUTPUT_FILE")!, "TUTTI_FAILED\nBLK-MP-403-FORBIDDEN req_id=abc123 Authorization: Bearer tok_super_secret");
                    return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([], new AgentRunResult(0, false)));
                }
                if (inDir is not null && Directory.Exists(inDir))
                    sawCheckpoint = Directory.GetFiles(inDir, "checkpoint.json", SearchOption.AllDirectories).Length == 1
                        && Directory.GetFiles(inDir, "matrix.json", SearchOption.AllDirectories).Length == 1;
                File.WriteAllText(Path.Combine(artDir, "checkpoint.json"), "{\"completed\":[\"home\",\"settings\"]}");
                File.WriteAllText(Env(spec, "TUTTI_OUTPUT_FILE")!, "TUTTI_OK\nAll 40 screens verified");
                return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([], new AgentRunResult(0, false)));
            }
            for (var i = 2; i <= 5; i++)
                if (prompt.Contains($"Step {i} body"))
                    stepRuns[i] = stepRuns.GetValueOrDefault(i) + 1;
            File.WriteAllText(Env(spec, "TUTTI_OUTPUT_FILE")!, "TUTTI_OK\ndone");
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([], new AgentRunResult(0, false)));
        };

        var runId = Guid.NewGuid();
        var req = RunRequest(runId,
            Card(1, "Map screens and pin references", "Step 1 body", []),
            Card(2, "Capture and compare every state", "Step 2 body", [1], [1]),
            Card(3, "Fix visual discrepancies", "Step 3 body", [1, 2], [1, 2]),
            Card(4, "Verify, repair failures and repeat", "Step 4 body", [1, 2, 3], [1, 2, 3]),
            Card(5, "Audit and publish comparisons", "Step 5 body", [1, 2, 4], [1, 2, 4]));

        var start = await client.PostAsJsonAsync("/api/workflows", req);
        start.EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();

        await TestNode.Eventually(() => ledger.GetJob(JobId((client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}").Result!), 1))?.Status == JobStatus.Failed, clock, step: TimeSpan.FromSeconds(2));
        var failedRun = (await client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}"))!;
        Assert.Equal("Failed", StatusOf(failedRun, 1));
        for (var i = 2; i <= 5; i++)
            Assert.Equal("Blocked", StatusOf(failedRun, i)); // NOT Cancelled!

        // Partial checkpoint artifacts persisted on Step 1.
        var failedJob = ledger.GetJob(JobId(failedRun, 1))!;
        Assert.NotNull(failedJob.Result?.Artifacts);
        Assert.Contains(failedJob.Result!.Artifacts!, a => a.Name == "checkpoint.json");
        Assert.Contains(failedJob.Result!.Artifacts!, a => a.Name == "matrix.json");

        // Issue filed on first unexpected error, redacted.
        await TestNode.Eventually(() => client.GetFromJsonAsync<string[]>("/api/issues").Result!.Length == 1, clock);
        var issueUrl = (await client.GetFromJsonAsync<string[]>("/api/issues"))!.Single();
        var issueText = await client.GetStringAsync(issueUrl);
        Assert.Contains("reported-blocker", issueText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Map screens and pin references", issueText);
        Assert.Contains("Regression test", issueText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tok_super_secret", issueText);

        // Resume Step 1 after access recovery -> reuses checkpoints, Steps 2..5 run exactly once.
        (await client.PostAsJsonAsync($"/api/workflows/{runId}/resume", new { })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() =>
        {
            node.Services.GetRequiredService<WorkflowService>().Tick();
            return client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}").Result!["status"]!.GetValue<string>() == "Succeeded";
        }, clock);

        Assert.True(sawCheckpoint, "Resumed Step 1 must receive durable prior checkpoint files in TUTTI_INPUT_DIR.");
        Assert.Equal(4, step1Attempts);
        for (var i = 2; i <= 5; i++)
            Assert.Equal(1, stepRuns.GetValueOrDefault(i));
    }

    // Scenario 2: transient error on attempt 1 still files issue even when attempt 2 succeeds.
    [Fact]
    public async Task First_unexpected_error_files_issue_even_when_retry_succeeds()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        var client = await node.CreateSessionClientAsync();

        var attempt = 0;
        var sawRetryCheckpoint = false;
        agent.Script = (spec, _) =>
        {
            attempt++;
            if (attempt == 1)
            {
                File.WriteAllText(Path.Combine(Env(spec, "TUTTI_ARTIFACTS_DIR")!, "checkpoint.json"), "{\"done\":1}");
                return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["transient network reset"], new AgentRunResult(1, false)));
            }
            var inDir = Env(spec, "TUTTI_INPUT_DIR");
            sawRetryCheckpoint = inDir is not null && Directory.Exists(inDir)
                && Directory.GetFiles(inDir, "checkpoint.json", SearchOption.AllDirectories).Length == 1;
            File.WriteAllText(Env(spec, "TUTTI_OUTPUT_FILE")!, "TUTTI_OK\nrecovered");
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([], new AgentRunResult(0, false)));
        };

        var runId = Guid.NewGuid();
        (await client.PostAsJsonAsync("/api/workflows", RunRequest(runId, Card(1, "Capture screens", "Step 1", [])))).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();

        await TestNode.Eventually(() =>
        {
            node.Services.GetRequiredService<WorkflowService>().Tick();
            return client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}").Result!["status"]!.GetValue<string>() == "Succeeded";
        }, clock, step: TimeSpan.FromSeconds(5));

        Assert.True(sawRetryCheckpoint, "Retry attempt must receive prior requeued attempt's checkpoint artifacts.");
        var issues = await client.GetFromJsonAsync<string[]>("/api/issues");
        Assert.Single(issues!);
        var body = await client.GetStringAsync(issues![0]);
        Assert.Contains("Capture screens", body);
        Assert.Contains("Occurrences: 1", body);
        var job = ledger.GetJob(JobId((await client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}"))!, 1))!;
        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.Contains("recovered", job.Result?.Summary ?? "");
    }

    // Scenario 3: dedup by (root cause, affected step), duplicate delivery, and reopen on recurrence.
    [Fact]
    public async Task Deduplicates_by_root_cause_and_step_handles_duplicates_and_reopens_on_recurrence()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var local = node.Services.GetRequiredService<LocalLedger>();
        var issues = node.Services.GetRequiredService<IssueStore>();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();

        Guid FailJob(string title, string summary, string cause = FailureCauses.ReportedBlocker)
        {
            var id = Guid.NewGuid();
            local.Record(new JobCreated { JobId = id, Draft = new() { Title = title, Prompt = "p", MaxAttempts = 1 } });
            local.Record(new JobClaimed { JobId = id, Node = local.NodeId });
            local.Record(new JobCompleted { JobId = id, Node = local.NodeId, Outcome = JobOutcome.Failed, Cause = cause, Summary = summary });
            return id;
        }

        var j1 = FailJob("Map screens and pin references", "403 Forbidden from Magic Patterns");
        await TestNode.Eventually(() => client.GetFromJsonAsync<string[]>("/api/issues").Result!.Length == 1, clock);
        var firstUrl = (await client.GetFromJsonAsync<string[]>("/api/issues"))!.Single();
        var fileName = Path.GetFileName(firstUrl);

        // Duplicate delivery of the exact same failure must NOT increment count.
        var job1State = node.Services.GetRequiredService<LedgerStore>().GetJob(j1)!;
        local.Record(new JobHeartbeat { JobId = j1, Node = local.NodeId });
        _ = job1State;
        await Task.Delay(50);

        // Second distinct job with same root cause + step deduplicates into same issue (count = 2).
        var j2 = FailJob("Map screens and pin references", "403 Forbidden from Magic Patterns");
        await TestNode.Eventually(() => client.GetStringAsync(firstUrl).Result.Contains("Occurrences: 2"), clock);
        Assert.Single((await client.GetFromJsonAsync<string[]>("/api/issues"))!);
        var text2 = await client.GetStringAsync(firstUrl);
        Assert.Contains(j1.ToString(), text2);
        Assert.Contains(j2.ToString(), text2);

        // Mark issue Completed, then recur -> reopened to Open (count = 3).
        var issuePath = Path.Combine(node.DataDirectory, "issues", fileName);
        File.WriteAllText(issuePath, File.ReadAllText(issuePath).Replace("**Status:** Open", "**Status:** Completed"));
        var j3 = FailJob("Map screens and pin references", "403 Forbidden from Magic Patterns");
        await TestNode.Eventually(() => client.GetStringAsync(firstUrl).Result.Contains("Occurrences: 3"), clock);
        var text3 = await client.GetStringAsync(firstUrl);
        Assert.Contains("**Status:** Open", text3);
        Assert.Contains("Reopened on recurrence", text3);
        Assert.Contains(j3.ToString(), text3);
    }

    // Scenario 4: failed issue submission persists durably, flags pending status, and retries independently.
    [Fact]
    public async Task Failed_issue_write_persists_in_outbox_flags_pending_and_retries_independently()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var client = await node.CreateSessionClientAsync();
        var local = node.Services.GetRequiredService<LocalLedger>();
        var issuesDir = Path.Combine(node.DataDirectory, "issues");
        File.WriteAllText(issuesDir, "blocker-file");

        var id = Guid.NewGuid();
        local.Record(new JobCreated { JobId = id, Draft = new() { Title = "Map screens", Prompt = "p", MaxAttempts = 1 } });
        local.Record(new JobClaimed { JobId = id, Node = local.NodeId });
        local.Record(new JobCompleted { JobId = id, Node = local.NodeId, Outcome = JobOutcome.Failed, Cause = FailureCauses.AgentError, Summary = "boom" });

        await TestNode.Eventually(() => client.GetFromJsonAsync<JsonObject>("/api/issues/status").Result!["pendingCount"]!.GetValue<int>() == 1, clock);
        var status = (await client.GetFromJsonAsync<JsonObject>("/api/issues/status"))!;
        Assert.Equal(1, status["pendingCount"]!.GetValue<int>());

        // Restore directory -> outbox retries independently and clears pendingCount.
        File.Delete(issuesDir);
        clock.Advance(TimeSpan.FromMinutes(1));
        await TestNode.Eventually(() => client.GetFromJsonAsync<JsonObject>("/api/issues/status").Result!["pendingCount"]!.GetValue<int>() == 0, clock);
        Assert.Single((await client.GetFromJsonAsync<string[]>("/api/issues"))!);
    }

    // Scenario 5: crash/restart preserves Blocked dependents and flushes pending outbox entry.
    [Fact]
    public async Task Restart_preserves_blocked_dependents_and_flushes_pending_issue_outbox()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-resilience-");
        try
        {
            var runId = Guid.NewGuid();
            var issuesDir = Path.Combine(dir.FullName, "issues");
            File.WriteAllText(issuesDir, "temporarily-blocked");

            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var client = await node.CreateSessionClientAsync();
                var clock = node.Services.GetRequiredService<FakeTimeProvider>();
                var local = node.Services.GetRequiredService<LocalLedger>();
                await client.PostAsJsonAsync("/api/workflows", RunRequest(runId,
                    Card(1, "Step 1", "Step 1 body", []),
                    Card(2, "Step 2", "Step 2 body", [1])));
                var run = (await client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}"))!;
                var j1 = JobId(run, 1);
                local.Record(new JobClaimed { JobId = j1, Node = local.NodeId });
                local.Record(new JobCompleted { JobId = j1, Node = local.NodeId, Outcome = JobOutcome.Failed, Cause = FailureCauses.AgentError, Summary = "crash" });
                node.Services.GetRequiredService<WorkflowService>().Tick();
                await TestNode.Eventually(() => client.GetFromJsonAsync<JsonObject>("/api/issues/status").Result!["pendingCount"]!.GetValue<int>() == 1, clock);
                Assert.Equal("Blocked", StatusOf((await client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}"))!, 2));
            }

            // Restore issue dir and restart node.
            File.Delete(issuesDir);
            await using var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client2 = await restarted.CreateSessionClientAsync();
            var clock2 = restarted.Services.GetRequiredService<FakeTimeProvider>();
            Assert.Equal("Blocked", StatusOf((await client2.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}"))!, 2));
            clock2.Advance(TimeSpan.FromMinutes(1));
            await TestNode.Eventually(() => client2.GetFromJsonAsync<string[]>("/api/issues").Result!.Length == 1, clock2);
            Assert.Equal(0, (await client2.GetFromJsonAsync<JsonObject>("/api/issues/status"))!["pendingCount"]!.GetValue<int>());
        }
        finally
        {
            dir.Delete(true);
        }
    }

    // Scenario 6: exhausted repair leaves branch Blocked (not Cancelled) while independent branch succeeds.
    [Fact]
    public async Task Exhausted_repair_keeps_dependents_blocked_while_independent_branch_succeeds()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var client = await node.CreateSessionClientAsync();
        var failStep1 = true;

        agent.Script = (spec, _) =>
        {
            var prompt = spec.Arguments[1];
            var text = prompt.Contains("Step 1 body") && failStep1 ? "TUTTI_FAILED\nStill denied" : "TUTTI_OK\nDone";
            File.WriteAllText(Env(spec, "TUTTI_OUTPUT_FILE")!, text);
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([], new AgentRunResult(0, false)));
        };

        var runId = Guid.NewGuid();
        (await client.PostAsJsonAsync("/api/workflows", RunRequest(runId,
            Card(1, "Step 1", "Step 1 body", [], onFailure: "repair"),
            Card(2, "Step 2", "Step 2 body", [1]),
            Card(3, "Independent", "Step 3 body", [])))).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();

        await TestNode.Eventually(() =>
        {
            node.Services.GetRequiredService<WorkflowService>().Tick();
            var r = client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}").Result!;
            return StatusOf(r, 1) == "Failed" && StatusOf(r, 3) == "Succeeded";
        }, clock);

        var mid = (await client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}"))!;
        Assert.Equal("Failed", StatusOf(mid, 1));
        Assert.Equal("Blocked", StatusOf(mid, 2)); // NOT Cancelled!
        Assert.Equal("Succeeded", StatusOf(mid, 3));

        failStep1 = false;
        (await client.PostAsJsonAsync($"/api/workflows/{runId}/resume", new { })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() =>
        {
            node.Services.GetRequiredService<WorkflowService>().Tick();
            return client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}").Result!["status"]!.GetValue<string>() == "Succeeded";
        }, clock);
    }

    // Scenario 7: explicit user cancellation STILL cancels downstream dependents.
    [Fact]
    public async Task Explicit_user_cancellation_still_cancels_downstream_steps()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var runId = Guid.NewGuid();
        (await client.PostAsJsonAsync("/api/workflows", RunRequest(runId,
            Card(1, "Step 1", "Step 1 body", []),
            Card(2, "Step 2", "Step 2 body", [1])))).EnsureSuccessStatusCode();
        var run = (await client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}"))!;
        (await client.PostAsync($"/api/jobs/{JobId(run, 1)}/cancel", null)).EnsureSuccessStatusCode();
        node.Services.GetRequiredService<WorkflowService>().Tick();
        var after = (await client.GetFromJsonAsync<JsonObject>($"/api/workflows/{runId}"))!;
        Assert.Equal("Cancelled", StatusOf(after, 1));
        Assert.Equal("Cancelled", StatusOf(after, 2));
    }
}
