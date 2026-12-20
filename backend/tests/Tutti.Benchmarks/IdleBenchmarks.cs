// Traces to: L2-051 AC1 (idle resource use)
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Presence;
using Tutti.Testing;
using Xunit.Abstractions;

namespace Tutti.Benchmarks;

public sealed class IdleBenchmarks(ITestOutputHelper output)
{
    // L2-051 AC1: an idle node with 31 peers, measured for 5 minutes: CPU below 1 % of a core, resident memory below
    // 200 MB, outbound traffic below 2 KB/s.
    //
    // All 32 nodes run in this one process, with node time moved forward at the rate of real time, so timers fire as
    // they would. Traffic is counted for one node on the simulated network. CPU is the whole process's divided by 32,
    // which is one node's average share. Memory is measured for the whole process with all 32 nodes, which is more
    // than any one of them uses.
    [Fact]
    public async Task An_idle_node_with_31_peers_stays_within_budget()
    {
        if (!Bench.Enabled) return;
        var seconds = Bench.Setting("TUTTI_BENCH_IDLE_SECONDS", 300);
        var nodes = Bench.Setting("TUTTI_BENCH_IDLE_NODES", 32);
        var studio = new FactoryMembership(Guid.NewGuid(), "Bench", System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var network = new SimulatedNetwork(time, seed: 51) { Latency = TimeSpan.FromMilliseconds(1) };
        var all = new List<TestNode>();
        using var stop = new CancellationTokenSource();
        try
        {
            for (var i = 0; i < nodes; i++) all.Add(new TestNode().OnNetwork(network, time, $"n{i}").JoinFactory(studio));
            foreach (var node in all) _ = node.Services.GetRequiredService<PeerTable>(); // starts each host
            var clock = Task.Run(async () =>
            {
                var real = Stopwatch.StartNew();
                var moved = TimeSpan.Zero;
                while (!stop.IsCancellationRequested)
                {
                    await Task.Delay(10);
                    var behind = real.Elapsed - moved;
                    time.Advance(behind);
                    moved += behind;
                }
            });
            var started = Stopwatch.StartNew();
            while (!all.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == nodes - 1))
            {
                Assert.True(started.Elapsed < TimeSpan.FromSeconds(60), "the mesh did not form");
                await Task.Delay(100);
            }
            await Task.Delay(TimeSpan.FromSeconds(10)); // let start-up work finish before measuring

            var process = Process.GetCurrentProcess();
            process.Refresh();
            var cpu0 = process.TotalProcessorTime;
            var sent0 = network.SentBytes("n0");
            var watch = Stopwatch.StartNew();
            long peakMemory = 0;
            while (watch.Elapsed < TimeSpan.FromSeconds(seconds))
            {
                await Task.Delay(1000);
                process.Refresh();
                peakMemory = Math.Max(peakMemory, process.WorkingSet64);
            }
            process.Refresh();
            var elapsed = watch.Elapsed.TotalSeconds;
            var cpuCores = (process.TotalProcessorTime - cpu0).TotalSeconds / elapsed;
            var online = all.Min(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online));
            var results = new
            {
                nodes, seconds = Math.Round(elapsed),
                cpuPercentOfCorePerNode = Math.Round(cpuCores / nodes * 100, 3),
                cpuPercentOfCoreAllNodes = Math.Round(cpuCores * 100, 2),
                peakWorkingSetMbAllNodes = Math.Round(peakMemory / 1048576.0, 1),
                outboundBytesPerSecond = Math.Round((network.SentBytes("n0") - sent0) / elapsed, 1),
                fewestOnlinePeersAtEnd = online,
            };
            Bench.Report(output, "idle", results);
            Assert.Equal(nodes - 1, online);
            Assert.True(results.cpuPercentOfCorePerNode < 1, $"CPU {results.cpuPercentOfCorePerNode} % of a core per node");
            Assert.True(results.peakWorkingSetMbAllNodes < 200, $"memory {results.peakWorkingSetMbAllNodes} MB for all {nodes} nodes");
            Assert.True(results.outboundBytesPerSecond < 2048, $"outbound {results.outboundBytesPerSecond} B/s");
        }
        finally
        {
            stop.Cancel();
            foreach (var node in all) await node.DisposeAsync();
        }
    }
}
