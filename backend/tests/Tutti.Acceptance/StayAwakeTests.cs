// Traces to: L2-280
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Adapters;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class StayAwakeTests
{
    private static FakePower Power(WorkingNode node) => node.Node.Services.GetRequiredService<FakePower>();

    /// <summary>An agent that works until the test lets it finish.</summary>
    private static TaskCompletionSource Block(WorkingNode node)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        node.Agent.Script = async (request, ct) =>
        {
            await done.Task.WaitAsync(ct);
            File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, "TUTTI_OK\ndone");
            return (["done"], new AgentRunResult(0, false));
        };
        return done;
    }

    // AC1, AC3: held while a job runs, shown on the node, released within a minute of the end.
    [Fact]
    public async Task Sleep_is_held_while_a_job_runs_and_released_within_a_minute()
    {
        await using var node = await StartAsync();
        var done = Block(node);
        Assert.False(Power(node).Held);
        var run = await node.RunAsync(Card(1));
        await node.EventuallyAsync(() => Power(node).Held);
        var awake = (await node.GetAsync("/api/node"))["awake"]!;
        Assert.True(awake["held"]!.GetValue<bool>());
        Assert.Equal(1, awake["jobs"]!.GetValue<int>());

        done.SetResult();
        await node.UntilAsync(run, "Succeeded", TimeSpan.FromMilliseconds(10));
        var ended = node.Time.GetUtcNow();
        await node.EventuallyAsync(() => !Power(node).Held, TimeSpan.FromSeconds(1));
        Assert.True(node.Time.GetUtcNow() - ended < TimeSpan.FromMinutes(1));
    }

    // AC1: this computer takes no jobs, but the run it started still needs it.
    [Fact]
    public async Task Sleep_is_held_while_a_workflow_from_here_has_work_and_not_while_it_waits_for_a_person()
    {
        await using var node = await StartAsync(accepting: false);
        var pause = Card(2, 1);
        pause["kind"] = "pause";
        var run = await node.RunAsync(Card(1), pause);
        await node.EventuallyAsync(() => Power(node).Held);
        Assert.Equal(1, (await node.GetAsync("/api/node"))["awake"]!["workflows"]!.GetValue<int>());

        await node.SetAsync(new { accepting = true });
        await node.UntilAsync(run, "Paused");
        await node.EventuallyAsync(() => !Power(node).Held);
    }

    // AC3: the switch and the battery threshold.
    [Fact]
    public async Task The_switch_and_a_low_battery_let_the_computer_sleep()
    {
        await using var node = await StartAsync();
        Block(node);
        await node.RunAsync(Card(1));
        await node.EventuallyAsync(() => Power(node).Held);

        Power(node).Reading = new(OnBattery: true, Charge: 31);
        await node.EventuallyAsync(() => Power(node).Held);
        Power(node).Reading = new(OnBattery: true, Charge: 30);
        await node.EventuallyAsync(() => !Power(node).Held);
        await node.EventuallyAsync(async () => (await node.GetAsync("/api/node"))["awake"]!["reason"]?.GetValue<string>() == "battery");
        await node.SetAsync(new { stayAwakeAbove = 20 });
        await node.EventuallyAsync(() => Power(node).Held);

        await node.SetAsync(new { stayAwake = false });
        await node.EventuallyAsync(() => !Power(node).Held);
        var settings = await node.GetAsync("/api/node/settings");
        Assert.False(settings["stayAwake"]!.GetValue<bool>());
        Assert.Equal(20, settings["stayAwakeAbove"]!.GetValue<int>());
    }

    // AC4: a lid was closed; the job and the score show how long.
    [Fact]
    public async Task A_gap_is_recorded_on_the_running_job_and_in_the_score()
    {
        await using var node = await StartAsync();
        var done = Block(node);
        var run = await node.RunAsync(Card(1));
        await node.EventuallyAsync(() => Power(node).Held);
        var job = (await node.JobAsync(run, 1)).JobId;

        node.Time.Advance(TimeSpan.FromMinutes(42));
        await node.EventuallyAsync(() => node.Ledger.GetJob(job)!.SleptMs > 0, TimeSpan.FromMilliseconds(10));
        Assert.InRange(node.Ledger.GetJob(job)!.SleptMs, 42 * 60_000, 43 * 60_000);
        done.SetResult();
        await node.UntilAsync(run, "Succeeded");
        Assert.InRange((await node.GetAsync($"/api/workflows/{run}/score"))["sleptMs"]!.GetValue<long>(), 42 * 60_000, 43 * 60_000);
        Assert.InRange((await node.GetAsync("/api/workflows/score?days=7"))["sleptMs"]!.GetValue<long>(), 42 * 60_000, 43 * 60_000);
    }

    // AC2, AC5: only idle sleep is blocked, and the helper ends with the node.
    [Fact]
    public void The_helpers_block_idle_sleep_only_and_watch_the_node()
    {
        var (mac, macArguments) = SystemSleepBlocker.Helper(mac: true, 42);
        Assert.Equal("caffeinate -i -w 42", $"{mac} {string.Join(' ', macArguments)}");
        var (linux, linuxArguments) = SystemSleepBlocker.Helper(mac: false, 42);
        Assert.Equal("systemd-inhibit", linux);
        Assert.Contains("--what=idle", linuxArguments);
        Assert.Contains("--pid=42", linuxArguments);
    }

    [Theory]
    [InlineData("Now drawing from 'Battery Power'\n -InternalBattery-0 (id=1)\t64%; discharging; 3:12 remaining", true, 64)]
    [InlineData("Now drawing from 'AC Power'\n -InternalBattery-0 (id=1)\t100%; charged; 0:00 remaining", false, 100)]
    [InlineData("Now drawing from 'AC Power'\n", false, null)]
    public void The_mac_battery_is_read(string text, bool battery, int? charge) =>
        Assert.Equal(new PowerReading(battery, charge), SystemPowerSource.ParsePmset(text));

    [Fact]
    public void The_linux_battery_is_read()
    {
        var root = Directory.CreateTempSubdirectory("tutti-power-").FullName;
        void Supply(string name, params (string, string)[] files)
        {
            Directory.CreateDirectory(Path.Combine(root, name));
            foreach (var (file, text) in files) File.WriteAllText(Path.Combine(root, name, file), text + "\n");
        }
        Assert.Equal(default, SystemPowerSource.ReadLinux(Path.Combine(root, "none")));
        Supply("AC", ("type", "Mains"), ("online", "0"));
        Supply("BAT0", ("type", "Battery"), ("capacity", "58"), ("status", "Discharging"));
        Supply("mouse", ("type", "Battery"), ("scope", "Device"), ("capacity", "3"), ("status", "Discharging"));
        Assert.Equal(new PowerReading(true, 58), SystemPowerSource.ReadLinux(root));
        Supply("AC", ("type", "Mains"), ("online", "1"));
        Assert.Equal(new PowerReading(false, 58), SystemPowerSource.ReadLinux(root));
    }
}
