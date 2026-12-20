// Traces to: L2-074 (AC1-AC5; AC2 and AC6's Jobs row state; AC7's route)
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

/// <summary>Callbacks that get no 2xx are tried again after 30 s, 1 min, 2 min and 4 min (L2-074).</summary>
public sealed class CallbackRetryTests : IAsyncDisposable
{
    private TestNode _node = new();
    private readonly List<CallbackReceiver> _receivers = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var receiver in _receivers) await receiver.DisposeAsync();
        await _node.DisposeAsync();
    }

    private LedgerStore Store => _node.Services.GetRequiredService<LedgerStore>();
    private FakeTimeProvider Time => _node.Services.GetRequiredService<FakeTimeProvider>();

    private async Task<CallbackReceiver> ReceiverAsync(int port = 0)
    {
        var receiver = await CallbackReceiver.StartAsync(port);
        _receivers.Add(receiver);
        return receiver;
    }

    /// <summary>Sends a job with a callback to <paramref name="url"/> as Invoice bot, and waits for its first try.</summary>
    private async Task<(Guid Id, HttpClient Bot)> FinishedJobAsync(string url)
    {
        await _node.InstallFakeAgentAsync();
        var (token, _) = await JobEventStreamTests.TokenAsync(_node, "Invoice bot");
        var bot = JobEventStreamTests.Bearer(_node, token);
        var response = await bot.PostAsJsonAsync("/api/jobs", CallbackTests.Draft(url));
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await Tries(id, 1);
        return (id, bot);
    }

    private JobCallback Callback(Guid id) => Store.GetJob(id)!.Callback!;

    /// <summary>The job's row on the Jobs page, as the owner's GET /api/jobs gives it: its <c>callbackState</c>.</summary>
    private async Task<string?> RowCallbackState(Guid id)
    {
        var session = await _node.CreateSessionClientAsync();
        var page = await session.GetFromJsonAsync<JsonElement>("/api/jobs?limit=200");
        var row = page.GetProperty("items").EnumerateArray().Single(j => j.GetProperty("jobId").GetGuid() == id);
        return row.TryGetProperty("callbackState", out var state) ? state.GetString() : null;
    }

    private Task Tries(Guid id, int count) =>
        TestNode.Eventually(() => Store.GetJob(id)?.Callback?.Attempts.Count >= count, timeoutMs: 15_000);

    /// <summary>Moves the node's clock on, and waits for the try that falls due.</summary>
    private async Task AdvanceToTry(Guid id, TimeSpan by, int expected)
    {
        Time.Advance(by);
        await Tries(id, expected);
    }

    private static Func<HttpContext, Task> Answer(int status) => context =>
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    };

    // L2-074 AC1, AC5: down when the job ends, up a minute later: the next try gets through, with the same delivery id
    // as the failed tries and a fresh t and signature.
    [Fact]
    public async Task A_receiver_that_comes_back_gets_the_callback_with_the_same_delivery_id()
    {
        var receiver = await ReceiverAsync();
        receiver.Answer = Answer(StatusCodes.Status503ServiceUnavailable);
        var (id, _) = await FinishedJobAsync(receiver.Url());
        Assert.Equal(JobCallback.Retrying, Callback(id).State);
        Assert.Equal(5, Callback(id).MaxAttempts);
        Assert.Equal("retrying", await RowCallbackState(id));

        await AdvanceToTry(id, TimeSpan.FromSeconds(30), 2);
        Assert.Equal(JobCallback.Retrying, Callback(id).State);
        receiver.Answer = Answer(StatusCodes.Status200OK);
        await AdvanceToTry(id, TimeSpan.FromMinutes(1), 3);

        Assert.Equal(JobCallback.Sent, Callback(id).State);
        var requests = receiver.Requests.ToList();
        Assert.Equal(3, requests.Count);
        Assert.Single(requests.Select(r => r.Header("Tutti-Delivery")).Distinct());
        foreach (var request in requests)
            Assert.True(CallbackReceiver.Verifies(request.Header("Tutti-Signature"), request.Body, CallbackTests.Secret));
        Assert.Equal(3, requests.Select(r => CallbackReceiver.Time(r.Header("Tutti-Signature"))).Distinct().Count());
        Assert.Equal(["503 Service Unavailable", "503 Service Unavailable"], Callback(id).Attempts.Take(2).Select(a => a.Result));
    }

    // L2-074 AC1: a receiver that refused connections and then listens.
    [Fact]
    public async Task A_receiver_that_was_down_gets_the_callback_when_it_is_up()
    {
        var port = CallbackReceiver.FreePort();
        var (id, _) = await FinishedJobAsync($"http://127.0.0.1:{port}/hook");
        Assert.Equal("Connection refused", Callback(id).Attempts[0].Result);

        await AdvanceToTry(id, TimeSpan.FromSeconds(30), 2);
        var receiver = await ReceiverAsync(port);
        await AdvanceToTry(id, TimeSpan.FromMinutes(1), 3);

        Assert.Equal(JobCallback.Sent, Callback(id).State);
        Assert.Single(receiver.Requests);
    }

    // L2-074: a try is not made before its time.
    [Fact]
    public async Task No_try_is_made_before_its_time()
    {
        var receiver = await ReceiverAsync();
        receiver.Answer = Answer(StatusCodes.Status503ServiceUnavailable);
        var (id, _) = await FinishedJobAsync(receiver.Url());

        Time.Advance(TimeSpan.FromSeconds(29));
        await Task.Delay(300);

        Assert.Single(receiver.Requests);
        Assert.Single(Callback(id).Attempts);
        Assert.Equal(Callback(id).Attempts[0].At + TimeSpan.FromSeconds(30), Callback(id).NextAt);
    }

    // L2-074 AC2: five failed tries, then no more; the last error stays and the log warns with the job's ID.
    [Fact]
    public async Task Five_failed_tries_and_it_stops()
    {
        var receiver = await ReceiverAsync();
        receiver.Answer = Answer(StatusCodes.Status500InternalServerError);
        var (id, _) = await FinishedJobAsync(receiver.Url());

        await AdvanceToTry(id, TimeSpan.FromSeconds(30), 2);
        await AdvanceToTry(id, TimeSpan.FromMinutes(1), 3);
        await AdvanceToTry(id, TimeSpan.FromMinutes(2), 4);
        await AdvanceToTry(id, TimeSpan.FromMinutes(4), 5);
        await TestNode.Eventually(() => Callback(id).State == JobCallback.Failed);
        Time.Advance(TimeSpan.FromMinutes(30));
        await Task.Delay(300);

        Assert.Equal(5, receiver.Requests.Count);
        Assert.Equal("failed", await RowCallbackState(id));
        Assert.Equal("500 Internal Server Error", Callback(id).Attempts[^1].Result);
        Assert.Null(Callback(id).NextAt);
        Assert.Contains(_node.Logs.Messages, m => m.Contains(id.ToString(), StringComparison.Ordinal) && m.Contains("5 tries", StringComparison.Ordinal));
        var spacing = Callback(id).Attempts.Zip(Callback(id).Attempts.Skip(1), (a, b) => b.At - a.At).ToList();
        Assert.Equal([TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(4)], spacing);
    }

    // L2-074 AC3: 410 Gone stops the tries.
    [Fact]
    public async Task Gone_stops_the_tries()
    {
        var receiver = await ReceiverAsync();
        receiver.Answer = Answer(StatusCodes.Status410Gone);
        var (id, _) = await FinishedJobAsync(receiver.Url());

        Time.Advance(TimeSpan.FromMinutes(30));
        await Task.Delay(300);

        Assert.Single(receiver.Requests);
        Assert.Equal(JobCallback.Failed, Callback(id).State);
        Assert.Equal("410 Gone", Callback(id).Attempts[0].Result);
    }

    // L2-074 AC4: a pending callback goes on after a restart, at its planned time, with the same delivery id.
    [Fact]
    public async Task A_pending_callback_goes_on_after_a_restart()
    {
        var receiver = await ReceiverAsync();
        receiver.Answer = Answer(StatusCodes.Status503ServiceUnavailable);
        var (id, _) = await FinishedJobAsync(receiver.Url());
        var planned = Callback(id).NextAt!.Value;
        var data = _node.DataDirectory;
        await _node.DisposeAsync();

        _node = TestNode.WithData(data);
        var time = _node.Services.GetRequiredService<FakeTimeProvider>();
        time.SetUtcNow(planned - TimeSpan.FromSeconds(5));
        receiver.Answer = Answer(StatusCodes.Status200OK);
        await Task.Delay(300);
        Assert.Single(receiver.Requests);

        time.Advance(TimeSpan.FromSeconds(5));
        await TestNode.Eventually(() => Store.GetJob(id)?.Callback?.State == JobCallback.Sent, timeoutMs: 15_000);

        Assert.Equal(2, receiver.Requests.Count);
        Assert.Single(receiver.Requests.Select(r => r.Header("Tutti-Delivery")).Distinct());
    }

    // L2-074 AC7: the owner sends a failed callback again, once; a client token cannot.
    [Fact]
    public async Task The_owner_sends_a_failed_callback_again()
    {
        var receiver = await ReceiverAsync();
        receiver.Answer = Answer(StatusCodes.Status410Gone);
        var (id, bot) = await FinishedJobAsync(receiver.Url());
        await TestNode.Eventually(() => Callback(id).State == JobCallback.Failed);
        receiver.Answer = Answer(StatusCodes.Status200OK);

        Assert.Equal(HttpStatusCode.Forbidden, (await bot.PostAsync($"/api/jobs/{id}/callback/retry", null)).StatusCode);
        var session = await _node.CreateSessionClientAsync();
        var response = await session.PostAsync($"/api/jobs/{id}/callback/retry", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var callback = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("callback");
        Assert.Equal("sent", callback.GetProperty("state").GetString());
        Assert.Equal(2, callback.GetProperty("attempts").GetArrayLength());
        Assert.Matches(@"^200 OK in \d+ ms$", callback.GetProperty("attempts")[1].GetProperty("result").GetString());
        Assert.Equal(2, receiver.Requests.Count);
        Assert.Single(receiver.Requests.Select(r => r.Header("Tutti-Delivery")).Distinct());

        // Only a failed callback can be sent again.
        Assert.Equal(HttpStatusCode.Conflict, (await session.PostAsync($"/api/jobs/{id}/callback/retry", null)).StatusCode);
    }

    // L2-074 AC7: a job without a callback, or an unknown job, has none to send again.
    [Fact]
    public async Task There_is_nothing_to_send_again_without_a_callback()
    {
        await _node.InstallFakeAgentAsync();
        var session = await _node.CreateSessionClientAsync();
        var response = await session.PostAsJsonAsync("/api/jobs", new { kind = "implement", title = "No callback", prompt = $"p {Guid.NewGuid()}" });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();

        Assert.Equal(HttpStatusCode.Conflict, (await session.PostAsync($"/api/jobs/{id}/callback/retry", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await session.PostAsync($"/api/jobs/{Guid.NewGuid()}/callback/retry", null)).StatusCode);
    }
}
