// Traces to: L2-243
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Node.Telemetry;
using Tutti.Node.Worker;
using Tutti.Testing;

public sealed class NodeCommandTests
{
    [Fact]
    public async Task SupervisorRemainsReachableAndUsesOnlyProvisionedNetworks()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var secret = RandomNumberGenerator.GetBytes(32);
        var networkId = FactoryService.DeriveId(secret);
        var variable = $"TEST_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(variable, Convert.ToBase64String(key));
        Environment.SetEnvironmentVariable(variable + "_NET", JoinCode.Encode("Studio", secret));
        try
        {
            const string config = "Tutti:Telemetry:";
            await using var host = new TestNode().WithSetting(config + "Listen", "127.0.0.1:0")
                .WithSetting(config + "Operators:ops:KeyVariable", variable)
                .WithSetting(config + "Networks:" + networkId, variable + "_NET");
            string[] grants = ["StopNode", "StartNode", "Connect", "Disconnect", "ProbeAgents"];
            for (int i = 0; i < grants.Length; i++) host.WithSetting(config + "Operators:ops:Commands:" + i, grants[i]);
            using var station = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var endpoint = await host.Services.GetRequiredService<TelemetryLink>().Bound.WaitAsync(limit.Token);
            var target = host.Services.GetRequiredService<LocalLedger>().NodeId;
            var ms = host.Services.GetRequiredService<TimeProvider>().GetUtcNow().ToUnixTimeMilliseconds();
            async Task Send(string command, object parameters, string status = "Completed")
            {
                var id = Guid.NewGuid();
                var input = $"tutti-command-v1\n{target}\n0\n{ms}\nops\n{id}\n{command}\n{JsonSerializer.Serialize(parameters)}";
                var mac = Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(input)));
                var body = JsonSerializer.SerializeToElement(new { @operator = "ops", id, command, parameters, mac });
                await station.SendAsync(new SpacePacket(100, 0, ms, target, body).Encode(), endpoint);
                foreach (var expected in status == "Invalid" ? new[] { status } : ["Accepted", status])
                {
                    var packet = SpacePacket.Decode((await station.ReceiveAsync(limit.Token)).Buffer, 1452)!;
                    Assert.Equal(id, packet.Body.GetProperty("id").GetGuid());
                    Assert.Equal(expected, packet.Body.GetProperty("status").GetString());
                }
            }
            var worker = host.Services.GetRequiredService<JobWorker>();
            await Send("StopNode", new { extra = true }, "Invalid");
            Assert.False(worker.Stopped);
            await Send("StopNode", new { });
            Assert.True(worker.Stopped);
            await Send("ProbeAgents", new { });
            await Send("Connect", new { networkId });
            var factory = host.Services.GetRequiredService<CurrentFactory>();
            Assert.Equal(networkId, factory.Membership!.FactoryId);
            await Send("Disconnect", new { networkId = Guid.NewGuid(), mode = "Cancel" }, "Failed");
            Assert.NotNull(factory.Membership);
            await Send("Disconnect", new { networkId, mode = "Requeue" });
            Assert.Null(factory.Membership);
            await Send("StartNode", new { });
            Assert.False(worker.Stopped);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
            Environment.SetEnvironmentVariable(variable + "_NET", null);
        }
    }

    [Fact]
    public async Task LocalJobControlsRejectForeignJobsAndStopReturnsWorkToQueue()
    {
        await using var host = new TestNode();
        await host.InstallFakeAgentAsync();
        var commands = host.Services.GetRequiredService<ICommandHandler>();
        var store = host.Services.GetRequiredService<LedgerStore>();
        Task Run(string name, object args) => commands.ExecuteAsync(name, JsonSerializer.SerializeToElement(args), default);
        await Run("UpdateSettings", new { settings = new { accepting = false } });
        var foreign = Guid.NewGuid();
        store.Append(new JobCreated
        {
            JobId = foreign, Origin = Guid.NewGuid(), Sequence = 1, Timestamp = 10,
            Draft = new JobDraft { Title = "foreign", Prompt = "foreign", Kind = JobKind.Implement }
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run("CancelJob", new { jobId = foreign }));
        Assert.Equal(JobStatus.Queued, store.GetJob(foreign)!.Status);
        await Run("SubmitJob", new { draft = new { title = "local", prompt = "local", kind = "implement" } });
        var queued = host.Services.GetRequiredService<JobQueries>().List(new JobQuery("queued"));
        var jobId = Assert.Single(queued.Items, item => item.JobId != foreign).JobId;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run("PickUpJob", new { jobId }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run("RetryCallback", new { jobId }));
        host.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return ([], new AgentRunResult(0, false));
        };
        await Run("UpdateSettings", new { settings = new { accepting = true } });
        var worker = host.Services.GetRequiredService<JobWorker>();
        await TestNode.Eventually(() => worker.RunningCount == 1);
        var running = Assert.Single(worker.RunningJobIds);
        await Run("StopNode", new { });
        Assert.Equal(0, worker.RunningCount);
        Assert.Equal(JobStatus.Queued, store.GetJob(running)!.Status);
        Assert.Equal(0, store.GetJob(running)!.AttemptCount);
    }

    [Fact]
    public async Task PickupWaitsForTheClaimButNotTheAgent()
    {
        await using var host = new TestNode();
        await host.InstallFakeAgentAsync();
        var services = host.Services;
        var commands = services.GetRequiredService<ICommandHandler>();
        var worker = services.GetRequiredService<JobWorker>();
        var store = services.GetRequiredService<LedgerStore>();
        var clock = services.GetRequiredService<FakeTimeProvider>();
        var endpoint = new IPEndPoint(IPAddress.Loopback, 47701);
        services.GetRequiredService<PeerTable>().Seen(Guid.NewGuid(), endpoint,
            new Announce("peer", 1, endpoint, [], 1, 0, false, [], []));
        services.GetRequiredService<FakeAgentRunner>().Script = async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return ([], new AgentRunResult(0, false));
        };
        Task Run(string name, object args) => commands.ExecuteAsync(name, JsonSerializer.SerializeToElement(args), default);
        await Run("StopNode", new { });
        var submission = services.GetRequiredService<JobSubmission>();
        var draft = new JobDraft { Title = "test", Prompt = "test", Kind = JobKind.Implement };
        var jobId = submission.Submit(draft).JobId;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run("PickUpJob", new { jobId }));
        var other = submission.Submit(draft with { Prompt = "other", RequiredCapabilities = ["label:missing"] }).JobId;
        await Run("StartNode", new { });
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run("PickUpJob", new { jobId = other }));
        var claim = Run("PickUpJob", new { jobId });
        Assert.False(claim.IsCompleted);
        await TestNode.Eventually(() => claim.IsCompleted, clock);
        await claim;
        Assert.Equal(JobStatus.Running, store.GetJob(jobId)!.Status);
        Assert.Equal(1, worker.RunningCount);
        await Run("CancelJob", new { jobId });
        await TestNode.Eventually(() => store.GetJob(jobId)!.Status == JobStatus.Cancelled, clock);
        await Run("RetryJob", new { jobId });
        Assert.False(commands.Valid("CancelJob", JsonElement.Parse("{\"jobId\":0}")));
    }
}
