// Traces to: L2-030, L2-010
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class JobWorkerTests
{
    private static JsonObject Draft(string title = "Fix the bug", string priority = "normal") => new()
    {
        ["kind"] = "implement",
        ["title"] = title,
        ["prompt"] = $"Fix the bug {Guid.NewGuid()}",
        ["priority"] = priority,
    };

    private static async Task<Guid> Submit(TestNode node, JsonObject draft)
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", draft);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static JobState Job(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private static async Task<JobState> Finished(TestNode node, Guid id)
    {
        await TestNode.Eventually(() => Job(node, id).Status.IsTerminal());
        return Job(node, id);
    }

    // L2-030 AC1 and L2-010 AC3: with no mesh, a submitted job runs on this node and succeeds.
    [Fact]
    public async Task Successful_run()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();

        var id = await Submit(node, Draft());
        var job = await Finished(node, id);

        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.Equal("done", job.Result?.Summary);
        Assert.Equal(0, job.Result?.ExitCode);
        Assert.NotNull(job.StartedAt);
        Assert.NotNull(job.CompletedAt);
        Assert.Equal(node.Services.GetRequiredService<Tutti.Node.Ledger.LocalLedger>().NodeId, job.Node);

        var run = Assert.Single(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
        Assert.EndsWith(id.ToString("N"), run.WorkingDirectory);
        var prompt = run.Arguments[run.Arguments.ToList().IndexOf("-p") + 1];
        Assert.Contains(id.ToString(), prompt);
        Assert.Contains(run.WorkingDirectory, prompt);
        Assert.Contains("summary", prompt, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(Job(node, id).Draft.Prompt, prompt);
    }

    // L2-030 AC2: a non-zero exit fails the job with the exit code and the last 4000 characters of output.
    [Fact]
    public async Task Failing_run_keeps_exit_code_and_tail_of_output()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var output = Enumerable.Range(0, 500).Select(i => $"line {i:000}").ToArray();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
            Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((output, new AgentRunResult(2, false)));

        var job = await Finished(node, await Submit(node, Draft()));

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal(2, job.Result?.ExitCode);
        Assert.Equal(4000, job.Result!.Summary!.Length);
        Assert.EndsWith("line 499", job.Result.Summary);
        var log = await node.CreateClient().GetStringAsync($"/api/jobs/{job.JobId}/output");
        Assert.StartsWith("line 000", log);
    }

    // L2-030 AC3: a timed-out run fails with "Timed out after <N> s".
    [Fact]
    public async Task Timed_out_run()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
            Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["working"], new AgentRunResult(-1, true)));

        var job = await Finished(node, await Submit(node, Draft()));

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal("Timed out after 1800 s", job.Result?.Summary);
        Assert.Equal(TimeSpan.FromSeconds(1800), node.Services.GetRequiredService<FakeAgentRunner>().Runs.Single().Timeout);
    }

    // L2-030 AC4: an exception fails the job, is logged, and the worker keeps running jobs.
    [Fact]
    public async Task Runner_exception_does_not_stop_the_worker()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var calls = 0;
        runner.Script = (_, _) => Interlocked.Increment(ref calls) == 1
            ? throw new InvalidOperationException("boom")
            : Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["done"], new AgentRunResult(0, false)));

        var first = await Finished(node, await Submit(node, Draft("first")));
        var second = await Finished(node, await Submit(node, Draft("second")));

        Assert.Equal(JobStatus.Failed, first.Status);
        Assert.Contains("boom", first.Result?.Summary);
        Assert.Contains(node.Logs.Messages, m => m.StartsWith("Error:") && m.Contains(first.JobId.ToString()));
        Assert.Equal(JobStatus.Succeeded, second.Status);
    }

    // L2-029 AC2: a failed checkout fails the job and the agent is never started.
    [Fact]
    public async Task Failed_checkout_never_starts_the_agent()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            Task.FromResult(spec.FileName == "git" ? FakeProcessRunner.Exit(128, "fatal: repository not found") : FakeProcessRunner.Exit(0, "1.0"));
        var draft = Draft();
        draft["repository"] = new JsonObject { ["url"] = "https://github.com/example/missing.git" };

        var job = await Finished(node, await Submit(node, draft));

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal("Repository checkout failed: fatal: repository not found", job.Result?.Summary);
        Assert.Null(job.StartedAt);
        Assert.Empty(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
    }

    [Fact]
    public async Task One_slot_runs_highest_priority_then_oldest()
    {
        await using var node = new TestNode();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var release = new TaskCompletionSource();
        var order = new List<string>();
        runner.Script = async (request, _) =>
        {
            lock (order) order.Add(request.Arguments[1][^36..]);
            await release.Task;
            return (["done"], new AgentRunResult(0, false));
        };
        var low = await Submit(node, Draft("low", "low"));
        var normal = await Submit(node, Draft("normal"));
        var high = await Submit(node, Draft("high", "high"));
        await node.InstallFakeAgentAsync(); // jobs are all queued before the worker can run any

        await TestNode.Eventually(() => order.Count == 1);
        Assert.Equal(1, new[] { low, normal, high }.Count(id => Job(node, id).Status == JobStatus.Running));
        release.SetResult();
        await Finished(node, low);

        Assert.Equal(3, order.Count);
        Assert.Equal(new[] { high, normal, low }.Select(id => Job(node, id).Draft.Prompt[^36..]), order);
    }

    [Fact]
    public async Task No_installed_agent_leaves_jobs_queued()
    {
        await using var node = new TestNode();

        var id = await Submit(node, Draft());
        await Task.Delay(200);

        Assert.Equal(JobStatus.Queued, Job(node, id).Status);
    }
}
