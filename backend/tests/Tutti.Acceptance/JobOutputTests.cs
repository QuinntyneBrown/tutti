// Traces to: L2-065, L2-020, L2-030, L2-048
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
/// A job's output (slice 102): the agent writes its answer to TUTTI_OUTPUT_FILE, and the computer that ran it puts
/// the answer, redacted and, for JSON, parsed, into the result that every computer returns.
/// </summary>
public class JobOutputTests
{
    internal static JsonObject Draft(string? format = null)
    {
        var draft = new JsonObject { ["kind"] = "custom", ["title"] = "Count invoices", ["prompt"] = $"Count invoices {Guid.NewGuid()}", ["maxAttempts"] = 1 };
        if (format is not null) draft["output"] = new JsonObject { ["format"] = format };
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

    private static async Task<JsonElement> Finished(TestNode node, Guid id)
    {
        await TestNode.Eventually(() => Job(node, id).Status.IsTerminal());
        return await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
    }

    /// <summary>An agent that writes <paramref name="content"/> to its output file (or nothing when null), prints the lines, and exits 0.</summary>
    internal static Func<AgentRunRequest, CancellationToken, Task<(IReadOnlyList<string>, AgentRunResult)>> Writes(string? content, params string[] lines) =>
        (request, _) =>
        {
            var path = request.Environment?.GetValueOrDefault("TUTTI_OUTPUT_FILE")
                ?? throw new InvalidOperationException("TUTTI_OUTPUT_FILE is not set.");
            if (content is not null) File.WriteAllText(path, content);
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((lines.Length > 0 ? lines : ["done"], new AgentRunResult(0, false)));
        };

    private static async Task<(TestNode, FakeAgentRunner)> NodeWithAgent()
    {
        var node = new TestNode();
        await node.InstallFakeAgentAsync();
        return (node, node.Services.GetRequiredService<FakeAgentRunner>());
    }

    // L2-065 AC7. A successful process can report a blocked task.
    [Theory]
    [InlineData("**Blocked.** GitHub refused the connection.", "Failed")]
    [InlineData("TUTTI_FAILED\r\nGitHub refused the connection.", "Failed")]
    [InlineData("Blocked: GitHub refused the connection.", "Failed")]
    [InlineData("Fixed the blocked connection.", "Succeeded")]
    [InlineData("Blocked requests now retry.", "Succeeded")]
    public async Task Standalone_text_uses_the_answer_to_detect_a_blocker(string answer, string expected)
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = Writes(answer, "Blocked: stale log message");

        var job = await Finished(node, await Submit(node, Draft()));

        Assert.Equal(expected, job.GetProperty("status").GetString());
        if (expected == "Failed")
            Assert.Contains("GitHub refused", job.GetProperty("result").GetProperty("summary").GetString());
    }

    // L2-065 AC1 (this computer): JSON written to the file comes back parsed as result.output.
    [Fact]
    public async Task Json_output_comes_back_parsed_in_the_result()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = Writes("{\"total\": 3}");

        var job = await Finished(node, await Submit(node, Draft("json")));

        Assert.Equal("Succeeded", job.GetProperty("status").GetString());
        var output = job.GetProperty("result").GetProperty("output");
        Assert.Equal(JsonValueKind.Object, output.ValueKind);
        Assert.Equal(3, output.GetProperty("total").GetInt32());
        Assert.Equal("json", job.GetProperty("draft").GetProperty("output").GetProperty("format").GetString());
    }

    // L2-065 AC2: with the default format and nothing in the file, the output is the result summary.
    [Fact]
    public async Task Text_output_falls_back_to_the_summary_when_the_file_is_empty()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = Writes(null, "done");

        var job = await Finished(node, await Submit(node, Draft()));

        Assert.Equal("done", job.GetProperty("result").GetProperty("output").GetString());
    }

    // L2-065: text written to the file is the output, as a string.
    [Fact]
    public async Task Text_output_is_the_file_content()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = Writes("Three invoices: 101, 102, 103.\n", "working", "done");

        var job = await Finished(node, await Submit(node, Draft("text")));

        Assert.Equal("Three invoices: 101, 102, 103.\n", job.GetProperty("result").GetProperty("output").GetString());
    }

    // L2-065 AC3: JSON that doesn't parse, or no output at all, fails the job with a plain summary.
    [Fact]
    public async Task Json_output_that_does_not_parse_fails_the_job()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = Writes("not json");

        var job = await Finished(node, await Submit(node, Draft("json")));

        Assert.Equal("Failed", job.GetProperty("status").GetString());
        Assert.StartsWith("The output is not valid JSON: ", job.GetProperty("result").GetProperty("summary").GetString());
        Assert.False(job.GetProperty("result").TryGetProperty("output", out var o) && o.ValueKind != JsonValueKind.Null);
    }

    [Fact]
    public async Task Json_job_whose_agent_writes_nothing_fails()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = Writes(null);

        var job = await Finished(node, await Submit(node, Draft("json")));

        Assert.Equal("Failed", job.GetProperty("status").GetString());
        Assert.Equal("The agent wrote no output", job.GetProperty("result").GetProperty("summary").GetString());
    }

    // L2-065 AC4: more than 256 KiB fails the job.
    [Fact]
    public async Task Output_larger_than_256_KiB_fails_the_job()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = Writes(new string('x', 256 * 1024 + 1));

        var job = await Finished(node, await Submit(node, Draft()));

        Assert.Equal("Failed", job.GetProperty("status").GetString());
        Assert.Equal("The output is larger than 256 KiB", job.GetProperty("result").GetProperty("summary").GetString());
    }

    // L2-065 AC4: exactly 256 KiB is allowed.
    [Fact]
    public async Task Output_of_exactly_256_KiB_is_kept()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = Writes(new string('x', 256 * 1024));

        var job = await Finished(node, await Submit(node, Draft()));

        Assert.Equal("Succeeded", job.GetProperty("status").GetString());
        Assert.Equal(256 * 1024, job.GetProperty("result").GetProperty("output").GetString()!.Length);
    }

    // L2-065 AC5: only text and json; nothing else inside output.
    [Theory]
    [InlineData("""{ "format": "xml" }""", "output.format")]
    [InlineData("""{ "format": 3 }""", "output.format")]
    [InlineData("""{ "format": "json", "style": "pretty" }""", "output.style")]
    [InlineData("\"json\"", "output")]
    public async Task An_unknown_output_format_is_refused(string output, string field)
    {
        await using var node = new TestNode();
        var draft = Draft();
        draft["output"] = JsonNode.Parse(output);

        var response = await Post(node, draft);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out _), errors.ToString());
    }

    // L2-065 AC6 and L2-048: a credential the agent writes into its output is redacted before it is stored.
    [Fact]
    public async Task A_credential_in_the_output_is_redacted()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        var secret = "ghp_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(18));
        node.Services.GetRequiredService<FakeEnvironment>().Variables["GITHUB_TOKEN"] = secret;
        node.Services.GetRequiredService<Tutti.Node.Security.Redactor>().Refresh();
        runner.Script = Writes($"{{\"token\": \"{secret}\"}}");

        var job = await Finished(node, await Submit(node, Draft("json")));

        Assert.Equal("Succeeded", job.GetProperty("status").GetString());
        Assert.Equal("[REDACTED]", job.GetProperty("result").GetProperty("output").GetProperty("token").GetString());
        Assert.DoesNotContain(secret, job.GetRawText());
    }

    // L2-030: the agent is told where to write, and the file is inside its workspace.
    [Fact]
    public async Task The_agent_is_told_where_to_write_its_answer()
    {
        var (node, runner) = await NodeWithAgent();
        await using var _ = node;
        runner.Script = Writes("{}");

        var id = await Submit(node, Draft("json"));
        await Finished(node, id);

        var run = Assert.Single(runner.Runs);
        var path = run.Environment!["TUTTI_OUTPUT_FILE"]!;
        Assert.StartsWith(run.WorkingDirectory, path);
        var prompt = run.Arguments[run.Arguments.ToList().IndexOf("-p") + 1];
        Assert.Contains("TUTTI_OUTPUT_FILE", prompt);
        Assert.Contains("one JSON value", prompt);
    }
}

/// <summary>The output travels with the result, so a peer returns it too (L2-065 AC1).</summary>
public sealed class JobOutputReplicationTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public JobOutputReplicationTests() => _network = new SimulatedNetwork(_time, seed: 65);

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

    [Fact]
    public async Task A_peer_returns_the_output_of_a_job_another_computer_ran()
    {
        var a = Node("a");
        var b = Node("b");
        await b.InstallFakeAgentAsync();
        b.Services.GetRequiredService<FakeAgentRunner>().Script = JobOutputTests.Writes("{\"total\": 3}");
        (await (await b.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)
            && b.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online));

        var response = await (await a.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", JobOutputTests.Draft("json"));
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await Drive(() => a.Services.GetRequiredService<LedgerStore>().GetJob(id)?.Status == JobStatus.Succeeded);

        var job = await (await a.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        Assert.Equal(3, job.GetProperty("result").GetProperty("output").GetProperty("total").GetInt32());
    }
}
