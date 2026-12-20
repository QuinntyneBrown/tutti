// Traces to: L2-083 (AC1-AC4, AC6: tutti follow)
using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.JobEventStreamTests;

namespace Tutti.Acceptance;

/// <summary><c>tutti follow</c> and <c>tutti submit --follow</c> against a node on a real port (L2-083).</summary>
public sealed class TuttiFollowTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("tutti-follow-").FullName;
    private readonly SemaphoreSlim _steps = new(0);

    public async ValueTask DisposeAsync()
    {
        _steps.Release(100);
        await _node.DisposeAsync();
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private JobState Job(Guid id) => _node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private static Dictionary<string, string> Env(string token, string url) => new() { ["TUTTI_TOKEN"] = token, ["TUTTI_URL"] = url };

    private async Task<(string Url, string Token)> StartAsync()
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        return (url, token);
    }

    /// <summary>An agent that prints <paramref name="lines"/>, stopping before each index in <paramref name="pauses"/> until
    /// the test lets it on, then writes <paramref name="output"/> as the job's output.</summary>
    private void Agent(string[] lines, int[] pauses, string output) =>
        _node.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (request, write, ct) =>
        {
            for (var i = 0; i < lines.Length; i++)
            {
                if (pauses.Contains(i)) await _steps.WaitAsync(ct);
                await write(lines[i]);
            }
            File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"], output);
            return new AgentRunResult(0, false);
        };

    private async Task<Guid> SendAsync(string token, string url, string prompt)
    {
        var run = await TuttiCliTests.TuttiAsync(["submit", prompt], Env(token, url), _folder);
        Assert.True(run.Exit == 0, run.Err);
        return Guid.Parse(run.Out.Trim());
    }

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToArray();

    // L2-083 AC1
    [Fact]
    public async Task Follow_prints_each_line_as_the_agent_prints_it_then_the_output()
    {
        var (url, token) = await StartAsync();
        string[] said = ["Cloned the repository", "Ran 12 tests", "All 12 tests pass"];
        Agent(said, pauses: [1, 2], output: "12 tests pass");
        var id = await SendAsync(token, url, "Run the tests");

        var (running, err) = TuttiCliTests.StartTutti(["follow", id.ToString()], Env(token, url), _folder);

        await TestNode.Eventually(() => Lines(err.ToString()).Contains(said[0]), 10_000);
        Assert.DoesNotContain(said[1], Lines(err.ToString()));
        _steps.Release();
        await TestNode.Eventually(() => Lines(err.ToString()).Contains(said[1]), 10_000);
        Assert.DoesNotContain(said[2], Lines(err.ToString()));
        _steps.Release();

        var run = await running.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.True(run.Exit == 0, run.Err);
        Assert.Equal("12 tests pass\n", run.Out);
        Assert.Equal(said, Lines(run.Err).Where(said.Contains).ToArray());
        Assert.Contains("Succeeded", Lines(run.Err));
    }

    // L2-083 AC2
    [Fact]
    public async Task After_a_dropped_connection_each_line_appears_exactly_once()
    {
        var (url, token) = await StartAsync();
        await using var proxy = new DroppingProxy(url, drop: 0);
        var said = Enumerable.Range(1, 50).Select(n => $"Step {n} of 50").ToArray();
        Agent(said, pauses: [10], output: "50 steps done");
        var id = await SendAsync(token, url, "Take fifty steps");

        var (running, err) = TuttiCliTests.StartTutti(["follow", id.ToString()], Env(token, proxy.Address), _folder);
        await TestNode.Eventually(() => Lines(err.ToString()).Contains("Step 10 of 50"), 10_000);
        Assert.True(proxy.Cut() >= 1, "the stream was open");
        _steps.Release();

        var run = await running.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.True(run.Exit == 0, run.Err);
        Assert.Equal(said, Lines(run.Err).Where(l => l.StartsWith("Step ", StringComparison.Ordinal)).ToArray());
        Assert.Equal("50 steps done\n", run.Out);
    }

    // L2-083 AC3
    [Fact]
    public async Task Ctrl_C_stops_following_and_the_job_keeps_running()
    {
        var (url, token) = await StartAsync();
        Agent(["Cloned the repository", "Never printed"], pauses: [1], output: "unused");
        var id = await SendAsync(token, url, "Run the slow tests");
        using var interrupt = new CancellationTokenSource();

        var (running, err) = TuttiCliTests.StartTutti(["follow", id.ToString()], Env(token, url), _folder, interrupt.Token);
        await TestNode.Eventually(() => Lines(err.ToString()).Contains("Cloned the repository"), 10_000);
        await interrupt.CancelAsync();

        var run = await running.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(130, run.Exit);
        Assert.Contains($"Stopped following. The job keeps running; cancel it with: tutti cancel {id}", Lines(run.Err));
        Assert.Equal("", run.Out);
        Assert.Equal(JobStatus.Running, Job(id).Status);
    }

    // L2-083 AC4
    [Fact]
    public async Task Submit_follow_follows_the_new_job()
    {
        var (url, token) = await StartAsync();
        string[] said = ["Read the README", "Wrote a summary"];
        Agent(said, pauses: [], output: "A tool that sends agent jobs to computers at home.");

        var run = await TuttiCliTests.TuttiAsync(["submit", "--follow", "Summarise the README"], Env(token, url), _folder);

        Assert.True(run.Exit == 0, run.Err);
        var lines = Lines(run.Err);
        Assert.StartsWith("Job ", lines[0]);
        var id = Guid.Parse(lines[0]["Job ".Length..]);
        Assert.Equal(JobStatus.Succeeded, Job(id).Status);
        Assert.Equal(said, lines.Where(said.Contains).ToArray());
        Assert.Equal("A tool that sends agent jobs to computers at home.\n", run.Out);
    }

    [Fact]
    public async Task Submit_takes_wait_or_follow_not_both()
    {
        var run = await TuttiCliTests.TuttiAsync(["submit", "--wait", "--follow", "x"], new Dictionary<string, string> { ["TUTTI_TOKEN"] = "tutti_unused" }, _folder);
        Assert.Equal(2, run.Exit);
        Assert.Equal("Use --wait or --follow, not both: --follow waits too.", run.Err.Trim());
    }

    // L2-083 AC6
    [Fact]
    public async Task Another_clients_job_output_is_404_and_the_app_still_reads_it()
    {
        var (url, token) = await StartAsync();
        Agent(["Read the README"], pauses: [], output: "Done");
        var (other, _) = await TokenAsync(_node, "Report bot");
        var theirs = await SendAsync(other, url, "Their job");
        await TestNode.Eventually(() => Job(theirs).Status == JobStatus.Succeeded, 10_000);

        static HttpRequestMessage Stream(Guid id)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"/api/jobs/{id}/output");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
            return request;
        }

        var mine = Bearer(_node, token);
        Assert.Equal(HttpStatusCode.NotFound, (await mine.SendAsync(Stream(theirs))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mine.GetAsync($"/api/jobs/{theirs}/output")).StatusCode);

        using var own = await Bearer(_node, other).SendAsync(Stream(theirs), HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        var app = await _node.CreateSessionClientAsync();
        using var owner = await app.SendAsync(Stream(theirs), HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, owner.StatusCode);
        Assert.Contains("Read the README", await owner.Content.ReadAsStringAsync());

        var run = await TuttiCliTests.TuttiAsync(["follow", theirs.ToString()], Env(token, url), _folder);
        Assert.Equal(4, run.Exit);
        Assert.Equal($"No job {theirs} for this token", run.Err.Trim());
    }

    // L2-083 AC6: the job read is refused at once; the stream is refused only once the follower has been stopped.
    // The job read's message stands.
    [Fact]
    public async Task A_refused_stream_after_the_job_read_is_refused_does_not_change_the_message()
    {
        var id = Guid.NewGuid();
        var handler = new LateStreamRefusal();
        var error = new TuttiCliTests.LiveWriter();
        var context = new Tutti.Cli.CliContext(name => name == "TUTTI_TOKEN" ? "tutti_" + new string('a', 43) : null, new StringReader(""),
            new StringWriter(), error, _folder, Handler: handler, RetryDelay: TimeSpan.FromMilliseconds(10), PollInterval: TimeSpan.FromMilliseconds(25));

        var exit = await Tutti.Cli.TuttiCli.RunAsync(["follow", id.ToString()], context);

        Assert.True(handler.StreamRefused, "The stream was never asked for.");
        Assert.Equal(4, exit);
        Assert.Equal($"No job {id} for this token", error.ToString().Trim());
    }

    /// <summary>Refuses the job read at once, and holds each stream request until the job read has been refused.</summary>
    private sealed class LateStreamRefusal : HttpMessageHandler
    {
        private readonly TaskCompletionSource _jobRefused = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public volatile bool StreamRefused;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/output", StringComparison.Ordinal))
            {
                await _jobRefused.Task;
                await Task.Delay(50, CancellationToken.None); // the follower is being stopped by now
                StreamRefused = true;
            }
            else _jobRefused.TrySetResult();
            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent("""{"title":"Job not found","status":404}""", System.Text.Encoding.UTF8, "application/problem+json"),
            };
        }
    }
}
