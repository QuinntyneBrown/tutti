// Traces to: L2-081 (AC1-AC3: tutti cancel)
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.JobEventStreamTests;

namespace Tutti.Acceptance;

/// <summary><c>tutti cancel</c> against a node on a real port (L2-081).</summary>
public sealed class TuttiCancelTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("tutti-cancel-").FullName;
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async ValueTask DisposeAsync()
    {
        _release.TrySetResult();
        await _node.DisposeAsync();
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private JobState Job(Guid id) => _node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private Task<TuttiCliTests.Run> TuttiAsync(string token, string url, params string[] args) =>
        TuttiCliTests.TuttiAsync(args, new Dictionary<string, string> { ["TUTTI_TOKEN"] = token, ["TUTTI_URL"] = url }, _folder);

    private async Task<Guid> SendAsync(string token, string url, string prompt)
    {
        var run = await TuttiAsync(token, url, "submit", prompt);
        Assert.True(run.Exit == 0, run.Err);
        return Guid.Parse(run.Out.Trim());
    }

    private async Task<(string Url, string Token)> StartAsync(bool blocking)
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        if (blocking)
            _node.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, ct) =>
            {
                await write("working");
                await _release.Task.WaitAsync(ct); // a cancel stops the process tree, which ends this
                return new AgentRunResult(0, false);
            };
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        return (url, token);
    }

    // L2-081 AC1
    [Fact]
    public async Task Cancel_with_wait_exits_0_once_the_running_job_is_cancelled()
    {
        var (url, token) = await StartAsync(blocking: true);
        var id = await SendAsync(token, url, "Run the slow tests");
        await TestNode.Eventually(() => Job(id).Status == JobStatus.Running);

        var run = await TuttiAsync(token, url, "cancel", id.ToString(), "--wait");

        Assert.Equal(0, run.Exit);
        Assert.Equal($"Cancelling {id}", run.Out.Trim());
        Assert.Equal(JobStatus.Cancelled, Job(id).Status);
        Assert.Equal("Laptop CLI", Job(id).CancelledBy!.Name);
    }

    [Fact]
    public async Task Cancel_without_wait_asks_and_returns_at_once()
    {
        var (url, token) = await StartAsync(blocking: true);
        var id = await SendAsync(token, url, "Run the slow tests");
        await TestNode.Eventually(() => Job(id).Status == JobStatus.Running);

        var run = await TuttiAsync(token, url, "cancel", id.ToString());

        Assert.Equal(0, run.Exit);
        Assert.Equal($"Cancelling {id}", run.Out.Trim());
        Assert.True(Job(id).CancelRequested);
        await TestNode.Eventually(() => Job(id).Status == JobStatus.Cancelled);
    }

    // L2-081 AC2
    [Fact]
    public async Task A_finished_job_has_already_finished_and_exits_4()
    {
        var (url, token) = await StartAsync(blocking: false);
        var id = await SendAsync(token, url, "Summarise the README");
        await TestNode.Eventually(() => Job(id).Status == JobStatus.Succeeded);

        var run = await TuttiAsync(token, url, "cancel", id.ToString());

        Assert.Equal(4, run.Exit);
        Assert.Equal("The job has already finished", run.Err.Trim());
        Assert.Equal("", run.Out);
    }

    // L2-081 AC3
    [Fact]
    public async Task Another_clients_job_is_no_job_for_this_token_and_exits_4()
    {
        var (url, token) = await StartAsync(blocking: true);
        var (other, _) = await TokenAsync(_node, "Report bot");
        var theirs = await SendAsync(other, url, "Their slow job");

        var run = await TuttiAsync(token, url, "cancel", theirs.ToString());

        Assert.Equal(4, run.Exit);
        Assert.Equal($"No job {theirs} for this token", run.Err.Trim());
        Assert.False(Job(theirs).CancelRequested);
    }

    [Fact]
    public async Task Cancel_needs_one_job_id()
    {
        foreach (var args in new[] { new[] { "cancel" }, new[] { "cancel", "not-an-id" }, new[] { "cancel", Guid.NewGuid().ToString(), Guid.NewGuid().ToString() } })
        {
            var run = await TuttiCliTests.TuttiAsync(args, new Dictionary<string, string> { ["TUTTI_TOKEN"] = "tutti_unused" }, _folder);
            Assert.Equal(2, run.Exit);
        }
    }
}
