// Traces to: L2-067, L2-027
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
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>A client cancels the jobs it sent, and no others (slice 104).</summary>
public sealed class ClientCancelTests : IAsyncDisposable
{
    private readonly TestNode _node = new();

    public ValueTask DisposeAsync() => _node.DisposeAsync();

    /// <summary>A client named <paramref name="name"/>, signed in with its token only.</summary>
    internal static async Task<(HttpClient Http, Guid Id)> ClientAsync(TestNode node, string name)
    {
        var session = await node.CreateSessionClientAsync();
        var created = await (await session.PostAsJsonAsync("/api/client-tokens", new { name })).Content.ReadFromJsonAsync<JsonElement>();
        var http = node.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", created.GetProperty("token").GetString());
        return (http, created.GetProperty("id").GetGuid());
    }

    internal static async Task<Guid> SubmitAsync(HttpClient http)
    {
        var response = await http.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement", ["title"] = "Export invoices", ["prompt"] = $"Export the invoices {Guid.NewGuid()}",
        });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private JobState Job(Guid id) => _node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    // L2-067: a client cancels its own queued job; the job records the client as the one who cancelled it.
    [Fact]
    public async Task A_client_cancels_its_own_queued_job()
    {
        var (bot, botId) = await ClientAsync(_node, "Invoice bot");
        var id = await SubmitAsync(bot);

        var response = await bot.PostAsync($"/api/jobs/{id}/cancel", null);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("Cancelled", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        Assert.Equal(JobStatus.Cancelled, Job(id).Status);
        Assert.Equal(new JobClient(botId, "Invoice bot", ClientKind.Cli), Job(id).CancelledBy);
        var request = Assert.Single(_node.Services.GetRequiredService<LedgerStore>().EventsFor(id).OfType<JobCancelRequested>());
        Assert.Equal("Invoice bot", request.Client!.Name);
    }

    // L2-067 AC2: a job another client sent, or one queued in the app, answers 404 and does not change.
    [Fact]
    public async Task A_client_cannot_cancel_a_job_it_did_not_send()
    {
        var (bot, _) = await ClientAsync(_node, "Invoice bot");
        var (other, _) = await ClientAsync(_node, "Release bot");
        var theirs = await SubmitAsync(other);
        var session = await _node.CreateSessionClientAsync();
        var fromApp = (await (await session.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement", ["title"] = "From the app", ["prompt"] = $"App job {Guid.NewGuid()}",
        })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        foreach (var id in new[] { theirs, fromApp, Guid.NewGuid() })
        {
            var response = await bot.PostAsync($"/api/jobs/{id}/cancel", null);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        Assert.Equal(JobStatus.Queued, Job(theirs).Status);
        Assert.Equal(JobStatus.Queued, Job(fromApp).Status);
        Assert.False(Job(theirs).CancelRequested);
        Assert.Empty(_node.Services.GetRequiredService<LedgerStore>().EventsFor(fromApp).OfType<JobCancelRequested>());
    }

    // L2-067 AC3: a finished job of its own is a conflict.
    [Fact]
    public async Task Cancelling_its_own_succeeded_job_is_a_conflict()
    {
        await _node.InstallFakeAgentAsync();
        var (bot, _) = await ClientAsync(_node, "Invoice bot");
        var id = await SubmitAsync(bot);
        await TestNode.Eventually(() => Job(id).Status == JobStatus.Succeeded);

        var response = await bot.PostAsync($"/api/jobs/{id}/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(JobStatus.Succeeded, Job(id).Status);
    }

    // L2-067 AC4: the Jobs list carries who cancelled it, for the row's "Cancelled by Invoice bot".
    [Fact]
    public async Task The_jobs_list_says_which_client_cancelled_the_job()
    {
        var (bot, botId) = await ClientAsync(_node, "Invoice bot");
        var id = await SubmitAsync(bot);
        (await bot.PostAsync($"/api/jobs/{id}/cancel", null)).EnsureSuccessStatusCode();

        var session = await _node.CreateSessionClientAsync();
        var page = await session.GetFromJsonAsync<JsonElement>("/api/jobs?status=done");
        var row = page.GetProperty("items").EnumerateArray().Single(j => j.GetProperty("jobId").GetGuid() == id);
        Assert.Equal("Invoice bot", row.GetProperty("cancelledBy").GetProperty("name").GetString());
        Assert.Equal(botId, row.GetProperty("cancelledBy").GetProperty("id").GetGuid());
        var detail = await session.GetFromJsonAsync<JsonElement>($"/api/jobs/{id}");
        Assert.Equal("Invoice bot", detail.GetProperty("cancelledBy").GetProperty("name").GetString());
    }

    // L2-067: a cancel from the app records no client.
    [Fact]
    public async Task A_cancel_from_the_app_records_no_client()
    {
        var (bot, _) = await ClientAsync(_node, "Invoice bot");
        var id = await SubmitAsync(bot);

        var session = await _node.CreateSessionClientAsync();
        (await session.PostAsync($"/api/jobs/{id}/cancel", null)).EnsureSuccessStatusCode();

        Assert.Equal(JobStatus.Cancelled, Job(id).Status);
        Assert.Null(Job(id).CancelledBy);
    }

    // L2-062: retry stays an owner route.
    [Fact]
    public async Task A_client_cannot_retry()
    {
        var (bot, _) = await ClientAsync(_node, "Invoice bot");
        var id = await SubmitAsync(bot);
        (await bot.PostAsync($"/api/jobs/{id}/cancel", null)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await bot.PostAsync($"/api/jobs/{id}/retry", null)).StatusCode);
    }
}

/// <summary>L2-067 AC1: a client cancels its job running on a peer; it is Cancelled everywhere within 7 s.</summary>
public sealed class ClientCancelReplicationTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly SimulatedNetwork _network;
    private readonly List<TestNode> _nodes = [];
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    public ClientCancelReplicationTests() => _network = new SimulatedNetwork(_time, seed: 67);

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

    private async Task<T> Drive<T>(Task<T> task, int stepMs = 20, int maxMs = 30_000)
    {
        var moved = 0;
        while (!task.IsCompleted)
        {
            await Task.Delay(2);
            if (task.IsCompleted) break;
            _time.Advance(TimeSpan.FromMilliseconds(stepMs));
            moved += stepMs;
            if (moved > maxMs) throw new TimeoutException("Nothing happened in 30 s of node time.");
        }
        return await task;
    }

    private Task Drive(Func<bool> condition) => Drive(Task.Run(async () =>
    {
        while (!condition()) await Task.Delay(5);
        return true;
    }));

    private static JobState? JobOn(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id);

    [Fact]
    public async Task A_client_cancels_its_job_running_on_a_peer()
    {
        var a = Node("a");
        var b = Node("b");
        await Drive(() => a.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online)
            && b.Services.GetRequiredService<PeerTable>().Snapshot().Any(p => p.Status == PeerStatus.Online));
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        b.Services.GetRequiredService<FakeAgentRunner>().Script = async (_, ct) =>
        {
            try { await Task.Delay(Timeout.Infinite, ct); }
            catch (OperationCanceledException) { stopped.TrySetResult(); }
            return (["stopped"], new AgentRunResult(-1, false));
        };
        await b.InstallFakeAgentAsync();
        (await (await b.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).EnsureSuccessStatusCode();
        var (bot, botId) = await ClientCancelTests.ClientAsync(a, "Invoice bot");
        var id = await ClientCancelTests.SubmitAsync(bot);
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Running && b.Services.GetRequiredService<JobWorker>().RunningCount == 1);

        var asked = _time.GetUtcNow();
        var response = await bot.PostAsync($"/api/jobs/{id}/cancel", null);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        await Drive(() => JobOn(a, id)?.Status == JobStatus.Cancelled && JobOn(b, id)?.Status == JobStatus.Cancelled && stopped.Task.IsCompleted);
        Assert.True(_time.GetUtcNow() - asked < TimeSpan.FromSeconds(7), $"took {(_time.GetUtcNow() - asked).TotalMilliseconds} ms of node time");

        await Drive(() => b.Services.GetRequiredService<JobWorker>().RunningCount == 0);
        var expected = new JobClient(botId, "Invoice bot", ClientKind.Cli);
        Assert.Equal(expected, JobOn(a, id)!.CancelledBy);
        Assert.Equal(expected, JobOn(b, id)!.CancelledBy);
    }
}
