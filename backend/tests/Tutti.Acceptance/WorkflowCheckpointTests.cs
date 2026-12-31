// Traces to: L2-113. Run the shipped workflow and isolated jobs through the owner API.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private const string Policy = "@github-checkpoints\nCheck, push and verify each change.\n@task\n";
    private const string Receipt = """
        {"repository":"https://github.com/example/project","branch":"main","commit":"0123456789abcdef0123456789abcdef01234567",
         "action":"pushed","checks":"npm test passed 12 cases","verification":"tip","summary":"Published the tested invoice module."}
        """;

    private static string Published(string receipt = Receipt) => "{\"checkpoints\":[" + receipt + "]}";

    // L2-113 AC8
    [Fact]
    public async Task Five_minute_publication_cards_have_one_bounded_attempt()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var bounded = Card(1);
        bounded["prompt"] = "@github-checkpoints\r\n@five-minute-limit\r\nPush and verify.\r\n@task\r\nFix discovery.";
        var ordinary = Card(2);
        ordinary["prompt"] = Policy + "@five-minute-limit\nReview the marker.";
        var run = await Start(owner, Request(bounded, ordinary));
        var store = node.Services.GetRequiredService<LedgerStore>();
        var draft = store.GetJob(JobId(run, 1))!.Draft;
        Assert.Equal(300, draft.TimeLimitSeconds);
        Assert.Equal(1, draft.MaxAttempts);
        Assert.Contains("git:publish", draft.RequiredCapabilities);
        Assert.Equal(OutputFormat.Json, draft.Output!.Format);
        var other = store.GetJob(JobId(run, 2))!.Draft;
        Assert.Null(other.TimeLimitSeconds);
        Assert.Equal(3, other.MaxAttempts);
    }

    // L2-113 AC1, AC9–12
    [Fact]
    public async Task GitHub_checkpoints_apply_to_every_software_development_card()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var bytes = await File.ReadAllBytesAsync(Path.Combine(DocsNode.RepoRoot(), "docs", "workflows",
            "software-development.workflow.json"));
        var response = await owner.PostAsync(Upload, new ByteArrayContent(bytes));
        response.EnsureSuccessStatusCode();
        var definition = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal(4, definition["parameters"]!.AsArray().Count);
        var run = await Start(owner, new JsonObject
        {
            ["id"] = Guid.NewGuid(), ["definition"] = definition,
            ["values"] = new JsonArray(Binding("repoDisplayName", "Invoice export"))
        });
        var store = node.Services.GetRequiredService<LedgerStore>();
        Assert.Equal(13, run["jobs"]!.AsArray().Count);
        await FinishDesign(node, owner, run);
        // L2-113 AC17: the generator is alone in a nested workflow, so the next step waits for its tasks.
        var implementation = definition["cards"]!.AsArray().Single(c => c!["id"]!.GetValue<int>() == 11)!["workflow"]!;
        Assert.Equal("auto", Assert.Single(implementation["cards"]!.AsArray())!["generation"]!.ToString());
        var implementing = await Start(owner, new JsonObject
        {
            ["id"] = Guid.NewGuid(), ["definition"] = implementation.DeepClone(),
            ["values"] = new JsonArray(Binding("repoDisplayName", "Invoice export"))
        });
        // L2-113 AC13: shared agent instructions exist before any other work starts.
        foreach (var card in definition["cards"]!.AsArray())
        {
            var after = card!["after"]!.AsArray().Select(a => a!.GetValue<int>()).ToArray();
            var cardId = card["id"]!.GetValue<int>();
            if (cardId == 1) Assert.Empty(after);
            else if (cardId == 13) Assert.Equal([1], after);
            else Assert.DoesNotContain(1, after);
            if (cardId == 3) Assert.Equal([2, 15], after);
            if (cardId == 16) Assert.Equal([3], after);
            if (cardId == 5) Assert.Equal([16], after);
            if (cardId is 2 or 4 or 6 or 8 or 15) Assert.Equal([13], after);
        }
        string? policy = null;
        foreach (var id in Enumerable.Range(1, 13).Append(15))
        {
            var draft = store.GetJob(id == 11 ? JobId(implementing, 1) : JobId(run, id))!.Draft;
            Assert.Contains("git:publish", draft.RequiredCapabilities);
            Assert.Contains("tool:git", draft.RequiredCapabilities);
            Assert.StartsWith("@github-checkpoints\n", draft.Prompt);
            var parts = draft.Prompt.Split("\n@task\n", 2);
            Assert.Equal(2, parts.Length);
            policy ??= parts[0];
            Assert.Equal(policy, parts[0]);
            Assert.Contains("every step", policy);
            Assert.Contains("SKILL.md", policy);
            Assert.Contains("completeness and quality over speed", policy);
            Assert.Contains("checkpoint summary", policy);
            Assert.Contains("missing required skill", policy);
        Assert.Contains("continue independent work", policy);
            Assert.Contains("verified revision", policy);
            Assert.DoesNotContain("Report failure if access is blocked.", policy);
            if (id == 5) Assert.Contains("repeat captures", parts[1]);
            Assert.Contains("implementing-issues", policy);
            Assert.Contains("implementing-incrementally", policy);
            foreach (var rule in new[] { "MUST use /implementing-issues and /implementing-incrementally", ".claude/skills/", ".agents/skills/",
                "NEVER start or call the backend", "Playwright Mock API", "page.route", "NEVER use a database",
                "override conflicting" })
                Assert.Contains(rule, policy);
            // L2-113 AC14: mandatory skills. AC15: fixed estimates.
            if (id switch
                {
                    4 => "MUST use the /engineering-requirements skill",
                    5 => "MUST use the /writing-html-mocks skill",
                    7 => "MUST use the /writing-software-design-documents skill",
                    12 => "MUST use the /extracting-design-systems skill",
                    _ => null
                } is { } skill) Assert.Contains(skill, parts[1]);
            if (id == 7) Assert.Contains("every requirement", parts[1]);
            if (id == 15)
                foreach (var rule in new[] { "at least five", "similar", "docs/research/design-benchmark.md", "rubric", "logo", "wordmark" })
                    Assert.Contains(rule, parts[1]);
            if (id == 3)
                foreach (var rule in new[] { "docs/research/design-benchmark.md", "initial design", "docs/design-rounds/scoreboard.md" })
                    Assert.Contains(rule, parts[1]);
            if (id == 9)
                foreach (var rule in new[] { "every expected user journey", "Name | Description | Estimate (days) | % Completed",
                    "at most 12 words", "intermediate developer", "never changes" })
                    Assert.Contains(rule, parts[1]);
            if (id is 10 or 11) Assert.Contains("Never change an estimate", parts[1]);
            foreach (var rule in new[] { "ATDD", "before production code", "expected failure",
                "Playwright", "Page Object Model", "locators", "regression" })
                Assert.Contains(rule, policy);
            if (id is 7 or 10 or 11)
            {
                Assert.Contains("ATDD", parts[1]);
                Assert.Contains("Playwright", parts[1]);
                Assert.Contains("Page Object Model", parts[1]);
            }
            Assert.Contains(id switch
            {
                1 => "GitHub", 2 or 3 => "Magic Patterns", 4 => "engineering-requirements",
                5 => "writing-html-mocks", 6 => "documentation", 7 => "writing-software-design-documents",
                8 => "creating-issues-viewer", 9 => "estimating-designs", 10 => "creating-issues",
                11 => "writing-feature-prompts", 13 => "documentation", 15 => "research", _ => "extracting-design-systems"
            }, parts[1]);
            if (id == 5)
                foreach (var check in new[] { "Magic Patterns", "manifest.json", "check_mocks.py",
                    "screenshot_mocks.py", "360", "768", "1280", "both themes", "keyboard" })
                    Assert.Contains(check, parts[1]);
            if (id == 13)
                foreach (var name in new[] { "AGENTS.md", "CLAUDE.md", "GEMINI.md", ".github/copilot-instructions.md",
                    ".cursorrules", ".windsurfrules", "Codex", "exactly one line: @AGENTS.md" })
                    Assert.Contains(name, parts[1]);
            if (id == 11)
            {
                Assert.Contains("4500 characters", parts[1]);
                Assert.True(policy.Length + "\n@task\n".Length + 4500 <= 8192);
            }
            Assert.Contains("15 minutes", policy);
            Assert.Contains("before the next", policy);
            Assert.Contains("never force-push", policy, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("~/projects/", policy);
            Assert.Contains("only if Tutti explicitly supplies read/write access", policy);
            Assert.Contains("Otherwise use a repository subdirectory inside the job workspace", policy);
            Assert.DoesNotContain("outside the job workspace", draft.Prompt);
            Assert.Contains("Verify the remote revision", policy);
            Assert.Contains("Invoice export", parts[1]);
            Assert.False(draft.PushBranch);
            Assert.Equal(OutputFormat.Json, draft.Output!.Format);
            var schema = draft.Output.Schema!.Value;
            Assert.True(OutputSchemas.IsValid(schema));
            Assert.True(schema.GetProperty("properties").TryGetProperty("checkpoints", out _));
            Assert.Equal(id == 11, schema.GetProperty("properties").TryGetProperty("tasks", out _));
        }
        Assert.Equal("Waiting", Batch(implementing)["state"]!.ToString());
    }

    // L2-113 AC19 to AC21: research, the initial design, ten rounds in order and the lock come before the mocks.
    private static async Task FinishDesign(TestNode node, HttpClient owner, JsonObject run)
    {
        var store = node.Services.GetRequiredService<LedgerStore>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        foreach (var id in new[] { 1, 13, 2, 15, 3 }) Succeed(node, JobId(run, id));
        service.Tick();
        var rounds = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{SubRun(run, 16)["runId"]}"))!;
        Assert.Equal(11, rounds["jobs"]!.AsArray().Count);
        for (var round = 1; round <= 11; round++)
        {
            var job = store.GetJob(JobId(rounds, round))!;
            Assert.Equal([round == 1 ? JobId(run, 3) : JobId(rounds, round - 1)], job.Draft.DependsOn);
            Assert.StartsWith("@github-checkpoints\n", job.Draft.Prompt);
            Assert.Null(store.GetJob(JobId(run, 5)));
            foreach (var rule in round == 11
                ? new[] { "independent", "docs/designs.md", "Never claim", "scoreboard.md" }
                : [$"round {round} of 10", "SIGNIFICANT", "initial design", "10 times better", "logo", "wordmark", "user experience", "scoreboard.md"])
                Assert.Contains(rule, job.Draft.Prompt);
            Succeed(node, JobId(rounds, round));
        }
        service.Tick();
        Assert.NotNull(store.GetJob(JobId(run, 5)));
    }

    // L2-113 AC17 and AC18
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Software_development_checks_visual_parity_only_after_every_implementation_job(bool localOnly)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var bytes = await File.ReadAllBytesAsync(Path.Combine(DocsNode.RepoRoot(), "docs", "workflows",
            "software-development.workflow.json"));
        var response = await owner.PostAsync(Upload, new ByteArrayContent(bytes));
        response.EnsureSuccessStatusCode();
        var definition = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
        definition["localOnly"] = localOnly;
        var run = await Start(owner, new JsonObject
        {
            ["id"] = Guid.NewGuid(), ["definition"] = definition,
            ["values"] = new JsonArray(Binding("repoDisplayName", "Invoice export"))
        });
        var store = node.Services.GetRequiredService<LedgerStore>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        await FinishDesign(node, owner, run);
        foreach (var id in new[] { 5, 4, 6, 7, 8, 9, 12, 10 }) Succeed(node, JobId(run, id));
        service.Tick();
        var implementing = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{SubRun(run, 11)["runId"]}"))!;
        var tasks = JsonNode.Parse(Published())!.AsObject();
        tasks["tasks"] = JsonNode.Parse(Tasks().GetRawText())!["tasks"]!.DeepClone();
        Succeed(node, JobId(implementing, 1), JsonSerializer.SerializeToElement(tasks));
        service.Tick();
        var children = Batch(await ReadRun(owner, implementing))["tasks"]!.AsArray()
            .Select(t => t!["jobId"]!.GetValue<Guid>()).ToArray();
        Assert.Equal(2, children.Length);
        Succeed(node, children[0]);
        service.Tick();
        Assert.Equal("Blocked", SubRun(await ReadRun(owner, run), 14)["status"]!.ToString());
        Succeed(node, children[1]);
        service.Tick();
        Assert.Equal("Queued", SubRun(await ReadRun(owner, run), 14)["status"]!.ToString());

        var parity = (await owner.GetFromJsonAsync<JsonObject>($"{Url}/{SubRun(run, 14)["runId"]}"))!;
        for (var id = 1; id <= 2; id++)
        {
            var draft = store.GetJob(JobId(parity, id))!.Draft;
            Assert.Equal(localOnly, draft.LocalOnly);
            Assert.False(draft.ExternalOnly);
            Assert.Null(draft.ModelTier);
            foreach (var text in new[] { "Magic Patterns", "docs/mocks", "docs/designs.md", "implementation", "Invoice export",
                "zero differing pixels", "page.route" })
                Assert.Contains(text, draft.Prompt);
        }
        Assert.Contains("return the workflow failure object", store.GetJob(JobId(parity, 2))!.Draft.Prompt);
    }

    // L2-113 AC2
    [Theory]
    [InlineData("pushed", "Succeeded")]
    [InlineData("unchanged", "Failed")]
    [InlineData("text", "Failed")]
    [InlineData("short", "Failed")]
    [InlineData("empty", "Failed")]
    [InlineData("blocked", "Failed")]
    public async Task GitHub_checkpoints_require_publication_evidence_even_on_zero_exit(string input, string status)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var answer = input switch
        {
            "unchanged" => Published(Receipt.Replace("pushed", "unchanged").Replace(
                "Published the tested invoice module.", "No edit needed. The remote version already covers this issue.")),
            "text" => "TUTTI_OK\nFinished",
            "short" => Published(Receipt.Replace(BaseCommit, "0123456")),
            "empty" => Published(""),
            "blocked" => """{"failure":"GitHub rejected the push."}""",
            _ => Published()
        };
        runner.Script = JobOutputTests.Writes(answer, "Completed");
        var card = Card(1);
        card["prompt"] = Policy + "Build the export.";
        var run = await Start(owner, Request(card));
        var store = node.Services.GetRequiredService<LedgerStore>();
        var id = JobId(run, 1);
        (await owner.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => store.GetJob(id)!.Status.IsTerminal(),
            node.Services.GetRequiredService<FakeTimeProvider>(), step: TimeSpan.FromMilliseconds(500)); // past the wait before a second try (L2-270)
        var job = store.GetJob(id)!;
        Assert.Equal(status, job.Status.ToString());
        if (status == "Succeeded")
            Assert.Equal(input, job.Result!.Output!.Value.GetProperty("checkpoints")[0].GetProperty("action").GetString());
        if (input == "blocked") Assert.Contains("rejected the push", job.Result!.Summary);
    }

    [Theory]
    [InlineData("unchanged", false)]
    [InlineData("pushed", true)]
    public async Task Publication_rejects_unchanged_or_unreachable_receipts(string action, bool fetchFails)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var git = node.Services.GetRequiredService<FakeProcessRunner>();
        git.Script = (spec, _) => Task.FromResult(FakeProcessRunner.Exit(
            fetchFails && spec.Arguments.Contains("fetch") ? 1 : 0, "fake 1.0.0"));
        node.Services.GetRequiredService<FakeAgentRunner>().Script =
            JobOutputTests.Writes(Published(Receipt.Replace("pushed", action)), "Completed");
        var card = Card(1);
        card["prompt"] = Policy + "Build the export.";
        var id = JobId(await Start(owner, Request(card)), 1);
        var store = node.Services.GetRequiredService<LedgerStore>();
        (await owner.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => store.GetJob(id)!.Status.IsTerminal(),
            node.Services.GetRequiredService<FakeTimeProvider>());
        Assert.Equal(JobStatus.Failed, store.GetJob(id)!.Status);
        if (fetchFails) Assert.Contains(git.Runs, r => r.Arguments.Contains("https://github.com/example/project"));
    }

    private static JsonElement PublishedTasks(string task = TaskJson, string receipt = Receipt) =>
        JsonSerializer.Deserialize<JsonElement>("{\"tasks\":[" + task + "],\"checkpoints\":[" + receipt + "]}");

    // L2-113 AC2–3. Check the actual worker file and failure path as well as origin dispatch.
    [Theory]
    [InlineData(true, "Succeeded")]
    [InlineData(false, "Failed")]
    public async Task GitHub_checkpoints_gate_generated_worker_success(bool complete, string status)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var first = Receipt.Replace("tip", "ancestor");
        var child = complete ? Published(first + "," + Receipt) : "TUTTI_OK\nFinished";
        runner.Script = (request, ct) => JobOutputTests.Writes(
            runner.Runs.Count == 1 ? PublishedTasks().GetRawText() : child)(request, ct);
        var card = Generator();
        card["prompt"] = Policy + "Plan changes.";
        var run = await Start(owner, Request(card));
        var runs = node.Services.GetRequiredService<WorkflowStore>();
        (await owner.PutAsJsonAsync("/api/node/settings", new { accepting = true })).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => runs.Recent().Single() is { Count: 2, Status: "Failed" or "Succeeded" },
            node.Services.GetRequiredService<FakeTimeProvider>(), step: TimeSpan.FromMilliseconds(500)); // past the wait before a second try (L2-270)
        Assert.Equal(complete ? 2 : 3, runner.Runs.Count);
        var detail = await ReadRun(owner, run);
        Assert.Equal(status, detail["status"]!.ToString());
        Assert.Equal(status, Batch(detail)["tasks"]![0]!["status"]!.ToString());
    }

    // L2-113 AC3. The generator only supplies the individual assignment.
    [Theory]
    [InlineData("review")]
    [InlineData("auto")]
    public async Task GitHub_checkpoints_follow_every_generated_job_before_review_and_dispatch(string mode)
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var store = node.Services.GetRequiredService<LedgerStore>();
        var service = node.Services.GetRequiredService<WorkflowService>();
        var card = Generator(mode);
        card["prompt"] = Policy.ReplaceLineEndings("\r\n") + "Plan two jobs.";
        var run = await Start(owner, Request(card));
        var parent = JobId(run, 1);
        Succeed(node, parent, PublishedTasks(TaskJson + "," + TaskJson));
        service.Tick();
        var batch = Batch(await ReadRun(owner, run));
        var prompt = Policy + "Implement invoice export.";
        Assert.Equal(mode == "review" ? "Review" : "Queued", batch["state"]!.ToString());
        Assert.Equal(2, batch["tasks"]!.AsArray().Count);
        Assert.All(batch["tasks"]!.AsArray(), task => Assert.Equal(prompt, task!["prompt"]!.ToString()));
        if (mode == "review")
            (await owner.PostAsync($"{Url}/{run["id"]}/tasks/1/approve", null)).EnsureSuccessStatusCode();
        service.Tick();
        foreach (var task in Batch(await ReadRun(owner, run))["tasks"]!.AsArray())
        {
            var child = store.GetJob(task!["jobId"]!.GetValue<Guid>())!.Draft;
            Assert.Equal(prompt, child.Prompt);
            Assert.Contains("git:publish", child.RequiredCapabilities);
            Assert.Equal([parent], child.DependsOn);
            Assert.Null(child.Repository);
            Assert.False(child.PushBranch);
            var schema = child.Output!.Schema!.Value;
            Assert.Empty(OutputSchemas.Check(JsonSerializer.Deserialize<JsonElement>(Published()), schema));
            Assert.NotEmpty(OutputSchemas.Check(PublishedTasks(), schema));
            Assert.NotEmpty(OutputSchemas.Check(JsonSerializer.Deserialize<JsonElement>("{}"), schema));
        }
    }

    // L2-113 AC3–4. Revalidate untrusted peer output even if its own worker reported success.
    [Fact]
    public async Task GitHub_checkpoints_reject_incomplete_policies_and_invalid_batches_atomically()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var owner = await node.CreateSessionClientAsync();
        var service = node.Services.GetRequiredService<WorkflowService>();
        foreach (var malformed in new[] { "@github-checkpoints", "@github-checkpoints\nPush regularly.",
            "@github-checkpoints\n  \n@task\nPublish", Policy + "  " })
        {
            var invalid = Generator();
            invalid["prompt"] = malformed;
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(Url, Request(invalid))).StatusCode);
        }
        Assert.Empty((await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
        var large = TaskJson.Replace("Implement invoice export.", new string('a', 8192 - Policy.Length + 1));
        foreach (var output in new[]
        {
            Tasks(), PublishedTasks(receipt: ""), PublishedTasks(receipt: Receipt.Replace("https://github.com/", "file:///")),
            PublishedTasks(receipt: Receipt.Replace("npm test passed 12 cases", "             ")),
            PublishedTasks(receipt: Receipt.Replace("tip", "pending")), PublishedTasks(TaskJson + "," + large)
        })
        {
            var card = Generator();
            card["prompt"] = Policy + "Plan the changes.";
            var run = await Start(owner, Request(card));
            Succeed(node, JobId(run, 1), output);
            service.Tick();
            var detail = await ReadRun(owner, run);
            Assert.Equal("Failed", Batch(detail)["state"]!.ToString());
            Assert.Equal(1, detail["count"]!.GetValue<int>());
        }
    }
}
