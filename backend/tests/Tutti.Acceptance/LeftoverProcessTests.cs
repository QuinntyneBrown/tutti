// Traces to: L2-353, L2-029, L2-274
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Node.Worker;
using Tutti.Node.Workspaces;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>An attempt leaves nothing running, and a locked folder doesn't stop the next one (L2-353).</summary>
public sealed class LeftoverProcessTests
{
    private static readonly Guid Self = Guid.NewGuid();
    private readonly HashSet<string> _locked = [];

    /// <summary>The real provider, where a folder in <see cref="_locked"/> can't be moved, as Windows refuses it.</summary>
    private WorkspaceProvider Provider() => new(new AppDataPaths(TestNode.NewDataDirectory()))
    {
        LockWait = TimeSpan.Zero,
        Move = (from, to) =>
        {
            if (_locked.Contains(from)) throw new IOException("The process cannot access the file because it is being used by another process.");
            Directory.Move(from, to);
        },
    };

    private static JobState Job() => new() { JobId = Guid.NewGuid(), Draft = new JobDraft { Title = "t", Prompt = "p" } };

    private static JobState Again(JobState job) => job with { AttemptCount = job.AttemptCount + 1, PreviousRun = new(Self, "agent-error") };

    // AC4, L2-029 AC6
    [Fact]
    public async Task A_locked_folder_stays_intact_and_the_attempt_gets_a_fresh_copy()
    {
        var provider = Provider();
        var id = Guid.NewGuid();
        var first = await provider.CreateAsync(id, default);
        File.WriteAllText(Path.Combine(first, "work.txt"), "half done");
        _locked.Add(first);

        var second = await provider.CreateAsync(id, default);

        Assert.Equal(first + ".copy-1", second);
        Assert.Empty(Directory.EnumerateFileSystemEntries(second));
        Assert.Equal("half done", File.ReadAllText(Path.Combine(first, "work.txt")));
        Assert.Equal(second, provider.Find(id));

        // Locked again: each attempt still gets a folder of its own.
        _locked.Add(second);
        var third = await provider.CreateAsync(id, default);
        Assert.Equal((first + ".copy-2", third), (third, provider.Find(id)));

        // Free again: everything is set aside and the usual folder is back in use.
        _locked.Clear();
        Assert.Equal(first, await provider.CreateAsync(id, default));
        Assert.Equal(first, provider.Find(id));
        Assert.Equal(3, Directory.GetDirectories(provider.Root, "*.attempt-*").Length);
    }

    // AC5
    [Fact]
    public async Task Clean_up_deletes_every_copy_and_what_is_beside_it()
    {
        var provider = Provider();
        var id = Guid.NewGuid();
        var other = await provider.CreateAsync(Guid.NewGuid(), default);
        var first = await provider.CreateAsync(id, default);
        _locked.Add(first);
        var copy = await provider.CreateAsync(id, default);
        JobWorkspaces.WriteRecord(copy, new CheckoutRecord(null, null, null, null));
        Directory.CreateDirectory(copy + ".inputs");
        Assert.Single(await provider.ListAsync(default), x => x == id);

        await provider.DeleteAsync(id, default);

        Assert.Equal([other], Directory.GetFileSystemEntries(provider.Root));
    }

    // AC4, AC5, L2-274 AC4
    [Fact]
    public async Task The_next_attempt_leaves_a_locked_checkout_and_goes_on_in_the_newest_free_one()
    {
        var provider = Provider();
        var workspaces = new JobWorkspaces(provider, new FakeProcessRunner());
        var job = Job();
        var first = await workspaces.PrepareAsync(job, default, Self);
        Assert.NotNull((await workspaces.PrepareAsync(job = Again(job), default, Self)).Kept);
        _locked.Add(first.Path!);

        var second = await workspaces.PrepareAsync(job = Again(job), default, Self);

        Assert.True(second.Succeeded, second.Error);
        Assert.Null(second.Kept);
        Assert.NotEqual(first.Path, second.Path);
        var third = await workspaces.PrepareAsync(Again(job), default, Self);
        Assert.NotNull(third.Kept);
        Assert.Equal(second.Path, third.Path);
    }

    // AC3
    [Fact]
    public async Task What_the_last_attempt_left_running_is_stopped_before_its_folder_is_used()
    {
        var runner = new FakeProcessRunner();
        var workspaces = new JobWorkspaces(Provider(), runner);
        var job = Job();
        await workspaces.PrepareAsync(job, default, Self);
        Assert.Empty(runner.Stopped);
        await workspaces.PrepareAsync(Again(job), default, Self);
        Assert.Equal([job.JobId], runner.Stopped);
    }

    // AC1: the agent and its evaluator belong to the job's scope
    [Fact]
    public async Task Every_agent_run_of_a_job_carries_the_job_as_its_scope()
    {
        await using var node = await StartAsync();
        var response = await node.Client.PostAsJsonAsync("/api/jobs", new { title = "Check", prompt = "Check the export." });
        var id = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, TimeSpan.FromSeconds(10));
        Assert.NotEmpty(node.Agent.Runs);
        Assert.All(node.Agent.Runs, run => Assert.Equal(id, run.Scope));
    }

    [Fact]
    public async Task The_runner_passes_the_scope_on_and_keeps_build_servers_out_of_other_jobs()
    {
        var processes = new FakeProcessRunner();
        var id = Guid.NewGuid();
        await new AgentRunner(processes).RunAsync(new AgentRunRequest("agent", [], Path.GetTempPath(), null) { Scope = id }, _ => ValueTask.CompletedTask, default);
        var spec = Assert.Single(processes.Runs);
        Assert.Equal(id, spec.Scope);
        Assert.Equal("1", spec.Environment!["MSBUILDDISABLENODEREUSE"]);
    }
}
