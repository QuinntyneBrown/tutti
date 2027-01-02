// Traces to: L2-353
using System.Diagnostics;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Node.Workspaces;

namespace Tutti.Integration;

/// <summary>Leftover processes and locked folders with real processes (L2-353).</summary>
public class LeftoverProcessTests
{
    /// <summary>Starts a process that outlives its parent, prints its ID and exits with 3. "inherit" keeps the output open.</summary>
    private static string Leaves(string stdio) => $$"""
        const child = require('child_process').spawn(process.execPath, ['-e', 'setTimeout(() => {}, 60000)'],
          { detached: true, stdio: ['ignore', '{{stdio}}', '{{stdio}}'] });
        console.log(child.pid);
        child.unref();
        setTimeout(() => process.exit(3), 300);
        """;

    private static async Task<(ProcessResult Result, int Left)> RunAsync(Guid? scope, string stdio, string? folder = null)
    {
        var left = 0;
        var result = await GitFixture.Runner.RunAsync(new ProcessSpec("node", ["-e", Leaves(stdio)], folder, TimeSpan.FromSeconds(30)) { Scope = scope },
            line => { left = int.Parse(line); return ValueTask.CompletedTask; }, default);
        return (result, left);
    }

    private static bool Runs(int id)
    {
        try { using var process = Process.GetProcessById(id); return !process.HasExited; }
        catch (ArgumentException) { return false; }
    }

    private static void Kill(int id)
    {
        try { using var process = Process.GetProcessById(id); process.Kill(); } catch (ArgumentException) { }
    }

    // AC1, AC2
    [IntegrationTheory]
    [InlineData("ignore")]
    [InlineData("inherit")]
    public async Task A_process_that_outlives_the_agent_is_stopped_and_the_result_is_kept(string stdio)
    {
        var (_, other) = await RunAsync(null, "ignore"); // not an attempt's
        try
        {
            var clock = Stopwatch.StartNew();
            var (result, left) = await RunAsync(Guid.NewGuid(), stdio);
            Assert.Equal((3, false), (result.ExitCode, result.TimedOut));
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15));
            Assert.NotEqual(0, left);
            Assert.False(Runs(left));
            Assert.True(Runs(other));
        }
        finally { Kill(other); }
    }

    // AC3
    [IntegrationFact]
    public async Task Leftovers_of_a_crashed_node_are_found_by_their_job()
    {
        if (OperatingSystem.IsWindows()) return; // they end with the node
        var id = Guid.NewGuid();
        var info = new ProcessStartInfo("node") { ArgumentList = { "-e", "setTimeout(() => {}, 60000)" } };
        info.Environment[Tutti.Node.Adapters.ProcessScope.VariableFor(id)] = "1";
        using var left = Process.Start(info)!;
        try
        {
            await Task.Delay(300);
            await ((IProcessRunner)GitFixture.Runner).StopLeftoversAsync(Guid.NewGuid());
            Assert.False(left.HasExited);
            await ((IProcessRunner)GitFixture.Runner).StopLeftoversAsync(id);
            Assert.True(left.WaitForExit(5000));
        }
        finally { if (!left.HasExited) left.Kill(); }
    }

    // AC4: a program outside the job has a file open
    [IntegrationFact]
    public async Task A_folder_that_another_program_locks_gives_a_fresh_clone()
    {
        if (!OperatingSystem.IsWindows()) return; // elsewhere an open file doesn't stop a move
        var self = Guid.NewGuid();
        var workspaces = new JobWorkspaces(new WorkspaceProvider(new AppDataPaths(Directory.CreateTempSubdirectory("tutti-data-").FullName)), GitFixture.Runner);
        var job = new JobState
        {
            JobId = Guid.NewGuid(),
            Draft = new JobDraft { Title = "t", Prompt = "p", Repository = new JobRepository(new Uri((await GitFixture.CreateAsync()).Bare).AbsoluteUri, "main") },
        };
        var first = await workspaces.PrepareAsync(job, default, self);
        var file = Path.Combine(first.Path!, "new.txt");
        File.WriteAllText(file, "half done");
        PreparedWorkspace second;
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            second = await workspaces.PrepareAsync(job with { AttemptCount = 1, PreviousRun = new(self, "agent-error") }, default, self);

        Assert.True(second.Succeeded, second.Error);
        Assert.Null(second.Kept);
        Assert.Equal(first.Path + ".copy-1", second.Path);
        Assert.Equal("main", File.ReadAllText(Path.Combine(second.Path!, "README.md")));
        Assert.Equal("half done", File.ReadAllText(file));

        // Released: the next attempt goes on in the newest folder.
        var third = await workspaces.PrepareAsync(job with { AttemptCount = 2, PreviousRun = new(self, "agent-error") }, default, self);
        Assert.Equal(second.Path, third.Path);
        Assert.NotNull(third.Kept);
    }

    // AC1, AC4 together: the leftover itself was the lock
    [IntegrationFact]
    public async Task A_folder_is_free_once_the_leftover_that_worked_in_it_is_stopped()
    {
        var provider = new WorkspaceProvider(new AppDataPaths(Directory.CreateTempSubdirectory("tutti-data-").FullName));
        var id = Guid.NewGuid();
        var path = await provider.CreateAsync(id, default);
        await RunAsync(id, "ignore", path);
        Assert.Equal(path, await provider.CreateAsync(id, default));
    }
}
