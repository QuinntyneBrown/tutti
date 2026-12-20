// Traces to: L2-050 AC1-AC2 (latency targets)
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Testing;
using Xunit.Abstractions;

namespace Tutti.Benchmarks;

public sealed class LatencyBenchmarks(ITestOutputHelper output)
{
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Bench", System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    // L2-050 AC1: 32 nodes, 1 ms latency, 2 % loss, 1000 jobs: p95 propagation <= 1 s and p95 claim-to-start <= 2 s.
    // Node time is simulated, so the figures are in node time and do not depend on how fast this machine is.
    [Fact]
    public async Task Propagation_and_claim_to_start_on_32_nodes()
    {
        if (!Bench.Enabled) return;
        var nodes = Bench.Setting("TUTTI_BENCH_NODES", 32);
        var jobs = Bench.Setting("TUTTI_BENCH_JOBS", 1000);
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var network = new SimulatedNetwork(time, seed: 78) { Latency = TimeSpan.FromMilliseconds(1) };
        var all = new List<TestNode>();
        try
        {
            for (var i = 0; i < nodes; i++) all.Add(new TestNode().OnNetwork(network, time, $"n{i}").JoinFactory(Studio));
            await Drive(time, () => all.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == nodes - 1), maxMs: 60_000);

            // When each node first sees each job: propagation is the last of those, minus the 202.
            var seen = new ConcurrentDictionary<Guid, ConcurrentDictionary<int, DateTimeOffset>>();
            for (var i = 0; i < all.Count; i++)
            {
                var index = i;
                all[i].Services.GetRequiredService<LedgerStore>().JobChanged += job =>
                    seen.GetOrAdd(job.JobId, _ => new()).TryAdd(index, time.GetUtcNow());
            }
            var clients = new List<HttpClient>();
            foreach (var node in all)
            {
                await node.InstallFakeAgentAsync();
                node.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(100), time, ct);
                    return (["done"], new AgentRunResult(0, false));
                };
                var client = await node.CreateSessionClientAsync();
                (await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
                clients.Add(client);
            }

            network.LossRate = 0.02;
            var random = new Random(78);
            var accepted = new Dictionary<Guid, DateTimeOffset>();
            for (var i = 0; i < jobs; i++)
            {
                var response = await clients[random.Next(clients.Count)].PostAsJsonAsync("/api/jobs", new JsonObject
                {
                    ["kind"] = "test", ["title"] = $"Bench {i}", ["prompt"] = $"Bench job {i} {Guid.NewGuid()}",
                });
                Assert.Equal(System.Net.HttpStatusCode.Accepted, response.StatusCode);
                accepted[(await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid()] = time.GetUtcNow();
                // 50 jobs a second against 32 slots of 100 ms runs: a slot is always free, so claim-to-start is measured
                // from the 202, which can only make it look slower than the target's "from a slot opening".
                await Task.Delay(StepDelayMs);
                time.Advance(TimeSpan.FromMilliseconds(20));
            }
            var store = all[0].Services.GetRequiredService<LedgerStore>();
            await Drive(time, () => accepted.Keys.All(id => seen.TryGetValue(id, out var s) && s.Count == nodes && store.GetJob(id)?.StartedAt is not null), maxMs: 120_000);

            var propagation = accepted.Select(a => (seen[a.Key].Values.Max() - a.Value).TotalMilliseconds).ToList();
            var claimToStart = accepted.Select(a => (store.GetJob(a.Key)!.StartedAt!.Value - a.Value).TotalMilliseconds).ToList();
            // Where claim-to-start goes: 202 to the first intent, to the claim, to the start (node time of each event).
            double Segment(Guid id, Func<IReadOnlyList<LedgerEvent>, LedgerEvent?> from, Func<IReadOnlyList<LedgerEvent>, LedgerEvent?> to)
            {
                var events = store.EventsFor(id).ToList();
                var (a, b) = (from(events), to(events));
                return a is null || b is null ? double.NaN : (HybridTimestamp.ToDateTime(b.Timestamp) - HybridTimestamp.ToDateTime(a.Timestamp)).TotalMilliseconds;
            }
            var toIntent = accepted.Keys.Select(id => Segment(id, e => e.OfType<JobCreated>().FirstOrDefault(), e => e.OfType<JobClaimIntent>().MinBy(i => i.Timestamp))).Where(d => !double.IsNaN(d)).ToList();
            var toClaim = accepted.Keys.Select(id => Segment(id, e => e.OfType<JobClaimIntent>().MinBy(i => i.Timestamp), e => e.OfType<JobClaimed>().MinBy(i => i.Timestamp))).Where(d => !double.IsNaN(d)).ToList();
            var toStart = accepted.Keys.Select(id => Segment(id, e => e.OfType<JobClaimed>().MinBy(i => i.Timestamp), e => e.OfType<JobStarted>().FirstOrDefault())).Where(d => !double.IsNaN(d)).ToList();
            var intents = accepted.Keys.Select(id => store.EventsFor(id).OfType<JobClaimIntent>().Count()).ToList();
            var results = new
            {
                createdToIntentP50Ms = Bench.Percentile(toIntent, 50), createdToIntentP95Ms = Bench.Percentile(toIntent, 95),
                intentToClaimP50Ms = Bench.Percentile(toClaim, 50), intentToClaimP95Ms = Bench.Percentile(toClaim, 95),
                claimToStartedP50Ms = Bench.Percentile(toStart, 50), claimToStartedP95Ms = Bench.Percentile(toStart, 95),
                intentsPerJobP50 = Bench.Percentile(intents.Select(i => (double)i).ToList(), 50), intentsPerJobMax = intents.Max(),
                nodes, jobs, latencyMs = 1, lossRate = 0.02,
                propagationP50Ms = Bench.Percentile(propagation, 50), propagationP95Ms = Bench.Percentile(propagation, 95),
                claimToStartP50Ms = Bench.Percentile(claimToStart, 50), claimToStartP95Ms = Bench.Percentile(claimToStart, 95),
            };
            Bench.Report(output, "latency-mesh", results);
            Assert.True(results.propagationP95Ms <= 1000, $"p95 propagation {results.propagationP95Ms} ms");
            Assert.True(results.claimToStartP95Ms <= 2000, $"p95 claim-to-start {results.claimToStartP95Ms} ms");
        }
        finally
        {
            foreach (var node in all) await node.DisposeAsync();
        }
    }

    // L2-050 AC2: with 10,000 jobs in the ledger, the first page of 50 is answered within 150 ms at p95 over 100 calls.
    [Fact]
    public async Task First_page_of_jobs_with_10000_in_the_ledger()
    {
        if (!Bench.Enabled) return;
        await using var node = new TestNode();
        var ledger = node.Services.GetRequiredService<LocalLedger>();
        var seeding = Stopwatch.StartNew();
        for (var i = 0; i < 10_000; i++)
            ledger.Record(new JobCreated { JobId = Guid.NewGuid(), Draft = new JobDraft { Kind = JobKind.Implement, Title = $"Job {i}", Prompt = $"Prompt {i}" } });
        seeding.Stop();
        var client = await node.CreateSessionClientAsync();
        for (var i = 0; i < 5; i++) (await client.GetAsync("/api/jobs?limit=50")).EnsureSuccessStatusCode(); // warm up

        var timings = new List<double>();
        for (var i = 0; i < 100; i++)
        {
            var watch = Stopwatch.StartNew();
            var response = await client.GetAsync("/api/jobs?limit=50");
            var body = await response.Content.ReadAsStringAsync();
            watch.Stop();
            response.EnsureSuccessStatusCode();
            timings.Add(watch.Elapsed.TotalMilliseconds);
            if (i == 0) Assert.Equal(50, JsonDocument.Parse(body).RootElement.GetProperty("items").GetArrayLength());
        }
        var results = new { jobs = 10_000, calls = 100, seedingSeconds = seeding.Elapsed.TotalSeconds, p50Ms = Bench.Percentile(timings, 50), p95Ms = Bench.Percentile(timings, 95), maxMs = timings.Max() };
        Bench.Report(output, "latency-list", results);
        Assert.True(results.p95Ms <= 150, $"p95 {results.p95Ms} ms");
    }

    /// <summary>
    /// Real milliseconds per 20 ms step of node time. At 20, node time runs no faster than real time, so 32 nodes sharing
    /// this machine's CPU are measured as they would run, not penalised for node time racing ahead of their work.
    /// </summary>
    private static readonly int StepDelayMs = Bench.Setting("TUTTI_BENCH_STEP_DELAY_MS", 20);

    internal static async Task Drive(FakeTimeProvider time, Func<bool> condition, int stepMs = 20, int maxMs = 60_000)
    {
        for (var moved = 0; !condition(); moved += stepMs)
        {
            if (moved > maxMs) throw new TimeoutException($"Not done after {maxMs / 1000} s of node time.");
            await Task.Delay(StepDelayMs);
            time.Advance(TimeSpan.FromMilliseconds(stepMs));
        }
    }
}
