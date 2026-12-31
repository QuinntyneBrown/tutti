// Traces to: L2-080 (AC1-AC6: tutti wait and tutti submit --wait)
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Cli;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.JobEventStreamTests;

namespace Tutti.Acceptance;

/// <summary>
/// <c>tutti wait</c> and <c>tutti submit --wait</c> against a node on a real port (L2-080): the output on standard output,
/// status changes on standard error, and the exit codes.
/// </summary>
public sealed class TuttiWaitTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("tutti-wait-").FullName;
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async ValueTask DisposeAsync()
    {
        _release.TrySetResult();
        await _node.DisposeAsync();
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private FakeAgentRunner Agent => _node.Services.GetRequiredService<FakeAgentRunner>();

    private JobState Job(Guid id) => _node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private async Task<(string Url, string Token)> StartAsync()
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        _node.SkipRetryWaits();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        return (url, token);
    }

    /// <summary>A job sent with this client's token, with a JSON output and an optional schema.</summary>
    private async Task<Guid> SendAsync(string token, string url, params string[] args)
    {
        var run = await TuttiAsync(token, url, ["submit", .. args]);
        Assert.True(run.Exit == 0, run.Err);
        return Guid.Parse(run.Out.Trim());
    }

    private Task<TuttiCliTests.Run> TuttiAsync(string token, string url, string[] args, CancellationToken cancel = default) =>
        TuttiCliTests.TuttiAsync(args, new Dictionary<string, string> { ["TUTTI_TOKEN"] = token, ["TUTTI_URL"] = url }, _folder, cancel: cancel);

    // L2-080 AC1
    [Fact]
    public async Task A_succeeded_jobs_json_output_is_printed_on_one_compact_line_and_exits_0()
    {
        var (url, token) = await StartAsync();
        Agent.Script = JobOutputTests.Writes("{ \"total\": 3 }");
        var id = await SendAsync(token, url, "--format", "json", "Count the invoices");

        var run = await TuttiAsync(token, url, ["wait", id.ToString()]);

        Assert.Equal(0, run.Exit);
        Assert.Equal("{\"total\":3}\n", run.Out);

        var pretty = await TuttiAsync(token, url, ["wait", id.ToString(), "--pretty"]);
        Assert.Equal("{\n  \"total\": 3\n}\n", pretty.Out.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task Text_output_is_printed_as_it_is()
    {
        var (url, token) = await StartAsync();
        Agent.Script = JobOutputTests.Writes("Three invoices.\nAll paid.");
        var id = await SendAsync(token, url, "Count the invoices");
        var run = await TuttiAsync(token, url, ["wait", id.ToString(), "--quiet"]);
        Assert.Equal(0, run.Exit);
        Assert.Equal("Three invoices.\nAll paid.\n", run.Out);
        Assert.Equal("", run.Err);
    }

    [Fact]
    public async Task While_waiting_it_shows_working_with_the_reason_then_working_on_the_computer()
    {
        var (url, token) = await StartAsync();
        await WaitingReasonTests.SetAsync(_node, new JsonObject { ["accepting"] = false });
        Agent.Streaming = async (_, write, ct) =>
        {
            await write("working");
            await _release.Task.WaitAsync(ct);
            return new AgentRunResult(0, false);
        };
        var id = await SendAsync(token, url, "Count the invoices");
        var waiting = TuttiAsync(token, url, ["wait", id.ToString()]);
        await Task.Delay(300);
        await WaitingReasonTests.SetAsync(_node, new JsonObject { ["accepting"] = true });
        await TestNode.Eventually(() => Job(id).Status == JobStatus.Running);
        await Task.Delay(300);
        _release.SetResult();

        var run = await waiting;
        Assert.Equal(0, run.Exit);
        var name = (await (await _node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/node/settings")).GetProperty("name").GetString();
        var lines = run.Err.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd()).ToList();
        Assert.Equal(["Working",
            "No computer can take this job. None is accepting jobs. It stays queued until an owner turns on Accept jobs, or you cancel it.",
            $"Working on {name}", "Done"], lines);
    }

    // L2-080 AC2
    [Fact]
    public async Task A_historical_schema_failure_shows_the_summary_and_each_error_and_exits_1()
    {
        var (url, token) = await StartAsync();
        File.WriteAllText(Path.Combine(_folder, "result.json"),
            """{ "type": "object", "required": ["total"], "properties": { "total": { "type": "integer" } } }""");
        await WaitingReasonTests.SetAsync(_node, new JsonObject { ["accepting"] = false });
        var id = await SendAsync(token, url, "--schema", "result.json", "Count the invoices");
        var ledger = _node.Services.GetRequiredService<LocalLedger>();
        var worker = Guid.NewGuid();
        ledger.Record(new JobClaimed { JobId = id, Node = worker });
        ledger.Record(new JobCompleted
        {
            JobId = id, Node = worker, Outcome = JobOutcome.Failed, Summary = "Schema mismatch",
            Output = JsonSerializer.SerializeToElement(new { total = "three" }),
            OutputErrors = [new("/total", "Expected an integer")]
        });

        var run = await TuttiAsync(token, url, ["wait", id.ToString(), "--quiet"]);

        Assert.Equal(1, run.Exit);
        var lines = run.Err.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd()).ToList();
        Assert.StartsWith("The job failed: ", lines[0]);
        Assert.Contains(lines, l => l.StartsWith("/total: ", StringComparison.Ordinal));
        Assert.Equal("{\"total\":\"three\"}\n", run.Out); // still given, marked as not matching (L2-066)
    }

    // L2-080 AC3
    [Fact]
    public async Task Submit_with_wait_prints_the_output_and_exits_as_wait_does()
    {
        var (url, token) = await StartAsync();
        Agent.Script = JobOutputTests.Writes("{ \"total\": 3 }");
        var run = await TuttiAsync(token, url, ["submit", "--wait", "--format", "json", "Count the invoices"]);
        Assert.Equal(0, run.Exit);
        Assert.Equal("{\"total\":3}\n", run.Out);
        Assert.Matches(@"^Job [0-9a-f-]{36}$", run.Err.Split('\n')[0].TrimEnd());

        Agent.Script = JobOutputTests.Writes("TUTTI_FAILED\nboom");
        var pending = await TuttiAsync(token, url, ["submit", "--wait", "--timeout", "1s", "--quiet", "Break the build"]);
        Assert.Equal(7, pending.Exit);
        Assert.StartsWith("Job ", pending.Err);
        Assert.Contains("still working", pending.Err);
    }

    // L2-080 AC4
    [Fact]
    public async Task A_timeout_exits_7_and_leaves_the_job_running()
    {
        var (url, token) = await StartAsync();
        Agent.Streaming = async (_, write, ct) =>
        {
            await write("working");
            await _release.Task.WaitAsync(ct);
            return new AgentRunResult(0, false);
        };
        var id = await SendAsync(token, url, "Run the slow tests");
        await TestNode.Eventually(() => Job(id).Status == JobStatus.Running);

        var started = DateTime.UtcNow;
        var run = await TuttiAsync(token, url, ["wait", id.ToString(), "--timeout", "1s", "--quiet"]);

        Assert.Equal(7, run.Exit);
        Assert.InRange(DateTime.UtcNow - started, TimeSpan.FromSeconds(0.9), TimeSpan.FromSeconds(10));
        Assert.Equal($"Stopped waiting after 1s. The job is still working; tutti wait {id} waits again.", run.Err.Trim());
        Assert.Equal(JobStatus.Running, Job(id).Status);
    }

    // L2-080 AC5
    [Fact]
    public async Task When_the_network_drops_while_waiting_it_keeps_trying_and_still_prints_the_output()
    {
        var (url, token) = await StartAsync();
        Agent.Streaming = async (request, write, ct) =>
        {
            await write("working");
            await _release.Task.WaitAsync(ct);
            File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, "{ \"total\": 3 }");
            return new AgentRunResult(0, false);
        };
        await using var proxy = new DroppingProxy(url, drop: 0);
        var id = await SendAsync(token, url, "--format", "json", "Count the invoices");
        var (waiting, err) = TuttiCliTests.StartTutti(["wait", id.ToString()],
            new Dictionary<string, string> { ["TUTTI_TOKEN"] = token, ["TUTTI_URL"] = proxy.Address }, _folder);
        // Each step names itself and shows what tutti printed if it takes too long.
        async Task Step(string what, Func<bool> done)
        {
            try { await TestNode.Eventually(done, 10_000); }
            catch (TimeoutException) { throw new TimeoutException($"{what}: not within 10 s. The job is {Job(id).Status}; tutti printed: {err}"); }
        }

        await Step("tutti shows Working", () => Job(id).Status == JobStatus.Running && err.ToString().Contains("Working on"));

        proxy.Down = true; // every connection is reset, as with the Wi-Fi off
        await Step("tutti loses touch", () => err.ToString().Contains("Lost touch with Tutti. Trying again…"));
        _release.SetResult();
        await Step("the job succeeds", () => Job(id).Status == JobStatus.Succeeded);
        proxy.Down = false;

        var run = await waiting.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(0, run.Exit);
        Assert.Equal("{\"total\":3}\n", run.Out);
        Assert.Single(run.Err.ReplaceLineEndings("\n").Split('\n'), l => l == "Lost touch with Tutti. Trying again…");
    }

    // L2-080 AC6
    [Fact]
    public async Task A_cancelled_job_says_who_cancelled_it_and_exits_6()
    {
        var (url, token) = await StartAsync();
        Agent.Streaming = async (_, write, ct) =>
        {
            await write("working");
            await Task.Delay(Timeout.Infinite, ct);
            return new AgentRunResult(0, true);
        };
        var id = await SendAsync(token, url, "Run the slow tests");
        await TestNode.Eventually(() => Job(id).Status == JobStatus.Running);
        var waiting = TuttiAsync(token, url, ["wait", id.ToString(), "--quiet"]);

        (await Bearer(_node, token).PostAsync($"/api/jobs/{id}/cancel", null)).EnsureSuccessStatusCode();

        var run = await waiting;
        Assert.Equal(6, run.Exit);
        Assert.Equal("The job was cancelled by Laptop CLI", run.Err.Trim());

        // Cancelled in the app: by the owner.
        var other = await SendAsync(token, url, "Run the other slow tests");
        await TestNode.Eventually(() => Job(other).Status == JobStatus.Running);
        (await (await _node.CreateSessionClientAsync()).PostAsync($"/api/jobs/{other}/cancel", null)).EnsureSuccessStatusCode();
        Assert.Equal("The job was cancelled by the owner, in the Tutti app", (await TuttiAsync(token, url, ["wait", other.ToString(), "--quiet"])).Err.Trim());
    }

    // L2-080: interrupted (Ctrl+C) exits 130 and leaves the job running.
    [Fact]
    public async Task Interrupting_exits_130_without_cancelling_the_job()
    {
        var (url, token) = await StartAsync();
        Agent.Streaming = async (_, write, ct) =>
        {
            await write("working");
            await _release.Task.WaitAsync(ct);
            return new AgentRunResult(0, false);
        };
        var id = await SendAsync(token, url, "Run the slow tests");
        await TestNode.Eventually(() => Job(id).Status == JobStatus.Running);

        using var interrupt = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        var run = await TuttiAsync(token, url, ["wait", id.ToString(), "--quiet"], interrupt.Token);

        Assert.Equal(130, run.Exit);
        Assert.Equal($"Stopped waiting. The job keeps running; cancel it with: tutti cancel {id}", run.Err.Trim());
        Assert.Equal(JobStatus.Running, Job(id).Status);
        Assert.False(Job(id).CancelRequested);
    }

    [Fact]
    public async Task Waiting_for_another_clients_job_or_a_bad_id()
    {
        var (url, token) = await StartAsync();
        var (other, _) = await TokenAsync(_node, "Report bot");
        var theirs = await SendAsync(other, url, "Their job");

        var run = await TuttiAsync(token, url, ["wait", theirs.ToString()]);
        Assert.Equal(4, run.Exit);
        Assert.Equal($"No job {theirs} for this token", run.Err.Trim());

        var bad = await TuttiAsync(token, url, ["wait", "not-an-id"]);
        Assert.Equal(2, bad.Exit);
    }
}
