// Traces to: L2-064, L2-020, L2-030
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>
/// A job's time limit (slice 101). The worker hands the runner the shorter of the job's limit and the profile's
/// timeout when the agent starts; the real runner stops the process tree when it runs out (L2-030 AC3).
/// </summary>
public class JobTimeLimitTests
{
    private static JsonObject Draft(JsonNode? timeLimit = null, params Guid[] dependsOn)
    {
        var draft = new JsonObject { ["kind"] = "implement", ["title"] = "Export invoices", ["prompt"] = $"Export invoices {Guid.NewGuid()}" };
        if (timeLimit is not null) draft["timeLimitSeconds"] = timeLimit;
        if (dependsOn.Length > 0) draft["dependsOn"] = new JsonArray(dependsOn.Select(d => (JsonNode)d.ToString()).ToArray());
        return draft;
    }

    private static async Task<HttpResponseMessage> Post(TestNode node, JsonObject draft) =>
        await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", draft);

    private static async Task<Guid> Submit(TestNode node, JsonObject draft)
    {
        var response = await Post(node, draft);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static JobState Job(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private static async Task<JobState> Finished(TestNode node, Guid id)
    {
        await TestNode.Eventually(() => Job(node, id).Status.IsTerminal());
        return Job(node, id);
    }

    private static Task<(IReadOnlyList<string>, AgentRunResult)> TimesOut() =>
        Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["still working"], new AgentRunResult(-1, true)));

    // L2-064 AC1: the agent gets 60 s, and a run that reaches them fails with "Timed out after 60 s".
    [Fact]
    public async Task A_job_that_runs_out_of_its_time_limit_fails_with_the_limit_in_its_summary()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        runner.Script = (_, _) => TimesOut();

        var id = await Submit(node, Draft(60));
        var job = await Finished(node, id);

        Assert.Equal(TimeSpan.FromSeconds(60), Assert.Single(runner.Runs).Timeout);
        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal("Timed out after 60 s", job.Result?.Summary);
        var detail = await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        Assert.Equal(60, detail.GetProperty("draft").GetProperty("timeLimitSeconds").GetInt32());
    }

    // L2-064 AC2: a profile timeout shorter than the job's limit wins, and the summary names it.
    [Fact]
    public async Task The_profile_timeout_wins_when_it_is_shorter_than_the_time_limit()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var client = await node.CreateSessionClientAsync();
        var put = await client.PutAsJsonAsync("/api/node/settings", new JsonObject
        {
            ["agents"] = new JsonArray(new JsonObject { ["name"] = "claude", ["timeoutSeconds"] = 300 }),
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        runner.Script = (_, _) => TimesOut();

        var job = await Finished(node, await Submit(node, Draft(600)));

        Assert.Equal(TimeSpan.FromSeconds(300), Assert.Single(runner.Runs).Timeout);
        Assert.Equal("Timed out after 300 s", job.Result?.Summary);
    }

    // L2-064: with no time limit, the profile's timeout applies as before (L2-030 AC3).
    [Fact]
    public async Task Without_a_time_limit_the_profile_timeout_applies()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        runner.Script = (_, _) => TimesOut();

        var id = await Submit(node, Draft());
        var job = await Finished(node, id);

        Assert.Equal(TimeSpan.FromSeconds(1800), Assert.Single(runner.Runs).Timeout);
        Assert.Equal("Timed out after 1800 s", job.Result?.Summary);
        var detail = await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        Assert.False(detail.GetProperty("draft").TryGetProperty("timeLimitSeconds", out var limit) && limit.ValueKind != JsonValueKind.Null);
    }

    // L2-064 AC3: the limit is a whole number of seconds from 60 to 14,400.
    [Theory]
    [InlineData("59")]
    [InlineData("14401")]
    [InlineData("\"10m\"")]
    [InlineData("90.5")]
    [InlineData("true")]
    public async Task A_time_limit_out_of_range_or_not_a_whole_number_is_refused(string value)
    {
        await using var node = new TestNode();
        var draft = Draft(JsonNode.Parse(value));

        var response = await Post(node, draft);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("timeLimitSeconds", out _), errors.ToString());
        var list = await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/jobs");
        Assert.Equal(0, list.GetProperty("items").GetArrayLength());
    }

    // L2-064 AC3: both ends of the range are allowed.
    [Theory]
    [InlineData(60)]
    [InlineData(14_400)]
    public async Task A_time_limit_at_either_end_of_the_range_is_accepted(int seconds)
    {
        await using var node = new TestNode();

        var response = await Post(node, Draft(seconds));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    // L2-064 AC4: time waiting in the queue does not count; the agent gets the whole limit when it starts.
    [Fact]
    public async Task Time_in_the_queue_does_not_count_against_the_limit()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var release = new TaskCompletionSource();
        runner.Script = async (request, _) =>
        {
            if (request.Timeout == TimeSpan.FromSeconds(1800)) await release.Task; // the first job holds the second back
            return ((IReadOnlyList<string>)["done"], new AgentRunResult(0, false));
        };

        var first = await Submit(node, Draft());
        await TestNode.Eventually(() => Job(node, first).Status == JobStatus.Running);
        var second = await Submit(node, Draft(600, first));
        await Task.Delay(1500); // the second job waits behind the first
        Assert.Equal(JobStatus.Blocked, Job(node, second).Status);
        release.SetResult();

        await Finished(node, second);

        Assert.Equal(TimeSpan.FromSeconds(600), runner.Runs.Last().Timeout);
        Assert.Equal(JobStatus.Succeeded, Job(node, second).Status);
    }
}

/// <summary>The limit travels with the draft, so the peer that runs the job applies it (L2-064).</summary>
public sealed class JobTimeLimitReplicationTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public JobTimeLimitReplicationTests() => _network = new SimulatedNetwork(_time, seed: 64);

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

    private async Task Drive(Func<bool> condition, int maxMs = 30_000)
    {
        var moved = 0;
        while (!condition())
        {
            await Task.Delay(50);
            if (condition()) break;
            _time.Advance(TimeSpan.FromMilliseconds(20));
            moved += 20;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
        }
    }

    // L2-064 AC1 on a peer: the job is queued on a, which has no agent, and b runs it with the job's limit.
    [Fact]
    public async Task The_peer_that_runs_the_job_applies_its_time_limit()
    {
        var a = Node("a");
        var b = Node("b");
        await b.InstallFakeAgentAsync();
        var runner = b.Services.GetRequiredService<FakeAgentRunner>();
        runner.Script = (_, _) => Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["still working"], new AgentRunResult(-1, true)));
        (await (await b.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)
            && b.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online));

        var draft = new JsonObject { ["kind"] = "implement", ["title"] = "Export invoices", ["prompt"] = $"Export {Guid.NewGuid()}", ["timeLimitSeconds"] = 120 };
        var response = await (await a.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", draft);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await Drive(() => a.Services.GetRequiredService<LedgerStore>().GetJob(id)?.Status.IsTerminal() == true);

        Assert.Equal(TimeSpan.FromSeconds(120), Assert.Single(runner.Runs).Timeout);
        Assert.Equal("Timed out after 120 s", a.Services.GetRequiredService<LedgerStore>().GetJob(id)!.Result?.Summary);
    }
}
