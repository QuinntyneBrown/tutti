using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Node.Agents;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance.Support;

/// <summary>A node in a factory that takes jobs with scripted agents on a clock the test moves (L1-032).</summary>
public sealed class WorkingNode : IAsyncDisposable
{
    private const string Url = "/api/workflows";
    private static readonly FactoryMembership Factory = new(Guid.NewGuid(), "Studio", new byte[32]);

    public required TestNode Node { get; init; }
    public required HttpClient Client { get; init; }
    public FakeAgentRunner Agent => Node.Services.GetRequiredService<FakeAgentRunner>();
    public FakeTimeProvider Time => Node.Services.GetRequiredService<FakeTimeProvider>();
    public LedgerStore Ledger => Node.Services.GetRequiredService<LedgerStore>();
    public AgentRegistry Agents => Node.Services.GetRequiredService<AgentRegistry>();

    /// <param name="data">An existing data folder, to simulate a restart.</param>
    public static async Task<WorkingNode> StartAsync(string? data = null, bool accepting = true, Action<TestNode>? setup = null, params string[] agents)
    {
        var node = data is null ? new TestNode() : TestNode.WithData(data);
        setup?.Invoke(node);
        node.JoinFactory(Factory);
        var working = new WorkingNode { Node = node, Client = await node.CreateSessionClientAsync() };
        await working.InstallAsync(agents.Length == 0 ? ["claude"] : agents);
        working.Agent.Script = Answers("TUTTI_OK\ndone");
        if (accepting) await working.SetAsync(new { accepting = true });
        return working;
    }

    public ValueTask DisposeAsync() => Node.DisposeAsync();

    public async Task SetAsync(object settings)
    {
        var response = await Client.PutAsJsonAsync("/api/node/settings", settings);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    /// <summary>Puts only these fake agent executables on the fake PATH.</summary>
    public async Task InstallAsync(params string[] names)
    {
        var bin = Directory.CreateTempSubdirectory("tutti-bin-").FullName;
        foreach (var name in names.Append("git"))
            File.WriteAllText(Path.Combine(bin, OperatingSystem.IsWindows() ? name + ".exe" : name), "");
        Node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = bin;
        await Agents.ProbeAllAsync(CancellationToken.None);
    }

    /// <summary>An agent that writes this answer file and exits.</summary>
    public static Func<AgentRunRequest, CancellationToken, Task<(IReadOnlyList<string>, AgentRunResult)>> Answers(string? text, int exit = 0,
        string output = "done") => (request, _) =>
        {
            if (text is not null) File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, text);
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([output], new AgentRunResult(exit, false)));
        };

    public static JsonObject Card(int id, params int[] after) => new()
    {
        ["id"] = id, ["title"] = $"Job {id}", ["kind"] = "review", ["prompt"] = $"Step {id}.",
        ["x"] = id * 20, ["y"] = 44, ["after"] = new JsonArray(after.Select(i => (JsonNode)i).ToArray()),
    };

    public static JsonObject Definition(params JsonObject[] cards) => new() { ["title"] = "Invoice export", ["cards"] = new JsonArray(cards) };

    public Task<Guid> RunAsync(params JsonObject[] cards) => RunDefinitionAsync(Definition(cards));

    public async Task<Guid> RunDefinitionAsync(JsonObject definition)
    {
        var id = Guid.NewGuid();
        var response = await Client.PostAsJsonAsync(Url, new JsonObject { ["id"] = id, ["definition"] = definition });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return id;
    }

    public async Task<JsonObject> GetAsync(string path) => (await Client.GetFromJsonAsync<JsonObject>(path))!;
    public Task<JsonObject> RunDetailAsync(Guid run) => GetAsync($"{Url}/{run}");

    public async Task PostAsync(string path, object? body = null)
    {
        var response = await Client.PostAsJsonAsync(path, body ?? new { });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    public async Task<JobState> JobAsync(Guid run, int card) => Ledger.GetJob((await RunDetailAsync(run))["jobs"]!.AsArray()
        .Single(j => j!["cardId"]!.GetValue<int>() == card)!["jobId"]!.GetValue<Guid>())!;

    /// <summary>Waits for a run's status, moving the clock on by <paramref name="step"/> per look.</summary>
    public async Task UntilAsync(Guid run, string status, TimeSpan? step = null)
    {
        var seen = "";
        try { await EventuallyAsync(async () => (seen = (await RunDetailAsync(run))["status"]!.GetValue<string>()) == status, step); }
        catch (TimeoutException) { throw new TimeoutException($"The run is {seen}, not {status}."); }
    }

    public Task EventuallyAsync(Func<bool> condition, TimeSpan? step = null) => EventuallyAsync(() => Task.FromResult(condition()), step);

    public async Task EventuallyAsync(Func<Task<bool>> condition, TimeSpan? step = null)
    {
        for (var deadline = DateTime.UtcNow.AddSeconds(15); !await condition();)
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Condition not met in time.");
            await Task.Delay(15);
            Time.Advance(step ?? TimeSpan.FromMilliseconds(500));
        }
    }
}
