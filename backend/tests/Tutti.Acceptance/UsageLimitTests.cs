// Traces to: L2-271
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Agents;
using Tutti.Node.Ledger;
using Tutti.Node.Scheduling;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class UsageLimitTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 29, 12, 0, 0, TimeSpan.Zero);

    // Wording seen in public reports; the sources are in the design.
    [Theory]
    [InlineData("You've hit your session limit · resets 7pm (Asia/Shanghai)", "2026-01-30T11:00Z")]
    [InlineData("You've hit your weekly limit · resets Jan 30, 11:30am (America/New_York)", "2026-01-30T16:30Z")]
    [InlineData("You've hit your limit · resets 3:10pm (UTC)", "2026-01-29T15:10Z")]
    [InlineData("Claude AI usage limit reached|1769700000", "2026-01-29T15:20Z")]
    [InlineData("""{"type":"turn.failed","error":{"message":"You've hit your usage limit. Upgrade to Pro or try again in 3 days 4 hours 12 minutes."}}""", "2026-02-01T16:12Z")]
    [InlineData("You've hit your usage limit. Try again at 5:42 PM.", "2026-01-29T17:42Z")]
    [InlineData("You've hit your usage limit. Try again at Feb 3rd, 2026 5:42 PM.", "2026-02-03T17:42Z")]
    [InlineData("You've hit your usage limit. Try again later.", null)]
    [InlineData("You have exceeded your premium request allowance.", null)]
    [InlineData("You have reached your monthly limit for premium requests", null)]
    [InlineData("Sorry, your request was rate-limited.", null)]
    [InlineData("RESOURCE_EXHAUSTED (code 429): Individual quota reached. Contact your administrator. Resets in 53h16m34s.", "2026-01-31T17:16:34Z")]
    [InlineData("Resource has been exhausted (e.g. check quota).", null)]
    [InlineData("You've hit your limit · resets 7pm (Nowhere/Else)", null)]
    [InlineData("You've hit your usage limit. Try again in 9000 days.", null)]
    public void A_limit_message_is_recognised(string message, string? resets)
    {
        Assert.True(UsageLimit.Read($"Working\n{message}\n", Now, TimeZoneInfo.Utc, out var at));
        Assert.Equal(resets is null ? null : DateTimeOffset.Parse(resets), at);
    }

    [Theory]
    [InlineData("error: connection reset by peer")]
    [InlineData("The upload limit is 2 GB. Try again at 5 PM.")]
    [InlineData("Implemented the rate limiter. Tests pass.")]
    public void Any_other_message_is_an_ordinary_failure(string message) =>
        Assert.False(UsageLimit.Read(message, Now, TimeZoneInfo.Utc, out _));

    private const string Later = "You've hit your session limit · resets in 3h";

    // AC1, AC3, AC5, AC6: ten jobs meet the limit; none fails, and all finish after the reset.
    [Fact]
    public async Task Ten_queued_jobs_wait_for_the_reset_and_none_fails()
    {
        await using var node = await StartAsync();
        await node.SetAsync(new { slots = 3 });
        var resets = node.Time.GetUtcNow().AddHours(3);
        var limited = 0;
        node.Agent.Script = (request, ct) =>
        {
            if (node.Time.GetUtcNow() >= resets) return Answers("TUTTI_OK\ndone")(request, ct);
            Interlocked.Increment(ref limited);
            return Answers(null, 1, Later)(request, ct);
        };
        var run = await node.RunAsync(Enumerable.Range(1, 10).Select(i => Card(i)).ToArray());
        await node.EventuallyAsync(async () => Volatile.Read(ref limited) > 0 && await AllQueued(node, run));

        var status = node.Agents.StatusOf("claude")!;
        Assert.Equal(("usage-limit", false), (status.Reason, status.Installed));
        Assert.InRange(status.ResumesAt!.Value, resets, resets + TimeSpan.FromMinutes(5));
        Assert.DoesNotContain("agent:claude", (await node.GetAsync("/api/node"))["capabilities"]!.AsArray().Select(c => c!.GetValue<string>()));
        var job = await node.GetAsync($"/api/jobs/{(await node.JobAsync(run, 1)).JobId}");
        Assert.Equal("agent-limit", job["waiting"]!["reason"]!.GetValue<string>());
        Assert.Equal("claude", job["waiting"]!["agent"]!.GetValue<string>());
        Assert.Equal(status.ResumesAt.Value.ToUnixTimeSeconds(), job["waiting"]!["until"]!.GetValue<DateTimeOffset>().ToUnixTimeSeconds());

        await node.UntilAsync(run, "Succeeded", TimeSpan.FromMinutes(5));
        Assert.InRange(limited, 1, 3); // only the ones already running
        for (var i = 1; i <= 10; i++) Assert.Equal(0, (await node.JobAsync(run, i)).AttemptCount);
    }

    private static async Task<bool> AllQueued(WorkingNode node, Guid run)
    {
        for (var i = 1; i <= 10; i++) if ((await node.JobAsync(run, i)).Status != JobStatus.Queued) return false;
        return true;
    }

    // AC2, AC3: another ready agent takes a job that names none; one that names the agent waits.
    [Fact]
    public async Task The_next_agent_takes_the_work_but_never_a_job_that_names_the_limited_one()
    {
        await using var node = await StartAsync(agents: ["codex", "claude"]);
        node.Agent.Script = (request, ct) => Path.GetFileNameWithoutExtension(request.Executable) == "codex"
            ? Answers(null, 1, Later)(request, ct) : Answers("TUTTI_OK\ndone")(request, ct);
        await node.SetAsync(new { agentPriority = new[] { "codex", "claude" }.Concat(node.Agents.Profiles.Select(p => p.Name)).Distinct() });
        var any = await node.RunAsync(Card(1));
        await node.UntilAsync(any, "Succeeded");
        Assert.Equal("usage-limit", node.Agents.StatusOf("codex")!.Reason);
        var definition = Definition(Card(1));
        definition["requiredAgent"] = "codex";
        var named = await node.RunDefinitionAsync(definition);
        for (var i = 0; i < 10; i++) { await Task.Delay(15); node.Time.Advance(TimeSpan.FromSeconds(5)); }
        Assert.Equal(JobStatus.Queued, (await node.JobAsync(named, 1)).Status);
    }

    // AC1: without a reset time the waits grow, and a run that works starts them over.
    [Fact]
    public async Task Without_a_reset_time_the_waits_grow()
    {
        await using var node = await StartAsync();
        var agents = node.Agents;
        foreach (var wait in AgentRegistry.LimitWaits.Append(AgentRegistry.LimitWaits[^1]))
        {
            Assert.Equal(node.Time.GetUtcNow() + wait, agents.UsageLimitReached("claude", null));
            Assert.Equal(node.Time.GetUtcNow() + wait, agents.UsageLimitReached("claude", null)); // a second run that met the same limit
            node.Time.Advance(wait);
            await node.EventuallyAsync(() => agents.StatusOf("claude")!.Installed, TimeSpan.Zero);
        }
        agents.Worked("claude");
        Assert.Equal(node.Time.GetUtcNow() + AgentRegistry.LimitWaits[0], agents.UsageLimitReached("claude", null));
    }

    [Fact]
    public async Task Restart_preserves_the_deadline_routes_to_agy_and_rearms_the_timer()
    {
        var data = TestNode.NewDataDirectory();
        DateTimeOffset until;
        await using (var first = await StartAsync(data, agents: ["claude", "agy"]))
        {
            await first.SetAsync(new { agentPriority = new[] { "claude", "agy" }.Concat(first.Agents.Profiles.Select(p => p.Name)).Distinct() });
            until = first.Agents.UsageLimitReached("claude", null);
        }
        await using var node = await StartAsync(data, agents: ["claude", "agy"]);
        Assert.Equal(until, node.Agents.StatusOf("claude")!.ResumesAt);
        Assert.DoesNotContain("agent:claude", node.Agents.Capabilities);
        var run = await node.RunAsync(Card(1));
        await node.UntilAsync(run, "Succeeded");
        Assert.Equal("agy", (await node.JobAsync(run, 1)).Run!.Agent);
        node.Time.Advance(until - node.Time.GetUtcNow());
        await node.EventuallyAsync(() => node.Agents.StatusOf("claude")!.Installed, TimeSpan.Zero);
        Assert.Equal(node.Time.GetUtcNow().AddMinutes(30), node.Agents.UsageLimitReached("claude", null));
    }

    [Theory]
    [InlineData("claude")]
    [InlineData("agy")]
    public async Task Confirmed_quota_restores_priority_early_and_clears_saved_wait(string name)
    {
        var data = TestNode.NewDataDirectory();
        await using (var node = await StartAsync(data, agents: [name]))
        {
            node.Agents.UsageLimitReached(name, node.Time.GetUtcNow().AddHours(5));
            var runner = node.Node.Services.GetRequiredService<FakeProcessRunner>();
            var checks = 0;
            runner.Script = (spec, _) =>
            {
                if (spec.Arguments.Contains("--version")) return Task.FromResult(FakeProcessRunner.Exit(0, name == "agy" ? "1.6.5" : "2.1.358 (Claude Code)"));
                Assert.Contains(name == "agy" ? "usage" : "/usage", spec.Arguments);
                Assert.Contains("--dangerously-skip-permissions", spec.Arguments);
                checks++;
                return Task.FromResult(FakeProcessRunner.Exit(0, name == "claude"
                    ? """{"is_error":false,"num_turns":0,"result":"Current session: 20% used\nCurrent week (all models): 80% used"}"""
                    : """{"status":"SUCCESS","command":{"name":"usage","data":{"groups":[{"buckets":[{"window":"weekly","remaining_fraction":0.1},{"window":"5h","remaining_fraction":1}]}]}}}"""));
            };
            await node.Agents.ProbeAllAsync(default);
            Assert.Equal(0, checks);
            node.Time.Advance(AgentRegistry.ProbeInterval);
            await node.Agents.ProbeAllAsync(default);
            Assert.Equal(1, checks);
            Assert.True(node.Agents.StatusOf(name)!.Installed);
        }
        await using var restarted = await StartAsync(data, agents: [name]);
        Assert.True(restarted.Agents.StatusOf(name)!.Installed);
    }

    [Fact]
    public async Task Exhaustion_at_expiry_extends_the_wait_even_when_the_CLI_is_installed()
    {
        await using var node = await StartAsync();
        var runner = node.Node.Services.GetRequiredService<FakeProcessRunner>();
        runner.Script = (spec, _) => Task.FromResult(FakeProcessRunner.Exit(0,
            spec.Arguments.Contains("--version") ? "2.1.358 (Claude Code)" :
            """{"is_error":false,"num_turns":0,"result":"Current week (all models): 100% used"}"""));
        node.Agents.UsageLimitReached("claude", null);
        node.Time.Advance(TimeSpan.FromMinutes(15));
        await node.Agents.ProbeAllAsync(default);
        Assert.Equal(node.Time.GetUtcNow().AddMinutes(30), node.Agents.StatusOf("claude")!.ResumesAt);
    }

    [Fact]
    public async Task First_detection_skips_an_already_exhausted_Claude_even_with_an_invalid_cache()
    {
        var data = TestNode.NewDataDirectory();
        File.WriteAllText(Path.Combine(data, "agent-limits.json"), "{");
        await using var node = await StartAsync(data, agents: ["codex"]);
        var runner = node.Node.Services.GetRequiredService<FakeProcessRunner>();
        runner.Script = (spec, _) => Task.FromResult(FakeProcessRunner.Exit(0,
            spec.Arguments.Contains("/usage")
                ? """{"is_error":false,"num_turns":0,"result":"Current week (all models): 100% used · resets in 5h\nCurrent week (Fable): 0% used"}"""
                : "2.1.358 (Claude Code)"));
        await node.InstallAsync("claude", "agy");
        Assert.Equal(node.Time.GetUtcNow().AddHours(5).AddMinutes(1), node.Agents.StatusOf("claude")!.ResumesAt);
        Assert.DoesNotContain("agent:claude", node.Agents.Capabilities);
        Assert.Contains("agent:agy", node.Agents.Capabilities);
        Assert.DoesNotContain("Fable", File.ReadAllText(Path.Combine(data, "agent-limits.json")));
    }

    [Theory]
    [InlineData("invalid json")]
    [InlineData("""{"is_error":false,"num_turns":0,"result":"Current week (Fable): 0% used"}""")]
    [InlineData("""{"is_error":false,"num_turns":1,"result":"Current session: 0% used\nCurrent week (all models): 0% used"}""")]
    public async Task Incomplete_or_untrusted_reports_keep_the_saved_deadline(string report)
    {
        await using var node = await StartAsync();
        var until = node.Agents.UsageLimitReached("claude", node.Time.GetUtcNow().AddHours(5));
        node.Node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            Task.FromResult(FakeProcessRunner.Exit(0, spec.Arguments.Contains("/usage") ? report : "2.1.358 (Claude Code)"));
        node.Time.Advance(AgentRegistry.ProbeInterval);
        await node.Agents.ProbeAllAsync(default);
        Assert.Equal(until, node.Agents.StatusOf("claude")!.ResumesAt);
    }

    [Fact]
    public async Task A_later_limit_wins_over_an_inflight_positive_report()
    {
        await using var node = await StartAsync();
        node.Agents.UsageLimitReached("claude", null);
        var later = node.Time.GetUtcNow().AddHours(4);
        node.Node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
        {
            if (!spec.Arguments.Contains("/usage")) return Task.FromResult(FakeProcessRunner.Exit(0, "2.1.358 (Claude Code)"));
            node.Agents.UsageLimitReached("claude", later);
            return Task.FromResult(FakeProcessRunner.Exit(0,
                """{"is_error":false,"num_turns":0,"result":"Current session: 0% used\nCurrent week (all models): 0% used"}"""));
        };
        node.Time.Advance(AgentRegistry.ProbeInterval);
        await node.Agents.ProbeAllAsync(default);
        Assert.Equal(later.AddMinutes(1), node.Agents.StatusOf("claude")!.ResumesAt);
    }

    // AC4: a signed-out agent costs the job nothing, and it runs once the agent works again.
    [Fact]
    public async Task A_job_that_finds_its_agent_signed_out_keeps_its_attempts()
    {
        await using var node = await StartAsync();
        var signedIn = false;
        node.Agent.Script = (request, ct) => Volatile.Read(ref signedIn) ? Answers("TUTTI_OK\ndone")(request, ct) : Answers(null, 1, "Not logged in")(request, ct);
        var run = await node.RunAsync(Card(1));
        await node.EventuallyAsync(() => node.Agents.StatusOf("claude")!.Reason == "signed-out");
        await node.EventuallyAsync(async () => (await node.JobAsync(run, 1)).Status == JobStatus.Queued);
        var job = await node.GetAsync($"/api/jobs/{(await node.JobAsync(run, 1)).JobId}");
        Assert.Equal("agent-signed-out", job["waiting"]!["reason"]!.GetValue<string>());
        Volatile.Write(ref signedIn, true);
        await node.UntilAsync(run, "Succeeded", TimeSpan.FromMinutes(1));
        Assert.Equal(0, (await node.JobAsync(run, 1)).AttemptCount);
    }

    // AC5: a peer's suspended agent is a reason too, unless another computer can take the job.
    [Fact]
    public void A_job_that_waits_for_a_peers_agent_says_so()
    {
        var draft = new Tutti.Node.Jobs.JobDraft { Title = "t", Prompt = "p", RequiredCapabilities = ["agent:claude"] };
        Candidate Computer(params string[] capabilities) => new(true, 1, capabilities);
        var limited = Computer("os:linux", "agent:codex", "tutti:0.1.1", "tutti:suspended:claude:usage-limit:1769700000");
        var waiting = Waiting.For(draft, [Computer("agent:codex"), limited], null)!;
        Assert.Equal((JobWaiting.AgentLimit, "claude", DateTimeOffset.FromUnixTimeSeconds(1769700000)), (waiting.Reason, waiting.Agent, waiting.Until!.Value));
        Assert.Null(Waiting.For(draft, [limited, Computer("agent:claude")], null));
        Assert.Equal(JobWaiting.MissingCapabilities, Waiting.For(draft with { RequiredCapabilities = ["agent:claude", "tool:xcode"] }, [limited], null)!.Reason);
    }
}
