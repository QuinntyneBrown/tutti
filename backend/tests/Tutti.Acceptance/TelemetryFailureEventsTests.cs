// Traces to: L2-241
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Tutti.Node.Identity;
using Tutti.Node.Security;
using Tutti.Node.Storage;
using Tutti.Node.Telemetry;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class TelemetryFailureEventsTests
{
    [Fact]
    public async Task EmitsOneSanitizedEventPerOccurrenceSuppressesRepeatsIssuesNewIdAfterRecoveryAndNeverReplaysOnCycles()
    {
        using var station = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var options = new TelemetryOptions { Destination = station.Client.LocalEndPoint!.ToString() };
        var nodeId = Guid.NewGuid();
        var node = new CurrentNode { Identity = new NodeIdentity(nodeId, "worker-1") };
        var env = new FakeEnvironment();
        env.Variables["API_SECRET_TOKEN"] = "super-secret-value-123";
        var redactor = new Redactor(env);

        using var link = new TelemetryLink(options, node, []);
        using var publisher = new CyclicPublisher(options, link, TimeProvider.System, []);
        var failures = new FailureEvents(link, node, redactor, TimeProvider.System);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        await link.StartAsync(default);
        await link.Bound.WaitAsync(timeout.Token);
        try
        {
            var jobId = Guid.NewGuid();
            // 1. Emit JobFailed with secret in reason -> sanitized and emitted once
            var firstId = failures.Report(
                FailureEventType.JobFailed, $"job:{jobId}:1", "run-agent",
                "error", "agent-exit-1", "Failed with super-secret-value-123 and ghp_abcdefghijklmnopqrstuvwxyz123456",
                jobId: jobId);
            Assert.NotNull(firstId);

            // 2. Repeat same active fault -> suppressed (returns null, no datagram)
            var dup = failures.Report(
                FailureEventType.JobFailed, $"job:{jobId}:1", "run-agent",
                "error", "agent-exit-1", "Failed again", jobId: jobId);
            Assert.Null(dup);

            // 3. Emit NetworkFailed, clear on recovery, then recur -> new eventId
            var net1 = failures.Report(FailureEventType.NetworkFailed, "mesh", "multicast", "warning", "isolated", "No interface");
            Assert.NotNull(net1);
            Assert.Null(failures.Report(FailureEventType.NetworkFailed, "mesh", "multicast", "warning", "isolated", "Still isolated"));
            failures.Clear(FailureEventType.NetworkFailed, "mesh");
            var net2 = failures.Report(FailureEventType.NetworkFailed, "mesh", "multicast", "warning", "isolated", "Lost again");
            Assert.NotNull(net2);
            Assert.NotEqual(net1, net2);

            // 4. Emit NodeFailed and CommandFailed
            var cmdId = Guid.NewGuid();
            var nodeFail = failures.Report(FailureEventType.NodeFailed, "storage", "open-db", "critical", "db-locked", "SQLite busy");
            var cmdFail = failures.Report(FailureEventType.CommandFailed, $"cmd:{cmdId}", "StopNode", "error", "command-failed", "TimedOut", commandId: cmdId);
            Assert.NotNull(nodeFail);
            Assert.NotNull(cmdFail);

            // Receive all 5 APID 21 packets
            var received = new List<SpacePacket>();
            for (int i = 0; i < 5; i++)
            {
                var packet = SpacePacket.Decode((await station.ReceiveAsync(timeout.Token)).Buffer, 1452)!;
                Assert.Equal(21, packet.Apid);
                received.Add(packet);
            }

            var jobPkt = received[0].Body;
            Assert.Equal("JobFailed", jobPkt.GetProperty("eventType").GetString());
            Assert.Equal(firstId, jobPkt.GetProperty("eventId").GetGuid());
            Assert.Equal(nodeId, jobPkt.GetProperty("nodeId").GetGuid());
            Assert.Equal(jobId, jobPkt.GetProperty("jobId").GetGuid());
            Assert.Equal("agent-exit-1", jobPkt.GetProperty("errorCode").GetString());
            var reason = jobPkt.GetProperty("reason").GetString()!;
            Assert.DoesNotContain("super-secret-value-123", reason);
            Assert.DoesNotContain("ghp_", reason);
            Assert.Contains("[REDACTED]", reason);

            Assert.Equal("NetworkFailed", received[1].Body.GetProperty("eventType").GetString());
            Assert.Equal("NetworkFailed", received[2].Body.GetProperty("eventType").GetString());
            Assert.NotEqual(received[1].Body.GetProperty("eventId").GetGuid(), received[2].Body.GetProperty("eventId").GetGuid());
            Assert.Equal("NodeFailed", received[3].Body.GetProperty("eventType").GetString());
            Assert.Equal("CommandFailed", received[4].Body.GetProperty("eventType").GetString());
            Assert.Equal(cmdId, received[4].Body.GetProperty("commandId").GetGuid());

            // 5. Start CyclicPublisher for 2 full cycles and verify NO APID 21 packet is ever replayed
            await publisher.StartAsync(default);
            try
            {
                int statePackets = 0;
                while (statePackets < 40)
                {
                    var packet = SpacePacket.Decode((await station.ReceiveAsync(timeout.Token)).Buffer, 1452)!;
                    Assert.NotEqual(21, packet.Apid);
                    if (packet.Apid is >= 1 and <= 20) statePackets++;
                }
            }
            finally
            {
                await publisher.StopAsync(default);
            }
        }
        finally
        {
            await link.StopAsync(default);
        }
    }
}
