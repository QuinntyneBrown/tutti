// Traces to: L2-241
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Health;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Mesh;
using Tutti.Node.Presence;
using Tutti.Node.Telemetry;

public sealed class FailureEventTests
{
    [Fact]
    public async Task OnlyNewFailuresProducePacketsAndReasonsNeverEchoInput()
    {
        using var station = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        const string config = "Tutti:Telemetry:";
        var key = RandomNumberGenerator.GetBytes(32);
        var variable = $"TEST_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(variable, Convert.ToBase64String(key));
        try
        {
            await using var host = new TestNode()
                .WithSetting(config + "Listen", "127.0.0.1:0")
                .WithSetting(config + "Destination", station.Client.LocalEndPoint!.ToString()!)
                .WithSetting(config + "Operators:ops:KeyVariable", variable)
                .WithSetting(config + "Operators:ops:Commands:0", "PickUpJob");
            var services = host.Services;
            var clock = services.GetRequiredService<FakeTimeProvider>();
            var ledger = services.GetRequiredService<LocalLedger>();
            var endpoint = await services.GetRequiredService<TelemetryLink>().Bound.WaitAsync(limit.Token);
            var seen = new HashSet<Guid>();
            async Task<JsonElement> Next(string type)
            {
                while (true)
                {
                    var p = SpacePacket.Decode((await station.ReceiveAsync(limit.Token)).Buffer, 1452)!;
                    if (p.Apid != 21) continue;
                    var data = p.Body;
                    Assert.Equal(type, data.GetProperty("eventType").GetString());
                    Assert.True(seen.Add(data.GetProperty("eventId").GetGuid()));
                    Assert.Equal(ledger.NodeId, data.GetProperty("nodeId").GetGuid());
                    Assert.Equal(p.UtcMs, data.GetProperty("utcMs").GetInt64());
                    foreach (string field in new[] { "operation", "severity", "errorCode", "reason" })
                        Assert.False(string.IsNullOrWhiteSpace(data.GetProperty(field).GetString()));
                    Assert.DoesNotContain("private-token", data.GetRawText());
                    return data;
                }
            }
            var health = services.GetRequiredService<NodeHealth>();
            var fault = new ComponentHealth(HealthState.Unhealthy, "private-token");
            health.SetStorage(fault);
            health.SetStorage(fault);
            await Next("NodeFailed");
            clock.Advance(TimeSpan.FromMilliseconds(100));
            var mesh = services.GetRequiredService<MeshNetworkStatus>();
            mesh.Set(new(MeshModes.Isolated, [], "private-token"));
            mesh.Set(new(MeshModes.Isolated, []));
            await Next("NetworkFailed");
            health.SetStorage(new(HealthState.Healthy));
            health.SetStorage(fault);
            await Next("NodeFailed");
            health.SetStorage(new(HealthState.Healthy));

            var peers = services.GetRequiredService<PeerTable>();
            var peer = Guid.NewGuid();
            peers.Seen(peer, endpoint, new Announce("peer", 1, endpoint, [], 1, 1, true, [], []));
            peers.Unreachable(peer);
            peers.Unreachable(peer);
            Assert.Equal(peer, (await Next("NetworkFailed")).GetProperty("peerId").GetGuid());

            var jobId = Guid.NewGuid();
            ledger.Record(new JobCreated { JobId = jobId, Draft = new JobDraft { Title = "t", Prompt = "private-token" } });
            ledger.Record(new JobClaimed { JobId = jobId, Node = ledger.NodeId });
            var lost = ledger.Record(new JobRequeued { JobId = jobId, Node = ledger.NodeId,
                ConsumesAttempt = true, Reason = "private-token" });
            var attempt = await Next("JobFailed");
            Assert.Equal(lost.Sequence, attempt.GetProperty("ledgerSequence").GetInt64());
            Assert.Equal("AttemptLost", attempt.GetProperty("errorCode").GetString());
            ledger.Record(new JobClaimed { JobId = jobId, Node = ledger.NodeId });
            var failed = ledger.Record(new JobCompleted { JobId = jobId, Node = ledger.NodeId,
                Outcome = JobOutcome.Failed, Summary = "private-token" });
            var job = await Next("JobFailed");
            Assert.Equal(jobId, job.GetProperty("jobId").GetGuid());
            Assert.Equal(failed.Sequence, job.GetProperty("ledgerSequence").GetInt64());
            clock.Advance(TimeSpan.FromSeconds(1));
            var id = Guid.NewGuid();
            var ms = clock.GetUtcNow().ToUnixTimeMilliseconds();
            var parameters = new { jobId };
            var text = $"tutti-command-v1\n{ledger.NodeId}\n0\n{ms}\nops\n{id}\nPickUpJob\n{JsonSerializer.Serialize(parameters)}";
            var mac = Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(text)));
            var body = JsonSerializer.SerializeToElement(new { @operator = "ops", id, command = "PickUpJob", parameters, mac });
            await station.SendAsync(new SpacePacket(100, 0, ms, ledger.NodeId, body).Encode(), endpoint);
            var command = await Next("CommandFailed");
            Assert.Equal(id, command.GetProperty("commandId").GetGuid());
            Assert.Equal(jobId, command.GetProperty("jobId").GetGuid());
            mesh.Set(new(MeshModes.Connected, []));
            mesh.Set(new(MeshModes.Isolated, []));
            await Next("NetworkFailed");
            Assert.Equal(8, seen.Count);
        }
        finally { Environment.SetEnvironmentVariable(variable, null); }
    }
}
