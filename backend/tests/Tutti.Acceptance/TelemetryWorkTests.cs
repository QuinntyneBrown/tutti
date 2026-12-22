// Traces to: L2-240
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Telemetry;

namespace Tutti.Acceptance;

public class TelemetryWorkTests
{
    [Fact]
    public async Task WorkSourceReportsActiveJobTimingAndPreservesLastResultWhileIdle()
    {
        await using var node = new TestNode();
        _ = node.Server;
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
            Kind = JobKind.Implement,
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
}
