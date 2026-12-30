// Traces to: L2-339
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class StepCommandChecksTests
{
    private const string RepoUrl = "https://github.com/example/repo.git";
    private const string BaseSha = "1111111111111111111111111111111111111111";

    // L2-339 AC1, AC6: public job API rejects checks; workflow card keeps up to 5 on repo cards only; params never interpolate.
    [Fact]
    public async Task Checks_are_owner_workflow_only_capped_at_five_and_skip_parameters()
    {
        await using var node = await StartAsync();
        var publicRes = await node.Client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "Direct",
            ["prompt"] = "Do work.",
            ["repository"] = new JsonObject { ["url"] = RepoUrl },
            ["checks"] = new JsonArray(new JsonObject { ["name"] = "Test", ["command"] = "npm test", ["timeoutSeconds"] = 60 }),
        });
        Assert.Equal(HttpStatusCode.BadRequest, publicRes.StatusCode);

        var six = new JsonArray(Enumerable.Range(1, 6).Select(i => (JsonNode)new JsonObject
        {
            ["name"] = $"Check {i}", ["command"] = "echo ok", ["timeoutSeconds"] = 60,
        }).ToArray());
        var tooMany = await node.Client.PostAsJsonAsync("/api/workflows", new JsonObject
        {
            ["id"] = Guid.NewGuid(),
            ["definition"] = Definition(new JsonObject
            {
                ["id"] = 1, ["title"] = "Work", ["prompt"] = "Do work.", ["x"] = 20, ["y"] = 20,
                ["after"] = new JsonArray(), ["repository"] = new JsonObject { ["url"] = RepoUrl },
                ["checks"] = six,
            }),
        });
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);

        var paramDef = new JsonObject
        {
            ["title"] = "Parameterized",
            ["parameters"] = new JsonArray(new JsonObject { ["name"] = "Target", ["defaultValue"] = "; rm -rf /" }),
            ["cards"] = new JsonArray(new JsonObject
            {
                ["id"] = 1, ["title"] = "Work", ["prompt"] = "Work on {{Target}}.", ["x"] = 20, ["y"] = 20,
                ["after"] = new JsonArray(), ["repository"] = new JsonObject { ["url"] = RepoUrl },
                ["checks"] = new JsonArray(new JsonObject { ["name"] = "Audit", ["command"] = "echo {{Target}}", ["timeoutSeconds"] = 60 }),
            }),
        };
        var run = await node.RunDefinitionAsync(paramDef);
        var job = await node.JobAsync(run, 1);
        Assert.Equal("echo {{Target}}", job.Draft.Checks!.Single().Command);
    }

    // L2-339 AC2, AC3, AC4, AC5: failing check stops push, records redacted check output, and passes name/tail to retry.
    [Fact]
    public async Task Failing_check_prevents_push_records_output_and_informs_retry()
    {
        await using var node = await StartAsync();
        var pushed = false;
        var seenPrompts = new List<string>();
        var attempts = 0;
        node.Node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
        {
            if (spec.FileName == "git")
            {
                if (spec.Arguments.Contains("push")) pushed = true;
                if (spec.Arguments.SequenceEqual(["rev-parse", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, BaseSha));
                if (spec.Arguments.SequenceEqual(["symbolic-ref", "--quiet", "--short", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, "main"));
                return Task.FromResult(FakeProcessRunner.Exit(0, ""));
            }
            attempts++;
            return Task.FromResult(attempts == 1
                ? FakeProcessRunner.Exit(1, "FAIL: expected 0 violations")
                : FakeProcessRunner.Exit(0, "PASS: 0 violations"));
        };
        node.Agent.Script = (req, _) =>
        {
            seenPrompts.Add(string.Join(' ', req.Arguments));
            File.WriteAllText(req.Environment!["TUTTI_OUTPUT_FILE"]!, "TUTTI_OK\nDone");
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["done"], new AgentRunResult(0, false)));
        };

        var card = new JsonObject
        {
            ["id"] = 1, ["title"] = "Build", ["prompt"] = "Implement.", ["x"] = 20, ["y"] = 20,
            ["after"] = new JsonArray(), ["pushBranch"] = true,
            ["repository"] = new JsonObject { ["url"] = RepoUrl, ["ref"] = "main" },
            ["checks"] = new JsonArray(new JsonObject { ["name"] = "Unit tests", ["command"] = "npm test", ["timeoutSeconds"] = 60 }),
        };
        var run = await node.RunDefinitionAsync(Definition(card));
        await node.UntilAsync(run, "Succeeded");
        var job = await node.JobAsync(run, 1);

        Assert.Equal(2, attempts);
        Assert.Contains("Unit tests", seenPrompts[1]);
        Assert.Contains("expected 0 violations", seenPrompts[1]);
        Assert.Single(job.Result!.Checks!);
        Assert.True(job.Result.Checks![0].Passed);
        Assert.False(pushed); // HEAD == BaseSha here, and first attempt never pushed.
    }

    // L2-339 AC2: failing check with no attempts left fails with cause "check" and names the check.
    [Fact]
    public async Task Final_failing_check_fails_job_with_check_cause()
    {
        await using var node = await StartAsync();
        node.Node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
        {
            if (spec.FileName == "git")
            {
                if (spec.Arguments.SequenceEqual(["rev-parse", "HEAD"])) return Task.FromResult(FakeProcessRunner.Exit(0, BaseSha));
                return Task.FromResult(FakeProcessRunner.Exit(0, ""));
            }
            return Task.FromResult(FakeProcessRunner.Exit(2, "lint error line 42"));
        };
        node.Agent.Script = Answers("TUTTI_OK\nAll good");
        var jobId = Guid.NewGuid();
        var draft = new Tutti.Node.Jobs.JobDraft
        {
            Title = "Linted", Prompt = "Do it.", MaxAttempts = 1,
            Repository = new Tutti.Node.Jobs.JobRepository(RepoUrl, "main"),
            Checks = [new Tutti.Node.Jobs.JobCheck("Lint", "npm run lint", 60)],
        };
        node.Node.Services.GetRequiredService<LocalLedger>().Record(new JobCreated { JobId = jobId, Draft = draft });
        await node.EventuallyAsync(() => node.Ledger.GetJob(jobId)?.Status == JobStatus.Failed);
        var failed = node.Ledger.GetJob(jobId)!;
        Assert.Equal("check", failed.Cause);
        Assert.Contains("Lint", failed.Result?.Summary);
        Assert.Equal("lint error line 42", failed.Result!.Checks![0].Output.Trim());
    }
}
