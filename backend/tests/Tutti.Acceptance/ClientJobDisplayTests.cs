// Traces to: L2-063, L2-061, L2-036, L2-038
using System.Net;
using System.Net.Http.Headers;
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
using Tutti.Node.Storage;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>The jobs list and the job carry the client that sent each job, for the Jobs page and the job's page (L2-063).</summary>
public sealed class ClientJobDisplayTests : IAsyncDisposable
{
    private readonly TestNode _node = new();

    public ValueTask DisposeAsync() => _node.DisposeAsync();

    internal static async Task<(HttpClient Http, Guid Id)> ClientAsync(TestNode node, string name, params string[] origins)
    {
        var session = await node.CreateSessionClientAsync();
        var created = await (await session.PostAsJsonAsync("/api/client-tokens", new { name })).Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        if (origins.Length > 0)
        {
            // Web origins have no API until issue 107; a token that has them makes its jobs "web app" jobs (L2-062).
            using var connection = node.Services.GetRequiredService<NodeDatabase>().Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE client_tokens SET allowed_origins = $origins WHERE id = $id;";
            command.Parameters.AddWithValue("$origins", JsonSerializer.Serialize(origins));
            command.Parameters.AddWithValue("$id", id.ToString());
            command.ExecuteNonQuery();
        }
        var http = node.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", created.GetProperty("token").GetString());
        return (http, id);
    }

    internal static JsonObject Draft() => new()
    {
        ["kind"] = "implement",
        ["title"] = "Export invoices",
        ["prompt"] = $"Export the invoices {Guid.NewGuid()}",
    };

    internal static async Task<Guid> SubmitAsync(HttpClient http, JsonObject? draft = null)
    {
        var response = await http.PostAsJsonAsync("/api/jobs", draft ?? Draft());
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    internal static async Task<JsonElement> RowAsync(HttpClient owner, Guid id)
    {
        var page = await owner.GetFromJsonAsync<JsonElement>("/api/jobs");
        return page.GetProperty("items").EnumerateArray().Single(j => j.GetProperty("jobId").GetGuid() == id);
    }

    private JobState? Job(Guid id) => _node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    // L2-063 AC1 (this computer): the Jobs page's row has the client, so it can show its icon and name before the repository.
    [Fact]
    public async Task The_jobs_list_carries_the_client_of_each_job()
    {
        var (bot, botId) = await ClientAsync(_node, "Invoice bot");
        var fromBot = await SubmitAsync(bot);
        var owner = await _node.CreateSessionClientAsync();
        var fromUi = await SubmitAsync(owner);

        var row = await RowAsync(owner, fromBot);
        var client = row.GetProperty("client");
        Assert.Equal(botId, client.GetProperty("id").GetGuid());
        Assert.Equal("Invoice bot", client.GetProperty("name").GetString());
        Assert.Equal("cli", client.GetProperty("kind").GetString());
        Assert.False((await RowAsync(owner, fromUi)).TryGetProperty("client", out _));
    }

    // L2-063 AC2: a token with a web origin sends "web app" jobs; a UI job says which computer queued it.
    [Fact]
    public async Task A_job_says_whether_a_command_line_or_a_web_app_or_the_tutti_app_sent_it()
    {
        var (bot, _) = await ClientAsync(_node, "Invoice bot");
        var (phone, _) = await ClientAsync(_node, "Phone app", "https://phone.local:5173");
        var owner = await _node.CreateSessionClientAsync();
        var cli = await SubmitAsync(bot);
        var web = await SubmitAsync(phone);
        var ui = await SubmitAsync(owner);

        var cliJob = await owner.GetFromJsonAsync<JsonElement>($"/api/jobs/{cli}");
        var webJob = await owner.GetFromJsonAsync<JsonElement>($"/api/jobs/{web}");
        var uiJob = await owner.GetFromJsonAsync<JsonElement>($"/api/jobs/{ui}");

        Assert.Equal("cli", cliJob.GetProperty("client").GetProperty("kind").GetString());
        Assert.Equal("web", webJob.GetProperty("client").GetProperty("kind").GetString());
        Assert.Equal("Phone app", webJob.GetProperty("client").GetProperty("name").GetString());
        Assert.Equal("web", (await RowAsync(owner, web)).GetProperty("client").GetProperty("kind").GetString());
        Assert.False(uiJob.TryGetProperty("client", out _));
        var nodeId = (await owner.GetFromJsonAsync<JsonElement>("/api/node")).GetProperty("nodeId").GetGuid();
        Assert.Equal(nodeId, uiJob.GetProperty("createdBy").GetGuid());
    }

    // L2-063 AC3: renaming the token later doesn't change what the job says sent it.
    [Fact]
    public async Task A_renamed_client_still_shows_its_old_name_on_jobs_it_sent()
    {
        var (bot, botId) = await ClientAsync(_node, "Invoice bot");
        var id = await SubmitAsync(bot);
        var owner = await _node.CreateSessionClientAsync();
        (await owner.PatchAsJsonAsync($"/api/client-tokens/{botId}", new { name = "Billing bot" })).EnsureSuccessStatusCode();

        Assert.Equal("Invoice bot", (await RowAsync(owner, id)).GetProperty("client").GetProperty("name").GetString());
        Assert.Equal("Invoice bot", (await owner.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}")).GetProperty("client").GetProperty("name").GetString());
    }

    // L2-061 AC4: revoking a token doesn't stop the job it sent; the Jobs page still names the client.
    [Fact]
    public async Task A_running_job_from_a_revoked_client_runs_to_its_end()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _node.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, _) =>
        {
            await release.Task;
            return (["done"], new AgentRunResult(0, false));
        };
        await _node.InstallFakeAgentAsync();
        var (bot, botId) = await ClientAsync(_node, "Invoice bot");
        var id = await SubmitAsync(bot);
        await TestNode.Eventually(() => Job(id)?.Status == JobStatus.Running);
        var owner = await _node.CreateSessionClientAsync();

        (await owner.DeleteAsync($"/api/client-tokens/{botId}")).EnsureSuccessStatusCode();
        Assert.Equal(JobStatus.Running, Job(id)!.Status);
        release.SetResult();

        await TestNode.Eventually(() => Job(id)?.Status == JobStatus.Succeeded);
        var row = await RowAsync(owner, id);
        Assert.Equal("Succeeded", row.GetProperty("status").GetString());
        Assert.Equal("Invoice bot", row.GetProperty("client").GetProperty("name").GetString());
    }
}

/// <summary>L2-063 AC1 on a peer: another computer's Jobs page names the client too.</summary>
public sealed class ClientJobDisplayReplicationTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public ClientJobDisplayReplicationTests() => _network = new SimulatedNetwork(_time, seed: 63);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes) await node.DisposeAsync();
    }

    private TestNode Node(string name)
    {
        var node = new TestNode().OnNetwork(_network, _time, name).JoinFactory(Studio);
        _nodes.Add(node);
        return node;
    }

    private async Task Drive(Func<bool> condition, int maxMs = 30_000)
    {
        var moved = 0;
        while (!condition())
        {
            await Task.Delay(100);
            if (condition()) break;
            _time.Advance(TimeSpan.FromMilliseconds(20));
            moved += 20;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
        }
    }

    [Fact]
    public async Task A_peers_jobs_list_names_the_client_that_sent_the_job()
    {
        var a = Node("a");
        var b = Node("b");
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)
            && b.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online));
        var (bot, botId) = await ClientJobDisplayTests.ClientAsync(a, "Invoice bot");
        var id = await ClientJobDisplayTests.SubmitAsync(bot);
        await Drive(() => b.Services.GetRequiredService<LedgerStore>().GetJob(id) is not null);

        var row = await ClientJobDisplayTests.RowAsync(await b.CreateSessionClientAsync(), id);

        var client = row.GetProperty("client");
        Assert.Equal(botId, client.GetProperty("id").GetGuid());
        Assert.Equal("Invoice bot", client.GetProperty("name").GetString());
        Assert.Equal("cli", client.GetProperty("kind").GetString());
    }
}
