// Traces to: L2-270
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class AutomaticRetryTests
{
    // L2-347 and L2-348
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Connector_retry_restores_verified_inputs_without_republishing_partial_files(bool localOnly)
    {
        await using var node = await StartAsync();
        var calls = 0;
        string? restored = null;
        node.Agent.Script = (request, token) =>
        {
            if (++calls == 1)
            {
                File.WriteAllText(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "screen.txt"), "verified");
                return Answers("TUTTI_FAILED\nMagic Patterns MCP tools/call: 403 Forbidden")(request, token);
            }
            if (calls == 2 && request.Environment!.TryGetValue("TUTTI_INPUT_DIR", out var dir))
                restored = File.ReadAllText(Path.Combine(dir!, "prior-attempt", "screen.txt"));
            return Answers("TUTTI_OK\ndone")(request, token);
        };
        var definition = Definition(Card(1), Card(2, 1));
        definition["localOnly"] = localOnly;
        var run = await node.RunDefinitionAsync(definition);
        var waiting = await Waiting(node, run, 1);
        Assert.Equal(JobStatus.Blocked, (await node.JobAsync(run, 2)).Status);
        await node.UntilAsync(run, "Succeeded", TimeSpan.FromSeconds(2));
        Assert.Equal("verified", restored);
        Assert.Equal(3, calls);
        var job = await node.JobAsync(run, 1);
        Assert.Equal(waiting.JobId, job.JobId);
        Assert.Null(job.Result!.Artifacts);
        Assert.Single(node.Node.Services.GetRequiredService<Tutti.Node.Observability.IssueStore>().List());
    }

    // L2-270 AC9. A peer can receive a claim before the requeue it must respect.
    [Fact]
    public void Replaying_a_premature_claim_preserves_the_retry_deadline()
    {
        var id = Guid.NewGuid();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        long At(int seconds) => HybridTimestamp.Pack(1_800_000_000_000L + seconds * 1000L, 0);
        var created = new JobCreated { JobId = id, Origin = a, Sequence = 1, Timestamp = At(0), Draft = new JobDraft() };
        var first = new JobClaimed { JobId = id, Origin = a, Node = a, Sequence = 2, Timestamp = At(1) };
        var retry = new JobRequeued { JobId = id, Origin = a, Node = a, Sequence = 3, Timestamp = At(5),
            NotBefore = HybridTimestamp.ToDateTime(At(125)), Reason = "checkout" };
        var early = new JobClaimed { JobId = id, Origin = b, Node = b, Sequence = 1, Timestamp = At(14) };
        var due = early with { Sequence = 2, Timestamp = At(125) };
        foreach (var events in new LedgerEvent[][] { [created, first, retry, early], [early, retry, created, first] })
        {
            var waiting = JobReducer.Reduce(events)!;
            Assert.Equal(JobStatus.Queued, waiting.Status);
            Assert.Equal(retry.NotBefore, waiting.NotBefore);
            Assert.Equal(1, waiting.AttemptCount);
            Assert.Null(waiting.Node);
            Assert.Equal(JobStatus.Queued, JobReducer.Apply(waiting, due with { RetryTimestamp = 0 })!.Status);
            Assert.Equal(JobStatus.Queued, JobReducer.Apply(waiting with { OnHold = true }, due)!.Status);
            var current = due with { RetryTimestamp = retry.Timestamp };
            var started = JobReducer.Reduce([.. events, current, current])!;
            Assert.Equal(JobStatus.Running, started.Status);
            Assert.Equal(b, started.Node);
            Assert.Equal(1, started.AttemptCount);
            Assert.Equal(JobStatus.Cancelled, JobReducer.Reduce([.. events,
                new JobCancelRequested { JobId = id, Origin = a, Sequence = 4, Timestamp = At(15) }, due])!.Status);
        }
    }

    private static async Task<JobState> Waiting(WorkingNode node, Guid run, int attempts)
    {
        JobState? job = null;
        await node.EventuallyAsync(async () => (job = await node.JobAsync(run, 1)) is { Status: JobStatus.Queued } j && j.AttemptCount == attempts,
            TimeSpan.FromSeconds(1));
        return job!;
    }

    // L2-270 AC7. Only a fixed local provider and the actual selected model are conclusive.
    [Theory]
    [InlineData(true, true, "gpt-6-luna", 1)]
    [InlineData(false, true, "gpt-6-luna", 3)]
    [InlineData(true, false, "gpt-6-luna", 3)]
    [InlineData(true, true, "Terra", 3)]
    public async Task Account_model_rejection_stops_only_a_fixed_local_attempt(bool local, bool pinned, string model, int attempts)
    {
        await using var node = await StartAsync(agents: ["codex"]);
        var message = $"The '{model}' model is not supported when using Codex with a ChatGPT account.";
        node.Agent.Script = Answers(null, 1, message);
        var definition = Definition(Card(1));
        definition["localOnly"] = local;
        definition["modelTier"] = "fast";
        if (pinned) definition["requiredAgent"] = "codex";
        var run = await node.RunDefinitionAsync(definition);
        await node.UntilAsync(run, "Failed", TimeSpan.FromSeconds(5));
        var job = await node.JobAsync(run, 1);
        Assert.Equal(attempts, node.Agent.Runs.Count);
        Assert.Equal("agent-error", job.Cause);
        Assert.Contains(message, job.Result!.Summary);
        Assert.Null(job.NotBefore);
    }

    // L2-270 AC8. A refusal can appear more than once in the agent tail.
    [Theory]
    [InlineData("codex", "", 1)]
    [InlineData("codex", "\nconnection reset", 3)]
    [InlineData("claude", "", 3)]
    public async Task Prompt_refusal_stops_only_a_final_Codex_rejection(string agent, string suffix, int attempts)
    {
        await using var node = await StartAsync(agents: [agent]);
        const string refusal = "Invalid prompt: your prompt was flagged as potentially violating our usage policy. " +
            "Please try again with a different prompt: https://platform.openai.com/docs/guides/reasoning#advice-on-prompting";
        node.Agent.Script = Answers(null, 1, refusal + "\r\n" + refusal + suffix);
        var run = await node.RunAsync(Card(1));
        await node.UntilAsync(run, "Failed", TimeSpan.FromSeconds(5));
        var job = await node.JobAsync(run, 1);
        Assert.Equal(attempts, node.Agent.Runs.Count);
        Assert.Equal("agent-error", job.Cause);
        Assert.Contains(refusal, job.Result!.Summary);
        Assert.Null(job.NotBefore);
    }

    // AC1, AC2: a crash puts the same job back, waits, and its dependents stay Blocked until it succeeds.
    [Fact]
    public async Task A_crashed_agent_is_tried_again_after_a_wait_and_the_run_goes_on()
    {
        await using var node = await StartAsync();
        var crashes = 2;
        var secret = "ghp_" + new string('a', 36);
        var diagnostic = "connection reset " + secret + new string(' ', 1100) + "tail-marker";
        node.Agent.Script = (request, token) => crashes-- > 0 ? Answers(null, 1, diagnostic)(request, token) : Answers("TUTTI_OK\ndone")(request, token);
        var run = await node.RunAsync(Card(1), Card(2, 1));

        var first = await Waiting(node, run, 1);
        Assert.Equal("agent-error", first.LastAttempt!.Cause);
        Assert.Equal(1, first.LastAttempt.ExitCode);
        Assert.Contains("connection reset", first.LastAttempt.Summary);
        Assert.InRange((first.NotBefore!.Value - HybridTimestamp.ToDateTime(first.UpdatedTimestamp)).TotalSeconds, 29.9, 36.1);
        Assert.Equal("Blocked", (await node.RunDetailAsync(run))["jobs"]![1]!["status"]!.ToString());

        // Nobody takes it early, not even when asked for by name.
        var runs = node.Agent.Runs.Count;
        Assert.False(await node.Node.Services.GetRequiredService<JobWorker>().PickUpAsync(first.JobId, CancellationToken.None));
        for (var i = 0; i < 10; i++) { node.Time.Advance(TimeSpan.FromSeconds(1)); await Task.Delay(10); }
        Assert.Equal(runs, node.Agent.Runs.Count);

        var second = await Waiting(node, run, 2);
        Assert.Equal(first.JobId, second.JobId);
        // L2-350. Check actual worker input on launch and retry.
        var prompts = node.Agent.Runs.Select(r => string.Join(' ', r.Arguments)).ToArray();
        Assert.Contains("continue independent work", prompts[0]);
        Assert.DoesNotContain("Recovery evidence", prompts[0]);
        Assert.Contains("Recovery evidence", prompts[1]);
        Assert.Contains("connection reset", prompts[1]);
        Assert.DoesNotContain(secret, prompts[1]);
        Assert.Contains("tail-marker", prompts[1]); // L2-358
        Assert.InRange((second.NotBefore!.Value - HybridTimestamp.ToDateTime(second.UpdatedTimestamp)).TotalSeconds, 119.9, 144.1);
        await node.UntilAsync(run, "Succeeded", TimeSpan.FromSeconds(2));
        Assert.Null((await node.JobAsync(run, 1)).NotBefore);
    }

    // AC2: the wait is in the ledger, so a restart keeps it.
    [Fact]
    public async Task The_wait_survives_a_restart()
    {
        var node = await StartAsync();
        node.Agent.Script = Answers(null, 1);
        var run = await node.RunAsync(Card(1));
        var waiting = await Waiting(node, run, 1);
        var data = node.Node.DataDirectory;
        await node.Node.KillAsync();
        await using var again = await StartAsync(data);
        Assert.Equal(waiting.NotBefore, (await again.JobAsync(run, 1)).NotBefore);
        Assert.Equal(waiting.NotBefore, (await again.GetAsync($"/api/jobs/{waiting.JobId}"))["notBefore"]!.GetValue<DateTimeOffset>());
        await again.UntilAsync(run, "Succeeded", TimeSpan.FromSeconds(2));
    }

    // AC1: a checkout that fails and an agent that doesn't start are transient too; the last attempt ends the job.
    [Fact]
    public async Task Checkout_and_start_failures_use_up_the_attempts_before_the_job_fails()
    {
        await using var node = await StartAsync();
        node.Agent.Script = (_, _) => Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([], new AgentRunResult(-1, false, "busy")));
        var run = await node.RunAsync(Card(1), Card(2, 1));
        await node.UntilAsync(run, "Failed", TimeSpan.FromSeconds(5));
        var job = await node.JobAsync(run, 1);
        Assert.Equal((3, "agent-error"), (job.AttemptCount, job.Cause));
        Assert.Equal(3, node.Agent.Runs.Count);

        node.Node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            Task.FromResult(spec.Arguments.Contains("clone") ? FakeProcessRunner.Exit(128, "fatal: unable to access") : FakeProcessRunner.Exit(0, "ok"));
        var card = Card(1);
        card["repository"] = new JsonObject { ["url"] = "https://github.com/acme/shop.git" };
        var checkout = await node.RunAsync(card, Card(2, 1), Card(3, 2));
        Assert.Equal("checkout", (await Waiting(node, checkout, 1)).LastAttempt!.Cause);
    }

    // AC3: an answer Tutti can't use gets one more try, with the reason in the prompt.
    [Fact]
    public async Task An_unusable_answer_is_tried_once_more_with_the_errors_in_the_prompt()
    {
        await using var node = await StartAsync();
        node.Agent.Script = Answers(null);
        var run = await node.RunAsync(Card(1));
        await node.UntilAsync(run, "Failed", TimeSpan.FromSeconds(2));
        var job = await node.JobAsync(run, 1);
        Assert.Equal((2, "output-rejected"), (job.AttemptCount, job.Cause));
        var prompts = node.Agent.Runs.Select(r => string.Join(' ', r.Arguments)).ToArray();
        Assert.DoesNotContain("attempt 2 of 3", prompts[0]);
        Assert.Contains("attempt 2 of 3", prompts[1]);
        Assert.Contains(JobOutputReader.Missing, prompts[1]);
    }

    // AC4: what another try can't change ends the job at once.
    [Theory]
    [InlineData("blocker")]
    [InlineData("time-limit")]
    [InlineData("one-attempt")]
    public async Task Failures_that_another_try_cannot_change_end_the_job_at_once(string kind)
    {
        await using var node = await StartAsync();
        node.Agent.Script = kind switch
        {
            "blocker" => Answers("TUTTI_FAILED\nNo access"),
            "time-limit" => (_, _) => Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([], new AgentRunResult(-1, true))),
            _ => Answers(null, 1),
        };
        var submission = node.Node.Services.GetRequiredService<JobSubmission>();
        var id = submission.Submit(new JobDraft
        {
            Title = "Check", Prompt = "Check it", TimeLimitSeconds = 60, MaxAttempts = kind == "one-attempt" ? 1 : 3,
        }).JobId;
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Failed);
        Assert.Equal(1, node.Ledger.GetJob(id)!.AttemptCount);
        Assert.Single(node.Agent.Runs);
    }

    // AC4: a cancel while it waits ends it.
    [Fact]
    public async Task A_waiting_job_can_be_cancelled()
    {
        await using var node = await StartAsync();
        node.Agent.Script = Answers(null, 1);
        var run = await node.RunAsync(Card(1));
        var job = await Waiting(node, run, 1);
        await node.PostAsync($"/api/jobs/{job.JobId}/cancel");
        await node.UntilAsync(run, "Cancelled");
    }
}
