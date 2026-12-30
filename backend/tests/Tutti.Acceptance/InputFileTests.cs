// Traces to: L2-287 (files from earlier steps)
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Agents;
using Tutti.Node.Factory;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>Giving a step the files that earlier steps published (L2-287), with fake agents.</summary>
public sealed class InputFileTests
{
    private const string Variable = "TUTTI_INPUT_DIR";

    private static JsonObject With(JsonObject card, params int[] files)
    {
        card["filesFrom"] = new JsonArray(files.Select(i => (JsonNode)i).ToArray());
        return card;
    }

    /// <summary>What each run of a job saw: its prompt, and its input files with their text.</summary>
    private sealed record Seen(string Prompt, string? Folder, Dictionary<string, string> Files);

    /// <summary>Agents that publish <c>report.txt</c> with their own job title, and note what they were given.</summary>
    private static Func<AgentRunRequest, CancellationToken, Task<(IReadOnlyList<string>, AgentRunResult)>> Agent(List<Seen> seen, Func<string, int, bool>? fails = null)
    {
        var tries = new Dictionary<string, int>();
        return (request, ct) =>
        {
            var prompt = request.Arguments.Single(a => a.Contains("You are running as Tutti job"));
            var title = prompt.Split('"')[1];
            var folder = request.Environment!.GetValueOrDefault(Variable);
            var files = folder is null ? [] : Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .ToDictionary(f => Path.GetRelativePath(folder, f).Replace('\\', '/'), File.ReadAllText);
            int count;
            lock (seen)
            {
                seen.Add(new(prompt, folder, files));
                count = tries[title] = tries.GetValueOrDefault(title) + 1;
            }
            if (folder is not null)
            {
                Assert.False(Path.GetFullPath(folder).StartsWith(Path.GetFullPath(request.WorkingDirectory) + Path.DirectorySeparatorChar));
                foreach (var file in files.Keys) Assert.ThrowsAny<UnauthorizedAccessException>(() => File.WriteAllText(Path.Combine(folder, file), "changed"));
            }
            if (fails?.Invoke(title, count) == true) return Answers(null, exit: 1)(request, ct);
            File.WriteAllText(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "report.txt"), "from " + title);
            return Answers("TUTTI_OK\ndone")(request, ct);
        };
    }

    private static Seen Of(List<Seen> seen, int card) => seen.Last(s => s.Prompt.EndsWith($"Step {card}."));

    [Fact]
    public async Task Eight_complete_research_files_reach_reconciliation_with_pinned_urls()
    {
        await using var node = await StartAsync();
        var seen = new List<Seen>();
        var agent = Agent(seen);
        node.Agent.Script = async (request, ct) =>
        {
            var answer = await agent(request, ct);
            var path = Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "report.txt");
            var source = File.ReadAllText(path);
            File.Delete(path);
            File.WriteAllText(Path.ChangeExtension(path, "json"),
                new JsonObject { ["records"] = new string('x', 300000), ["last"] = source }.ToJsonString());
            return answer;
        };
        int[] sources = [1,2,3,4,5,6,7,8];
        var run = await node.RunAsync([.. sources.Select(i => Card(i)), With(Card(9, sources), sources)]);
        await node.UntilAsync(run, "Succeeded");
        var final = Of(seen, 9);
        var listing = await node.Client.GetFromJsonAsync<JsonObject>("/api/artifacts?q=" + run);
        // The workflow report card is published asynchronously alongside the nine job outputs.
        var outputs = listing!["items"]!.AsArray().Select(i => i!["file"]!).Where(f => f["jobId"] is not null).ToList();
        Assert.Equal(9, outputs.Select(f => f["jobId"]!.GetValue<Guid>()).Distinct().Count());
        Assert.Equal(9, outputs.Count);
        Assert.All(outputs, f => Assert.Equal("report.json", f["name"]!.GetValue<string>()));
        Assert.Equal(8, final.Files.Count);
        Assert.Equal(8, final.Prompt.Split("/content?version=").Length - 1);
        var last = final.Files.Values.Select(json => JsonNode.Parse(json)!["last"]!.GetValue<string>()).ToList();
        foreach (var i in sources) Assert.Contains("from Job " + i, last);
    }

    // AC1, AC2, AC4
    [Fact]
    public async Task A_step_gets_the_files_of_the_links_that_pass_them()
    {
        await using var node = await StartAsync();
        var seen = new List<Seen>();
        node.Agent.Script = Agent(seen, (title, tries) => title == "Job 4" && tries == 1);
        var pause = Card(5, 4);
        pause["kind"] = "pause";
        var run = await node.RunAsync(Card(1), Card(2), Card(3), With(Card(4, 1, 2, 3), 1, 2), pause, With(Card(6, 5), 5), Card(7, 4));
        await node.UntilAsync(run, "Paused");
        await node.EventuallyAsync(() => seen.Any(s => s.Prompt.EndsWith("Step 7.")));
        await node.PostAsync($"/api/workflows/{run}/pauses/5/continue");
        await node.UntilAsync(run, "Succeeded");

        Assert.Null(Of(seen, 1).Folder);
        Assert.Null(Of(seen, 7).Folder); // off by default
        var tries = seen.Where(s => s.Prompt.EndsWith("Step 4.")).ToArray();
        Assert.Equal(2, tries.Length); // a retry gets the same
        foreach (var given in tries)
        {
            Assert.Equal(new() { ["1-job-1/report.txt"] = "from Job 1", ["2-job-2/report.txt"] = "from Job 2" }, given.Files);
            Assert.Contains(given.Folder!, given.Prompt);
            Assert.Contains("1-job-1: \"Job 1\"", given.Prompt);
        }
        Assert.Equal(["from Job 4"], Of(seen, 6).Files.Values); // through the pause
    }

    // AC4: a resumed run
    [Fact]
    public async Task A_resumed_step_gets_the_same_files()
    {
        await using var node = await StartAsync();
        var seen = new List<Seen>();
        node.Agent.Script = Agent(seen, (title, tries) => title == "Job 2" && tries <= 3);
        var run = await node.RunAsync(Card(1), With(Card(2, 1), 1));
        await node.UntilAsync(run, "Failed", TimeSpan.FromSeconds(30));
        await node.PostAsync($"/api/workflows/{run}/resume");
        await node.UntilAsync(run, "Succeeded");
        Assert.All(seen.Where(s => s.Prompt.EndsWith("Step 2.")), s => Assert.Equal(["from Job 1"], s.Files.Values));
        Assert.Equal(4, seen.Count(s => s.Prompt.EndsWith("Step 2.")));
    }

    // AC5: nested, saved and downloaded
    [Fact]
    public async Task A_nested_workflow_takes_and_gives_files_and_a_file_keeps_the_choice()
    {
        await using var node = await StartAsync();
        var seen = new List<Seen>();
        node.Agent.Script = Agent(seen);
        var nested = With(Card(2, 1), 1);
        (nested["kind"], nested["prompt"], nested["title"]) = ("workflow", "", "Inner");
        var one = Card(1);
        (one["title"], one["prompt"]) = ("Inside", "Step 21.");
        nested["workflow"] = Definition(one);
        var definition = Definition(Card(1), nested, With(Card(3, 2), 2));
        var run = await node.RunDefinitionAsync(definition);
        await node.UntilAsync(run, "Succeeded");
        Assert.Equal(["from Job 1"], Of(seen, 21).Files.Values);
        Assert.Equal(["from Inside"], Of(seen, 3).Files.Values);

        var file = await node.Client.PostAsJsonAsync("/api/workflows/download", definition);
        var back = await node.Client.PostAsJsonAsync("/api/workflows/upload", await file.Content.ReadFromJsonAsync<JsonObject>());
        Assert.Equal("[2]", (await back.Content.ReadFromJsonAsync<JsonObject>())!["cards"]![2]!["filesFrom"]!.ToJsonString());

        var wrong = await node.Client.PostAsJsonAsync("/api/workflows", new { id = Guid.NewGuid(), definition = Definition(Card(1), Card(2), With(Card(3, 1), 2)) });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
    }

    // AC3, AC6
    [Theory]
    [InlineData("online")]
    [InlineData("replicated")]
    [InlineData("remote-consumer")]
    [InlineData("changed")]
    [InlineData("gone")]
    [InlineData("local")]
    public async Task Files_come_from_the_computer_that_has_them(string producer)
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var network = new SimulatedNetwork(time, seed: 312);
        var factory = new FactoryMembership(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));
        await using var a = new TestNode().OnNetwork(network, time, "owner").JoinFactory(factory);
        await using var b = new TestNode().OnNetwork(network, time, "worker").JoinFactory(factory);
        var owner = await a.CreateSessionClientAsync();
        var worker = await b.CreateSessionClientAsync();
        var seen = new List<Seen>();
        foreach (var node in new[] { a, b })
        {
            await node.InstallFakeAgentAsync();
            node.Services.GetRequiredService<FakeAgentRunner>().Script = Agent(seen);
        }
        await TestNode.Eventually(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)
            && b.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online), time);
        async Task Accept(HttpClient client, bool on) => (await client.PutAsJsonAsync("/api/node/settings", new { accepting = on })).EnsureSuccessStatusCode();

        // The worker makes the files; this computer uses them.
        var local = producer == "local";
        var ownerProduces = local || producer == "remote-consumer";
        await Accept(ownerProduces ? owner : worker, true);
        var pause = Card(2, 1);
        pause["kind"] = "pause";
        var definition = Definition(Card(1), pause, With(Card(3, 2), 2));
        if (local) definition["localOnly"] = true;
        var run = Guid.NewGuid();
        (await owner.PostAsJsonAsync("/api/workflows", new { id = run, definition })).EnsureSuccessStatusCode();
        var store = a.Services.GetRequiredService<LedgerStore>();
        JsonNode detail = null!;
        async Task<string> Status()
        {
            detail = (await owner.GetFromJsonAsync<JsonNode>($"/api/workflows/{run}"))!;
            return detail["status"]!.GetValue<string>();
        }
        async Task Until(string status)
        {
            for (var i = 0; await Status() != status; i++)
            {
                Assert.True(i < 1500, detail["status"]!.GetValue<string>());
                await Task.Delay(10);
                time.Advance(TimeSpan.FromMilliseconds(500));
            }
        }
        await Until("Paused");
        var made = detail["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == 1)!["jobId"]!.GetValue<Guid>();
        Assert.Equal(ownerProduces ? a.Services.GetRequiredService<LocalLedger>().NodeId : b.Services.GetRequiredService<LocalLedger>().NodeId, store.GetJob(made)!.Node);
        if (!local)
        {
            await Accept(ownerProduces ? owner : worker, false);
            await Accept(ownerProduces ? worker : owner, true);
        }
        string Replica(TestNode node)
        {
            var file = Assert.Single(store.GetJob(made)!.Result!.Artifacts!);
            return Path.Combine(Path.GetDirectoryName(node.Services.GetRequiredService<NodeDatabase>().Path)!,
                "artifacts", file.Id.ToString("N"));
        }
        if (producer == "replicated")
        {
            // L2-287 AC7: a live peer can become unreachable between announcements.
            var path = Replica(a);
            await TestNode.Eventually(() => File.Exists(path), time, 30000);
            network.DropWhen = (from, to) => from == "worker" && to == "owner";
        }
        if (producer == "changed")
        {
            // Damage every source, including the library copy that can now satisfy a live producer.
            using var db = b.Services.GetRequiredService<NodeDatabase>().Open();
            NodeDatabase.Execute(db, "UPDATE job_artifacts SET content = zeroblob(length(content))");
            foreach (var node in new[] { a, b })
            {
                var path = Replica(node);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, new byte["from Job 1".Length]);
            }
        }
        if (producer == "gone")
        {
            await b.KillAsync();
            if (File.Exists(Replica(a))) File.Delete(Replica(a)); // explicitly exercise the missing-replica path
        }
        (await owner.PostAsync($"/api/workflows/{run}/pauses/2/continue", null)).EnsureSuccessStatusCode();
        await Until(producer is "changed" or "gone" ? "Failed" : "Succeeded");
        if (producer is "changed" or "gone")
        {
            var job = store.GetJob(detail["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == 3)!["jobId"]!.GetValue<Guid>())!;
            Assert.Contains("\"Job 1\"", job.Result!.Summary);
            Assert.Equal("inputs", job.Cause);
            Assert.DoesNotContain(seen, s => s.Prompt.EndsWith("Step 3."));
        }
        else Assert.Equal(["from Job 1"], Of(seen, 3).Files.Values);
        if (producer == "replicated")
        {
            Assert.DoesNotContain(a.Logs.Messages, m => m.Contains("Could not get artifact"));
            Assert.Contains(a.Logs.Messages, m => m.Contains("Preparation phase inputs"));
        }
        if (producer == "remote-consumer")
        {
            var child = detail["jobs"]!.AsArray().Single(j => j!["cardId"]!.GetValue<int>() == 3)!["jobId"]!.GetValue<Guid>();
            Assert.Equal(b.Services.GetRequiredService<LocalLedger>().NodeId, store.GetJob(child)!.Node);
        }
        if (local) Assert.Null(b.Services.GetRequiredService<LedgerStore>().GetJob(made));
    }
}
