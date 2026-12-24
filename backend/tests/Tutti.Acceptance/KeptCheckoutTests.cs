// Traces to: L2-274
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Node.Workspaces;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>The next attempt goes on in the checkout and the agent session of the last one (L2-274).</summary>
public sealed class KeptCheckoutTests
{
    private const string Session = "5f0c1f0e-52a3-4c2f-9d7e-0f3a1b2c3d4e";
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(10);
    private static string Init(string session) => $$"""{"type":"system","subtype":"init","session_id":"{{session}}"}""";
    private static string Result(decimal cost, long input) =>
        $$$"""{"type":"result","subtype":"success","num_turns":1,"result":"done","total_cost_usd":{{{cost}}},"modelUsage":{"m":{"inputTokens":{{{input}}},"outputTokens":10} } }""";

    /// <summary>Each run does the next of these; the last one repeats.</summary>
    private static void Runs(WorkingNode node, params Func<AgentRunRequest, Func<string, ValueTask>, CancellationToken, Task<int>>[] steps)
    {
        var run = -1;
        node.Agent.Streaming = async (request, write, ct) =>
        {
            var step = steps[Math.Min(Interlocked.Increment(ref run), steps.Length - 1)];
            return new AgentRunResult(await step(request, write, ct), false);
        };
    }

    private static async Task<int> Crashes(AgentRunRequest request, Func<string, ValueTask> write, CancellationToken ct)
    {
        File.WriteAllText(Path.Combine(request.WorkingDirectory, "work.txt"), "half done");
        await write(Init(Session));
        await write(Result(0.50m, 100));
        return 1;
    }

    private static async Task<int> Finishes(AgentRunRequest request, Func<string, ValueTask> write, CancellationToken ct)
    {
        await write(Init(Session));
        await write(Result(0.75m, 160)); // the session's totals, the earlier run's included
        File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, "TUTTI_OK\ndone");
        return 0;
    }

    private static async Task<Guid> SubmitAsync(WorkingNode node, int maxAttempts = 3)
    {
        var response = await node.Client.PostAsJsonAsync("/api/jobs", new { kind = "review", title = "Check", prompt = "Check the export.", maxAttempts });
        Assert.True(response.IsSuccessStatusCode);
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
    }

    private static string Prompt(AgentRunRequest run) => run.Arguments[1];

    // AC1
    [Fact]
    public async Task The_next_attempt_resumes_the_session_in_the_same_checkout()
    {
        await using var node = await StartAsync();
        Runs(node, Crashes, Finishes);
        var id = await SubmitAsync(node);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, Step);

        var (first, second) = (node.Agent.Runs.First(), node.Agent.Runs.Last());
        Assert.Equal(2, node.Agent.Runs.Count);
        Assert.DoesNotContain("--resume", first.Arguments);
        Assert.Equal(["--resume", Session], second.Arguments.TakeLast(2));
        Assert.Contains("--dangerously-skip-permissions", second.Arguments);
        Assert.Equal(first.WorkingDirectory, second.WorkingDirectory);
        Assert.Contains("This is attempt 2 of 3. The previous run ended without a result (agent-error).", Prompt(second));
        Assert.Contains("still holds what the earlier run on this computer did", Prompt(second));
        Assert.Contains("Go on from where you stopped", Prompt(second));
        Assert.Contains("Check the export.", Prompt(second));
        // The agent counts the whole session again; Tutti shows what this run added.
        Assert.Equal((0.25m, 60L), (node.Ledger.GetJob(id)!.Run!.CostUsd!.Value, node.Ledger.GetJob(id)!.Run!.InputTokens!.Value));
    }

    [Fact]
    public async Task Codex_resumes_its_thread_with_the_same_permissions()
    {
        await using var node = await StartAsync(agents: ["codex"]);
        Runs(node, async (_, write, _) => { await write($$"""{"type":"thread.started","thread_id":"{{Session}}"}"""); return 1; }, Finishes);
        var id = await SubmitAsync(node);
        await node.EventuallyAsync(() => node.Agent.Runs.Count == 2, Step);
        var arguments = node.Agent.Runs.Last().Arguments;
        Assert.Equal(["exec", "--json", "--yolo", "--skip-git-repo-check", "resume", "--", Session], arguments.Take(7));
        Assert.Contains("Check the export.", Assert.Single(arguments.Skip(7)));
    }

    // AC1, L2-026: after a crash of the node too
    [Fact]
    public async Task A_restarted_node_goes_on_with_the_interrupted_job()
    {
        var data = TestNode.NewDataDirectory();
        var node = await StartAsync(data, setup: n => n.RealWorkspaces = true);
        var working = new TaskCompletionSource();
        Runs(node, async (request, write, ct) =>
        {
            File.WriteAllText(Path.Combine(request.WorkingDirectory, "work.txt"), "half done");
            await write(Init(Session));
            working.TrySetResult();
            await Task.Delay(Timeout.Infinite, ct);
            return 0;
        });
        var id = await SubmitAsync(node);
        await node.EventuallyAsync(() => working.Task.IsCompleted);
        await node.Node.KillAsync();

        await using var again = await StartAsync(data, setup: n => n.RealWorkspaces = true);
        var kept = "";
        Runs(again, async (request, write, ct) =>
        {
            kept = File.ReadAllText(Path.Combine(request.WorkingDirectory, "work.txt"));
            return await Finishes(request, write, ct);
        });
        await again.EventuallyAsync(() => again.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, Step);
        Assert.Equal("half done", kept);
        var run = again.Agent.Runs.Single();
        Assert.Equal(Session, run.Arguments[^1]);
        Assert.Contains("(interrupted)", Prompt(run));
    }

    // AC2
    [Theory]
    [InlineData("No conversation found with session ID: " + Session)]
    [InlineData("Error: thread/resume: thread/resume failed: no rollout found for thread id " + Session + " (code -32600)")]
    public async Task A_lost_session_is_replaced_by_a_new_one_in_the_same_attempt(string says)
    {
        await using var node = await StartAsync();
        Runs(node, Crashes, async (_, write, _) => { await write(says); return 1; }, Finishes);
        var id = await SubmitAsync(node, maxAttempts: 2);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, Step);
        var last = node.Agent.Runs.Last();
        Assert.Equal((3, 1), (node.Agent.Runs.Count, node.Ledger.GetJob(id)!.AttemptCount));
        Assert.DoesNotContain("--resume", last.Arguments);
        Assert.Equal(node.Agent.Runs.First().WorkingDirectory, last.WorkingDirectory);
        Assert.Contains("This is attempt 2 of 2.", Prompt(last));
        Assert.Contains("still holds what the earlier run", Prompt(last));
        Assert.DoesNotContain("in this conversation", Prompt(last));
    }

    // AC2: an agent without sessions gets the same notes
    [Fact]
    public async Task An_agent_without_sessions_goes_on_from_the_notes()
    {
        await using var node = await StartAsync(agents: ["copilot"]);
        Runs(node, (_, _, _) => Task.FromResult(1), Finishes);
        await SubmitAsync(node);
        await node.EventuallyAsync(() => node.Agent.Runs.Count == 2, Step);
        Assert.Contains("still holds what the earlier run", node.Agent.Runs.Last().Arguments[^1]);
        Assert.DoesNotContain("--resume", node.Agent.Runs.Last().Arguments);
    }

    // AC5
    [Fact]
    public async Task After_two_failed_continuations_the_next_attempt_starts_clean()
    {
        await using var node = await StartAsync(setup: n => n.RealWorkspaces = true);
        var clean = new List<bool>();
        Runs(node, (request, write, ct) =>
        {
            clean.Add(!File.Exists(Path.Combine(request.WorkingDirectory, "work.txt")));
            return Crashes(request, write, ct);
        });
        var id = await SubmitAsync(node, maxAttempts: 5);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Failed, TimeSpan.FromMinutes(1));
        Assert.Equal([true, false, false, true, false], clean);
        var fourth = node.Agent.Runs.ElementAt(3);
        Assert.DoesNotContain("--resume", fourth.Arguments);
        Assert.Contains("Your working directory is a clean checkout.", Prompt(fourth));
        // The one that was set aside is still there (L2-029 AC6).
        var root = Path.Combine(node.Node.DataDirectory, "workspaces");
        Assert.Equal("half done", File.ReadAllText(Path.Combine(Assert.Single(Directory.GetDirectories(root, "*.attempt-*")), "work.txt")));
        await node.Node.Services.GetRequiredService<IWorkspaceProvider>().DeleteAsync(id, default);
        Assert.Empty(Directory.GetFileSystemEntries(root));
    }

    // Deliverables of the earlier attempt still count.
    [Fact]
    public async Task Files_that_the_earlier_attempt_published_are_kept()
    {
        await using var node = await StartAsync();
        Runs(node, async (request, write, ct) =>
        {
            File.WriteAllText(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "report.txt"), "part 1");
            return await Crashes(request, write, ct);
        }, Finishes);
        var id = await SubmitAsync(node);
        await node.EventuallyAsync(() => node.Ledger.GetJob(id)!.Status == JobStatus.Succeeded, Step);
        Assert.Equal("report.txt", Assert.Single(node.Ledger.GetJob(id)!.Result!.Artifacts!).Name);
    }
}

/// <summary>Which computer takes a job that went back to the queue (L2-274 AC3, AC6).</summary>
[Collection(nameof(Soak))]
public sealed class PreferPreviousComputerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_computer_with_the_checkout_goes_first_but_only_for_a_short_time(bool stays)
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var studio = new FactoryMembership(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));
        var network = new SimulatedNetwork(time, seed: 7) { Latency = TimeSpan.FromMilliseconds(1) };
        await using var a = new TestNode().OnNetwork(network, time, "a").JoinFactory(studio);
        await using var b = new TestNode().OnNetwork(network, time, "b").JoinFactory(studio);
        TestNode[] nodes = [a, b];
        async Task Drive(Func<bool> condition, int maxMs = 90_000)
        {
            for (var moved = 0; !condition(); moved += 20)
            {
                if (moved > maxMs) throw new TimeoutException($"Nothing happened in {maxMs / 1000} s of node time.");
                await Task.Delay(3);
                time.Advance(TimeSpan.FromMilliseconds(20));
            }
        }
        static Task AcceptAsync(HttpClient client, bool accepting) =>
            client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = accepting });

        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)));
        var clients = new Dictionary<TestNode, HttpClient>();
        foreach (var node in nodes)
        {
            node.Services.GetRequiredService<FakeAgentRunner>().Script = Answers(null, exit: 1);
            await node.InstallFakeAgentAsync();
            clients[node] = await node.CreateSessionClientAsync();
            await AcceptAsync(clients[node], true);
        }
        await Drive(() => nodes.All(n => n.Services.GetRequiredService<PeerTable>().Snapshot().All(p => p is { Accepting: true, FreeSlots: > 0 })));

        // Several jobs, so that the usual order can't give the right answer by chance.
        for (var i = 0; i < 4; i++)
        {
            var response = await clients[a].PostAsJsonAsync("/api/jobs", new { kind = "test", title = "Again", prompt = $"{Guid.NewGuid()}", maxAttempts = 2 });
            var id = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
            var store = a.Services.GetRequiredService<LedgerStore>();
            await Drive(() => store.GetJob(id)?.PreviousRun is not null);
            var first = store.GetJob(id)!.PreviousRun!.Node;
            var home = nodes.Single(n => n.Services.GetRequiredService<LocalLedger>().NodeId == first);
            if (!stays) await AcceptAsync(clients[home], false);
            await Drive(() => store.GetJob(id)?.Status == JobStatus.Failed);
            var claims = store.EventsFor(id).OfType<JobClaimed>().Select(c => c.Node).ToList();
            Assert.Equal(2, claims.Count);
            Assert.Equal(stays, claims[1] == first);
            var prompt = nodes.Single(n => n.Services.GetRequiredService<LocalLedger>().NodeId == claims[1])
                .Services.GetRequiredService<FakeAgentRunner>().Runs.Last().Arguments[1];
            Assert.Contains(stays ? "still holds" : "Your working directory is a clean checkout.", prompt);
            if (!stays) break;
        }
    }
}
