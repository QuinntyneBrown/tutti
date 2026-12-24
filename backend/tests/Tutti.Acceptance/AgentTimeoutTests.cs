// Traces to: L2-263 (AC1-AC5), L2-030, L2-064
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>
/// Configurable per-agent run timeouts, off by default (issue 284, L2-263).
/// </summary>
public class AgentTimeoutTests
{
    private static JsonObject Draft(int? timeLimit = null)
    {
        var draft = new JsonObject
        {
            ["kind"] = "implement",
            ["title"] = "Run long task",
            ["prompt"] = $"Work {Guid.NewGuid()}",
        };
        if (timeLimit is { } limit) draft["timeLimitSeconds"] = limit;
        return draft;
    }

    private static async Task<Guid> Submit(TestNode node, JsonObject draft)
    {
        var response = await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", draft);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static JobState Job(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private static async Task<JobState> Finished(TestNode node, Guid id)
    {
        await TestNode.Eventually(() => Job(node, id).Status.IsTerminal());
        return Job(node, id);
    }

    private static async Task<JsonElement> Settings(TestNode node) =>
        await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/node/settings");

    private static async Task<HttpResponseMessage> PutSettings(TestNode node, JsonObject body) =>
        await (await node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", body);

    private static int? TimeoutSecondsOf(JsonElement agent) =>
        agent.TryGetProperty("timeoutSeconds", out var t) && t.ValueKind != JsonValueKind.Null ? t.GetInt32() : null;

    // L2-263 AC1: default settings leave agent timeouts off, and jobs without timeLimitSeconds run with no timeout.
    [Fact]
    public async Task Default_agent_runs_with_no_timeout()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();

        var settings = await Settings(node);
        foreach (var agent in settings.GetProperty("agents").EnumerateArray())
            Assert.Null(TimeoutSecondsOf(agent));

        var job = await Finished(node, await Submit(node, Draft()));
        Assert.Equal(JobStatus.Succeeded, job.Status);
        var run = Assert.Single(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
        Assert.Null(run.Timeout);
    }

    // L2-263 AC2: enabling a per-agent timeout persists across restarts and stops runs that exceed it.
    [Fact]
    public async Task Enabling_an_agent_timeout_persists_across_restart_and_applies_to_runs()
    {
        var data = TestNode.NewDataDirectory();
        await using (var node = TestNode.WithData(data))
        {
            await node.InstallFakeAgentAsync();
            var put = await PutSettings(node, new JsonObject
            {
                ["agents"] = new JsonArray(new JsonObject { ["name"] = "claude", ["timeoutSeconds"] = 1800 }),
            });
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        }

        await using var restarted = TestNode.WithData(data);
        await restarted.InstallFakeAgentAsync();
        var claude = (await Settings(restarted)).GetProperty("agents").EnumerateArray()
            .Single(a => a.GetProperty("name").GetString() == "claude");
        Assert.Equal(1800, TimeoutSecondsOf(claude));

        var runner = restarted.Services.GetRequiredService<FakeAgentRunner>();
        runner.Script = (_, _) => Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["still working"], new AgentRunResult(-1, true)));

        var job = await Finished(restarted, await Submit(restarted, Draft()));
        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal("Timed out after 1800 s", job.Result?.Summary);
        Assert.Equal(TimeSpan.FromSeconds(1800), Assert.Single(runner.Runs).Timeout);
    }

    // L2-263 AC3: saving timeoutSeconds: null turns the timer off and overrides startup config across restarts.
    [Fact]
    public async Task Disabling_an_agent_timeout_overrides_startup_config_across_restart()
    {
        var data = TestNode.NewDataDirectory();
        await using (var node = TestNode.WithData(data).WithSetting("Tutti:Agents:claude:TimeoutSeconds", "900"))
        {
            await node.InstallFakeAgentAsync();
            var initial = (await Settings(node)).GetProperty("agents").EnumerateArray()
                .Single(a => a.GetProperty("name").GetString() == "claude");
            Assert.Equal(900, TimeoutSecondsOf(initial));

            var put = await PutSettings(node, new JsonObject
            {
                ["agents"] = new JsonArray(new JsonObject { ["name"] = "claude", ["timeoutSeconds"] = null }),
            });
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            var after = (await put.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("agents").EnumerateArray()
                .Single(a => a.GetProperty("name").GetString() == "claude");
            Assert.Null(TimeoutSecondsOf(after));
        }

        await using var restarted = TestNode.WithData(data).WithSetting("Tutti:Agents:claude:TimeoutSeconds", "900");
        await restarted.InstallFakeAgentAsync();
        var claude = (await Settings(restarted)).GetProperty("agents").EnumerateArray()
            .Single(a => a.GetProperty("name").GetString() == "claude");
        Assert.Null(TimeoutSecondsOf(claude));

        var job = await Finished(restarted, await Submit(restarted, Draft()));
        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.Null(Assert.Single(restarted.Services.GetRequiredService<FakeAgentRunner>().Runs).Timeout);
    }

    // L2-263 AC3: startup config of 0 leaves the timeout off.
    [Fact]
    public async Task Startup_config_of_zero_leaves_agent_timeout_off()
    {
        await using var node = new TestNode().WithSetting("Tutti:Agents:claude:TimeoutSeconds", "0");
        await node.InstallFakeAgentAsync();

        var claude = (await Settings(node)).GetProperty("agents").EnumerateArray()
            .Single(a => a.GetProperty("name").GetString() == "claude");
        Assert.Null(TimeoutSecondsOf(claude));

        var job = await Finished(node, await Submit(node, Draft()));
        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.Null(Assert.Single(node.Services.GetRequiredService<FakeAgentRunner>().Runs).Timeout);
    }

    // L2-263 AC5: a job's timeLimitSeconds still applies when the agent timeout is off, and shorter wins when both are set.
    [Fact]
    public async Task Job_time_limit_applies_when_agent_timeout_is_off_and_shorter_wins_when_both_are_set()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();

        var first = await Finished(node, await Submit(node, Draft(timeLimit: 120)));
        Assert.Equal(JobStatus.Succeeded, first.Status);
        Assert.Equal(TimeSpan.FromSeconds(120), Assert.Single(runner.Runs).Timeout);

        (await PutSettings(node, new JsonObject
        {
            ["agents"] = new JsonArray(new JsonObject { ["name"] = "claude", ["timeoutSeconds"] = 300 }),
        })).EnsureSuccessStatusCode();

        var second = await Finished(node, await Submit(node, Draft(timeLimit: 600)));
        Assert.Equal(JobStatus.Succeeded, second.Status);
        Assert.Equal(TimeSpan.FromSeconds(300), runner.Runs.Last().Timeout);
    }

    // L2-263 AC4: server rejects out-of-range or non-integer timeoutSeconds without modifying settings.
    [Theory]
    [InlineData("0")]
    [InlineData("59")]
    [InlineData("14401")]
    [InlineData("\"1800\"")]
    [InlineData("90.5")]
    public async Task Invalid_agent_timeout_is_rejected(string value)
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        var body = $$"""{ "agents": [{ "name": "claude", "timeoutSeconds": {{value}} }] }""";
        var response = await client.PutAsync("/api/node/settings", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("agents[0].timeoutSeconds", out _), errors.ToString());
    }
}
