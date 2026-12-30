// Traces to: L2-240
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Telemetry;
using Tutti.Node.Worker;

namespace Tutti.Acceptance;

public class TelemetryWorkTests
{
    // L2-240 AC4. Queue time includes prerequisites for legacy consumers only.
    private static async Task CheckFanInAndRetryTiming()
    {
        await using var node = new TestNode();
        await node.Services.GetRequiredService<JobWorker>().StopAsync(CancellationToken.None);
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var source = node.Services.GetRequiredService<WorkSource>();
        var parents = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var id = Guid.NewGuid();
        foreach (var parent in parents)
            ledger.Record(new JobCreated { JobId = parent, Draft = new JobDraft { Title = "Parent", Prompt = "Test" } });
        ledger.Record(new JobCreated { JobId = id, Draft = new JobDraft { Title = "Child", Prompt = "Test", DependsOn = parents } });
        foreach (var parent in parents)
        {
            ledger.Record(new JobClaimed { JobId = parent, Node = ledger.NodeId });
            clock.Advance(TimeSpan.FromSeconds(5));
            ledger.Record(new JobCompleted { JobId = parent, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded });
        }
        JsonElement Start()
        {
            clock.Advance(TimeSpan.FromSeconds(2));
            ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
            clock.Advance(TimeSpan.FromSeconds(3));
            ledger.Record(new JobStarted { JobId = id, Node = ledger.NodeId });
            return JsonSerializer.SerializeToElement(source.Capture()[18].Data, JsonSerializerOptions.Web);
        }
        var first = Start();
        Assert.Equal(10000, first.GetProperty("dependencyWaitMs").GetInt64());
        Assert.Equal(2000, first.GetProperty("dispatchDelayMs").GetInt64());
        Assert.Equal(12000, first.GetProperty("queueDelayMs").GetInt64());
        Assert.Equal(3000, first.GetProperty("preparationMs").GetInt64());
        ledger.Record(new JobRequeued { JobId = id, Node = ledger.NodeId, NotBefore = clock.GetUtcNow().AddSeconds(20) });
        clock.Advance(TimeSpan.FromSeconds(20));
        var retry = Start();
        Assert.Equal(2000, retry.GetProperty("dispatchDelayMs").GetInt64());
        Assert.Equal(25000, retry.GetProperty("recoveryMs").GetInt64());
    }

    [Fact]
    public async Task WorkSourceReportsActiveJobTimingAndPreservesLastResultWhileIdle()
    {
        await CheckFanInAndRetryTiming();
        await using var node = new TestNode();
        // The test owns the attempt lifecycle. Finish startup recovery before
        // injecting claims that would otherwise look like interrupted work.
        await node.Services.GetRequiredService<JobWorker>().StopAsync(CancellationToken.None);
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var clock = node.Services.GetRequiredService<FakeTimeProvider>();
        var source = node.Services.GetRequiredService<WorkSource>();

        JsonElement Read(IReadOnlyDictionary<int, Sample> snap, int apid) =>
            JsonSerializer.SerializeToElement(snap[apid].Data, JsonSerializerOptions.Web);

        // 1. Submit a job and advance clock so queue delay > 0
        var jobId = Guid.NewGuid();
        var draft = new JobDraft
        {
            Title = "Build release",
            Prompt = "Compile and verify",
            Repository = new JobRepository("https://github.com/org/repo.git", "main"),
        };
        ledger.Record(new JobCreated { JobId = jobId, Draft = draft });
        clock.Advance(TimeSpan.FromSeconds(5));

        var queuedSnap = source.Capture();
        Assert.Equal(8, queuedSnap.Count);
        Assert.Equal(1, Read(queuedSnap, 13).GetProperty("queued").GetInt32());
        Assert.False(Read(queuedSnap, 14).GetProperty("active").GetBoolean());

        // 2. Claim and start job on this node, advance 12s -> active job, progress and timing populated
        ledger.Record(new JobClaimed { JobId = jobId, Node = ledger.NodeId });
        ledger.Record(new JobStarted { JobId = jobId, Node = ledger.NodeId });
        clock.Advance(TimeSpan.FromSeconds(12));

        var runningSnap = source.Capture();
        var jobData = Read(runningSnap, 14);
        Assert.True(jobData.GetProperty("active").GetBoolean());
        Assert.Equal(jobId, jobData.GetProperty("jobId").GetGuid());
        Assert.Equal("Build release", jobData.GetProperty("title").GetString());
        Assert.Equal("https://github.com/org/repo.git", jobData.GetProperty("repository").GetString());

        var timingData = Read(runningSnap, 18);
        Assert.True(timingData.GetProperty("queueDelayMs").GetInt64() >= 5000);
        Assert.True(timingData.GetProperty("elapsedMs").GetInt64() >= 12000);

        // 3. Complete job with exit code 0 and artifact -> node becomes idle, Result (APID 19) is preserved!
        ledger.Record(new JobCompleted
        {
            JobId = jobId,
            Node = ledger.NodeId,
            Outcome = JobOutcome.Succeeded,
            Summary = "All tests passed",
            ExitCode = 0,
            Branch = "tutti/job-1",
            HeadCommit = "abc1234",
            Artifacts = [new ArtifactInfo(Guid.NewGuid(), "report.md", 128, "deadbeef")],
        });
        clock.Advance(TimeSpan.FromSeconds(3));

        var idleSnap = source.Capture();
        Assert.False(Read(idleSnap, 14).GetProperty("active").GetBoolean());
        var resData = Read(idleSnap, 19);
        Assert.True(resData.GetProperty("hasResult").GetBoolean());
        Assert.Equal(jobId, resData.GetProperty("jobId").GetGuid());
        Assert.Equal("Succeeded", resData.GetProperty("outcome").GetString());
        Assert.Equal(0, resData.GetProperty("exitCode").GetInt32());
        Assert.Equal("tutti/job-1", resData.GetProperty("branch").GetString());
        Assert.Equal(1, resData.GetProperty("artifactCount").GetInt32());
        Assert.Equal(1, resData.GetProperty("succeededTotal").GetInt32());
        Assert.True(resData.GetProperty("finalDurationMs").GetInt64() >= 12000);

        // APID 20 Command reports idle slot cleanly
        Assert.False(Read(idleSnap, 20).GetProperty("hasCommand").GetBoolean());
    }
    [Fact]
    public async Task LiveHostPublishesAllGroupsWithinTheDatagramBudget()
    {
        using var udp = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
        await using var node = new TestNode().WithSetting("Tutti:Telemetry:Destination", udp.Client.LocalEndPoint!.ToString()!);
        var clock = node.Services.GetRequiredService<Microsoft.Extensions.Time.Testing.FakeTimeProvider>();
        var sources = node.Services.GetServices<IStateSource>().ToList();
        await TestNode.Eventually(() => sources.All(s => s.Snapshot.Count > 0));
        await TestNode.Eventually(() => udp.Available > 0, clock);
        var groups = new Dictionary<int, JsonElement>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (groups.Count < 20)
        {
            if (udp.Available == 0) await TestNode.Eventually(() => udp.Available > 0, clock);
            var packet = SpacePacket.Decode((await udp.ReceiveAsync(stop.Token)).Buffer, 1452)!;
            if (packet.Apid <= 20 && !packet.Body.GetProperty("stale").GetBoolean())
                groups[packet.Apid] = packet.Body.GetProperty("data");
        }
        Assert.True(groups.Values.Sum(g => g.GetPropertyCount()) >= 200);
    }

    [Fact]
    public async Task ObserveAttemptsThenRetainTheLastLocalResult()
    {
        await using var node = new TestNode();
        // The test owns the attempt lifecycle. Finish startup recovery before
        // injecting claims that would otherwise look like interrupted work.
        await node.Services.GetRequiredService<JobWorker>().StopAsync(CancellationToken.None);
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var source = node.Services.GetRequiredService<WorkSource>();
        var id = Guid.NewGuid();
        ledger.Record(new JobCreated { JobId = id, Draft = new JobDraft { Prompt = "sensitive",
            Repository = new("https://user:sensitive@example.org/team/repo?token=sensitive") } });
        var claim = ledger.Record(new JobClaimed { JobId = id, Node = ledger.NodeId });
        ledger.Record(new JobStarted { JobId = id, Node = ledger.NodeId });
        var second = Guid.NewGuid();
        ledger.Record(new JobCreated { JobId = second, Draft = new JobDraft { Title = "Second" } });
        ledger.Record(new JobClaimed { JobId = second, Node = ledger.NodeId });
        for (int i = 0; i < 201; i++)
            ledger.Record(new JobCreated { JobId = Guid.NewGuid(), Draft = new JobDraft { Title = $"waiting {i}" } });
        var state = source.Capture();
        JsonElement Read(int apid) => JsonSerializer.SerializeToElement(state[apid].Data, JsonSerializerOptions.Web);
        Assert.Equal(203, Read(13).GetProperty("total").GetInt32());
        var first = Read(14).GetProperty("jobId").GetGuid();
        state = source.Capture();
        Assert.NotEqual(first, Read(14).GetProperty("jobId").GetGuid());
        if (first == id) state = source.Capture();
        Assert.DoesNotContain("sensitive", JsonSerializer.Serialize(state));
        Assert.Equal(id, Read(14).GetProperty("jobId").GetGuid());
        Assert.Equal("https://example.org/team/repo", Read(14).GetProperty("repository").GetString());
        Assert.Equal("Running", Read(17).GetProperty("stage").GetString());
        Assert.True(Read(18).GetProperty("queueDelayMs").GetInt64() >= 0);
        ledger.Record(new JobCancelled { JobId = second });
        node.Services.GetRequiredService<FakeTimeProvider>().Advance(TimeSpan.FromSeconds(1));
        var artifact = Guid.NewGuid();
        ledger.Record(new JobCompleted { JobId = id, Node = ledger.NodeId, Outcome = JobOutcome.Succeeded,
            Summary = "sensitive", ExitCode = 0, Artifacts = [ArtifactInfo.Describe(artifact, "file.txt", [1,2])] });
        state = source.Capture();
        Assert.Equal(JsonValueKind.Null, Read(14).GetProperty("jobId").ValueKind);
        Assert.Equal(1, Read(13).GetProperty("succeeded").GetInt32());
        Assert.Equal($"{ledger.NodeId:N}-{claim.Sequence}", Read(19).GetProperty("attemptId").GetString());
        Assert.Equal(artifact, Read(19).GetProperty("artifactId").GetGuid());
        Assert.Equal(0, Read(19).GetProperty("exitCode").GetInt32());
        Assert.True(Read(19).GetProperty("finalDurationMs").GetInt64() >= 0);
        Assert.DoesNotContain("sensitive", JsonSerializer.Serialize(state));
        Assert.Equal(id, JsonSerializer.SerializeToElement(source.Capture()[19].Data, JsonSerializerOptions.Web)
            .GetProperty("jobId").GetGuid());
    }
}
