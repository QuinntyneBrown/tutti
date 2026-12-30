// Traces to: L2-279
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class UpdateDrainTests
{
    private static string Folder(WorkingNode node) =>
        Path.Combine(node.Node.Services.GetRequiredService<IAppDataPaths>().DataDirectory, "update");

    private static string? Read(WorkingNode node, string name) =>
        File.Exists(Path.Combine(Folder(node), name)) ? File.ReadAllText(Path.Combine(Folder(node), name)).Trim() : null;

    /// <summary>What the installer does every few seconds while it waits.</summary>
    private static void Ask(WorkingNode node, string text)
    {
        var file = Path.Combine(Folder(node), "request");
        File.WriteAllText(file, text + "\n");
        File.SetLastWriteTimeUtc(file, node.Time.GetUtcNow().UtcDateTime);
    }

    private static int FreeSlots(WorkingNode node) =>
        node.Node.Services.GetRequiredService<LocalAnnouncement>().Build(new(System.Net.IPAddress.Loopback, 1)).FreeSlots;

    // AC1, AC2, AC5: the running job finishes, nothing new starts here, and peers see no free slot.
    [Fact]
    public async Task A_waiting_update_lets_the_running_job_finish_and_starts_no_other()
    {
        await using var node = await StartAsync();
        await node.EventuallyAsync(() => Read(node, "node") == Environment.ProcessId.ToString());
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        node.Agent.Script = async (request, ct) =>
        {
            await done.Task.WaitAsync(ct);
            File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, "TUTTI_OK\ndone");
            return (["done"], new AgentRunResult(0, false));
        };
        var run = await node.RunAsync(Card(1), Card(2, 1));
        await node.EventuallyAsync(async () => (await node.JobAsync(run, 1)).Status == JobStatus.Running);

        Ask(node, "drain 9.9.9");
        await node.EventuallyAsync(() => Read(node, "status") == "9.9.9 1");
        var update = (await node.GetAsync("/api/node"))["update"]!;
        Assert.Equal("9.9.9", update["version"]!.GetValue<string>());
        Assert.Equal("Job 1", update["jobs"]!.AsArray().Single()!["title"]!.GetValue<string>());
        Assert.Equal(0, FreeSlots(node));

        done.SetResult();
        await node.EventuallyAsync(() => { Ask(node, "drain 9.9.9"); return Read(node, "status") == "9.9.9 0"; });
        Assert.Equal(JobStatus.Succeeded, (await node.JobAsync(run, 1)).Status);
        for (var i = 0; i < 10; i++)
        {
            Ask(node, "drain 9.9.9");
            node.Time.Advance(TimeSpan.FromSeconds(5));
            await Task.Delay(15);
        }
        Assert.Equal(JobStatus.Queued, (await node.JobAsync(run, 2)).Status);

        var queued = await node.JobAsync(run, 2);
        Assert.Equal("update-waiting", (await node.GetAsync($"/api/jobs/{queued.JobId}"))["waiting"]!["reason"]!.GetValue<string>());
        var local = (await node.GetAsync("/api/diagnostics"))["computers"]![0]!;
        Assert.Equal(0, local["free"]!.GetValue<int>());
        Assert.Equal("update-waiting", local["reason"]!.GetValue<string>());

        var ready = new Tutti.Node.Scheduling.Candidate(true, 1, ["agent:codex"]);
        Assert.Null(Tutti.Node.Scheduling.Waiting.For(queued.Draft,
            [ready with { FreeSlots = 0, Updating = true }, ready], null));

        // AC4: the installer gave up for now, or died; either way work goes on.
        Ask(node, $"later 9.9.9 {node.Time.GetUtcNow().AddMinutes(30).ToUnixTimeSeconds()}");
        await node.UntilAsync(run, "Succeeded");
        Assert.NotNull((await node.GetAsync("/api/node"))["update"]!["retryAt"]);
    }

    [Fact]
    public async Task A_request_its_installer_left_behind_is_ignored_after_a_minute()
    {
        await using var node = await StartAsync();
        await node.EventuallyAsync(() => Read(node, "node") is not null);
        Ask(node, "drain 9.9.9");
        await node.EventuallyAsync(() => Read(node, "status") == "9.9.9 0", TimeSpan.FromSeconds(1));
        var run = await node.RunAsync(Card(1));
        await node.UntilAsync(run, "Succeeded", TimeSpan.FromSeconds(2));
        Assert.Null((await node.GetAsync("/api/node"))["update"]);
    }

    // AC5: Update now in the app.
    [Fact]
    public async Task Update_now_asks_the_installer_to_stop_waiting()
    {
        await using var node = await StartAsync();
        await node.PostAsync("/api/node/update/now");
        Assert.Null(Read(node, "now"));
        Ask(node, "drain 9.9.9");
        await node.EventuallyAsync(async () => (await node.GetAsync("/api/node"))["update"] is not null);
        await node.PostAsync("/api/node/update/now");
        Assert.NotNull(Read(node, "now"));
    }
}
