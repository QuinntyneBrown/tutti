// Traces to: L2-045 AC1
using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Testing;
using Xunit.Abstractions;

namespace Tutti.Acceptance;


[Collection(nameof(Soak))]
public sealed class PacketLossConvergenceTests(ITestOutputHelper output) : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    /// <summary>The full soak (100 jobs) runs with TUTTI_LONG=1; <c>npm test</c> runs a sample of 25.</summary>
    private static int Submissions => Environment.GetEnvironmentVariable("TUTTI_LONG") == "1" ? 100 : 25;

    /// <summary>TUTTI_SEED picks another loss pattern, to soak more than one.</summary>
    private static int Seed => int.TryParse(Environment.GetEnvironmentVariable("TUTTI_SEED"), out var seed) ? seed : 68;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private async Task Drive(Func<bool> condition, int stepMs = 20, int maxMs = 120_000)
    {
        for (var moved = 0; !condition(); moved += stepMs)
        {
            if (moved > maxMs) throw new TimeoutException($"Nothing happened in {maxMs / 1000} s of node time.");
            // 5 ms of real time per step: with 8 nodes, a busy machine (other test suites running) needs it
            // for the nodes to keep up with node time, or timers outrun the messages they wait for.
            await Task.Delay(5);
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
        }
    }

    private static LedgerStore Store(TestNode node) => node.Services.GetRequiredService<LedgerStore>();
    private static string Json(JobState? state) => JsonSerializer.Serialize(state, LedgerJson.Options);

    // L2-045 AC1: 8 nodes, 20 % loss each way, jobs submitted from random nodes: every node reaches identical job state
    // within 30 s of the last submission, and no job is run by two nodes at once.
    [Fact]
    public async Task Eight_nodes_with_20_percent_loss_converge_and_never_run_a_job_twice_at_once()
    {
        var network = new SimulatedNetwork(_time, seed: Seed);
        var names = Enumerable.Range(1, 8).Select(i => $"n{i}").ToArray();
        foreach (var name in names) _nodes.Add(new TestNode().OnNetwork(network, _time, name).JoinFactory(Studio));
        await Drive(() => _nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Count(p => p.Status == PeerStatus.Online) == 7));

        // Half the nodes run jobs; each run takes 300 ms of node time. Runs of one job must never overlap.
        var running = new ConcurrentDictionary<string, int>();
        var overlaps = new ConcurrentBag<string>();
        var runs = 0;
        foreach (var node in _nodes.Take(4))
        {
            await node.InstallFakeAgentAsync();
            node.Services.GetRequiredService<FakeAgentRunner>().Script = async (request, ct) =>
            {
                var job = Path.GetFileName(request.WorkingDirectory);
                Interlocked.Increment(ref runs);
                if (running.AddOrUpdate(job, 1, (_, n) => n + 1) > 1) overlaps.Add(job);
                try { await Task.Delay(TimeSpan.FromMilliseconds(300), _time, ct); }
                finally { running.AddOrUpdate(job, 0, (_, n) => n - 1); }
                return (["done"], new AgentRunResult(0, false));
            };
            (await (await node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
        }
        var clients = new List<HttpClient>();
        foreach (var node in _nodes) clients.Add(await node.CreateSessionClientAsync());

        network.LossRate = 0.2;
        var random = new Random(Seed);
        var ids = new List<Guid>();
        for (var i = 0; i < Submissions; i++)
        {
            var response = await clients[random.Next(clients.Count)].PostAsJsonAsync("/api/jobs", new JsonObject
            {
                ["kind"] = "test", ["title"] = $"Soak {i}", ["prompt"] = $"Soak job {i}",
            });
            Assert.Equal(System.Net.HttpStatusCode.Accepted, response.StatusCode);
            ids.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid());
            _time.Advance(TimeSpan.FromMilliseconds(random.Next(0, 100)));
            await Task.Delay(1);
        }

        var last = _time.GetUtcNow();
        bool Converged() => ids.All(id =>
            Store(_nodes[0]).GetJob(id) is { Status: JobStatus.Succeeded } first
            && _nodes.All(n => Json(Store(n).GetJob(id)) == Json(first)));
        try { await Drive(Converged, maxMs: 60_000); }
        catch (TimeoutException)
        {
            foreach (var id in ids.Where(id => _nodes.Any(n => Json(Store(n).GetJob(id)) != Json(Store(_nodes[0]).GetJob(id)) || Store(n).GetJob(id)?.Status != JobStatus.Succeeded)).Take(5))
                output.WriteLine($"{id}: {string.Join(" | ", _nodes.Select(n => Store(n).GetJob(id)?.Status.ToString() ?? "missing"))}");
            throw;
        }

        output.WriteLine($"converged {(_time.GetUtcNow() - last).TotalSeconds:0.0} s after the last submission; {runs} runs for {ids.Count} jobs");
        Assert.True(_time.GetUtcNow() - last <= TimeSpan.FromSeconds(30), $"took {(_time.GetUtcNow() - last).TotalSeconds} s");
        Assert.Empty(overlaps);
    }
}
