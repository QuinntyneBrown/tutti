// Traces to: L2-041 AC2-AC3 (graceful stop, single instance)
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Hosting;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class ServiceLifecycleTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly List<IAsyncDisposable> _owned = [];
    private readonly string _webRoot = Directory.CreateTempSubdirectory("tutti-web-").FullName;

    public async ValueTask DisposeAsync()
    {
        foreach (var owned in Enumerable.Reverse(_owned)) await owned.DisposeAsync();
    }

    /// <summary>A node on a fake clock whose agent runs until <paramref name="exit"/> completes or it is stopped.</summary>
    private async Task<(TestNode Node, Guid Job, FakeAgentRunner Agent)> RunningJobAsync(TaskCompletionSource<int> exit)
    {
        var node = new TestNode().OnNetwork(new SimulatedNetwork(_time, seed: 71), _time, "a").WithSetting("Tutti:Service:StopGrace", "00:00:30");
        _owned.Add(node);
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        agent.Script = async (_, ct) => ([], new AgentRunResult(await exit.Task.WaitAsync(ct), false));
        await node.InstallFakeAgentAsync();
        var response = await (await node.CreateSessionClientAsync()).PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement", ["title"] = "Long run", ["prompt"] = $"Run {Guid.NewGuid()}",
        });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await TestNode.Eventually(() => Job(node, id)?.Status == JobStatus.Running && Job(node, id)?.StartedAt is not null, _time);
        return (node, id, agent);
    }

    private static JobState? Job(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    private static NodeShutdown Shutdown(TestNode node) => node.Services.GetServices<IHostedService>().OfType<NodeShutdown>().Single();

    // L2-041 AC2: a graceful stop waits for the grace period, then stops the agent and requeues the job.
    [Fact]
    public async Task A_graceful_stop_requeues_the_running_job_when_the_grace_period_ends()
    {
        var exit = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (node, id, _) = await RunningJobAsync(exit);

        var stopping = Shutdown(node).StopAsync(CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(29));
        await Task.Delay(100);
        Assert.False(stopping.IsCompleted);
        Assert.Equal(JobStatus.Running, Job(node, id)!.Status);

        _time.Advance(TimeSpan.FromSeconds(2));
        await stopping.WaitAsync(TimeSpan.FromSeconds(5));

        var job = Job(node, id)!;
        Assert.Equal(JobStatus.Queued, job.Status);
        var requeue = node.Services.GetRequiredService<LedgerStore>().EventsFor(id).OfType<JobRequeued>().Single();
        Assert.Equal(NodeShutdown.StoppingReason, requeue.Reason);
        Assert.False(requeue.ConsumesAttempt);
        Assert.Equal(0, job.AttemptCount);
        Assert.Contains(node.Logs.Messages, m => m.Contains("Stopping: waiting up to 30 s for 1 running job"));

        // It claims nothing new while it stops.
        await Task.Delay(300);
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(JobStatus.Queued, Job(node, id)!.Status);
    }

    // L2-041 AC2: a job that finishes inside the grace period completes normally, and the stop does not wait longer.
    [Fact]
    public async Task A_job_that_finishes_inside_the_grace_period_completes()
    {
        var exit = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var (node, id, _) = await RunningJobAsync(exit);

        var stopping = Shutdown(node).StopAsync(CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(5));
        exit.SetResult(0);
        await stopping.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(JobStatus.Succeeded, Job(node, id)!.Status);
        Assert.Empty(node.Services.GetRequiredService<LedgerStore>().EventsFor(id).OfType<JobRequeued>());
    }

    private WebApplication RealHost(string data, int port, ListLoggerProvider logs)
    {
        var app = NodeApp.Build(
            ["--Tutti:Telemetry:Listen=off", "--Tutti:Telemetry:Destination=off",
             $"--Tutti:Web:Port={port}", $"--Tutti:Web:Root={_webRoot}", $"--Tutti:Data:Directory={data}"],
            builder =>
            {
                builder.Logging.AddProvider(logs);
                builder.Services.AddSingleton<INetworkInterfaces, FakeNetworkInterfaces>();
                builder.Services.AddSingleton<ISecretStore, FakeSecretStore>();
            });
        _owned.Add(app);
        return app;
    }

    // L2-041 AC3: a second instance for the same user logs "Tutti is already running" and exits; the first continues.
    [Fact]
    public async Task A_second_instance_for_the_same_user_exits_and_the_first_continues()
    {
        var data = TestNode.NewDataDirectory();
        var first = RealHost(data, Ports.FreeTcpPort(), new ListLoggerProvider());
        Assert.True(await NodeApp.TryStartAsync(first));

        var logs = new ListLoggerProvider();
        var secondPort = Ports.FreeTcpPort();
        var second = RealHost(data, secondPort, logs);
        Assert.Equal(0, await NodeApp.RunAsync(second));
        Assert.Contains(logs.Messages, m => m.Contains("Tutti is already running"));

        using var ok = new TcpClient();
        await ok.ConnectAsync(IPAddress.Loopback, first.Services.GetRequiredService<WebHostOptions>().Port); // the first still serves
        using var none = new TcpClient();
        await Assert.ThrowsAnyAsync<SocketException>(() => none.ConnectAsync(IPAddress.Loopback, secondPort));
    }

    // L2-041 AC2: a stop request ends the process with exit code 0.
    [Fact]
    public async Task A_stop_request_exits_with_code_0()
    {
        var app = RealHost(TestNode.NewDataDirectory(), Ports.FreeTcpPort(), new ListLoggerProvider());
        var run = NodeApp.RunAsync(app);
        await TestNode.Eventually(() => app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStarted.IsCancellationRequested);

        app.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();

        Assert.Equal(0, await run.WaitAsync(TimeSpan.FromSeconds(10)));
    }
}
