// Traces to: L2-072 (AC1-AC3; AC4 with a browser is in JobEventStreamBrowserTests)
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>A client that reconnects with its last event id gets every event after it exactly once (L2-072).</summary>
public sealed class JobEventStreamResumeTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    private readonly List<IDisposable> _open = [];
    private TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async ValueTask DisposeAsync()
    {
        foreach (var d in _open) d.Dispose();
        await _node.DisposeAsync();
    }

    private LedgerStore Store => _node.Services.GetRequiredService<LedgerStore>();
    private OutputLog Log => _node.Services.GetRequiredService<OutputLog>();

    /// <summary>The agent writes <paramref name="before"/> lines, waits for the gate, then writes <paramref name="after"/> more.</summary>
    private void Agent(int before, int after)
    {
        _node.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, ct) =>
        {
            for (var i = 1; i <= before; i++) await write($"line {i}");
            await _gate.Task.WaitAsync(ct);
            for (var i = before + 1; i <= before + after; i++) await write($"line {i}");
            return new AgentRunResult(0, false);
        };
    }

    private async Task SetAcceptingAsync(bool accepting) =>
        (await (await _node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = accepting }))
        .EnsureSuccessStatusCode();

    private async Task<(HttpClient Bot, Guid Id)> JobAsync()
    {
        await _node.InstallFakeAgentAsync();
        var (token, _) = await JobEventStreamTests.TokenAsync(_node, "Invoice bot");
        var bot = JobEventStreamTests.Bearer(_node, token);
        return (bot, await JobEventStreamTests.SubmitAsync(bot));
    }

    private async Task<(HttpResponseMessage Response, SseReader Reader)> OpenAsync(HttpClient http, string url, string? lastEventId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        if (lastEventId is not null) request.Headers.Add("Last-Event-ID", lastEventId);
        var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        var reader = new SseReader(await response.Content.ReadAsStreamAsync());
        _open.Add(reader);
        _open.Add(response);
        return (response, reader);
    }

    /// <summary>Event names, with output events as their line, until <paramref name="until"/> or <c>end</c>.</summary>
    private static async Task<List<string>> ReadAsync(SseReader reader, int count = int.MaxValue)
    {
        var seen = new List<string>();
        while (seen.Count < count && seen.LastOrDefault() != "end")
        {
            var (name, data) = await reader.NextAsync();
            if (name.StartsWith(':')) continue;
            seen.Add(name == "output" ? JsonDocument.Parse(data).RootElement.GetProperty("line").GetString()!
                : name == "status" ? "status " + JsonDocument.Parse(data).RootElement.GetProperty("status").GetString()
                : name);
        }
        return seen;
    }

    // L2-072 AC1: away while the job started and wrote 50 lines: exactly those 51 events, in order.
    [Fact]
    public async Task Reconnecting_gets_exactly_the_events_missed()
    {
        Agent(before: 50, after: 0);
        await SetAcceptingAsync(false);
        var (bot, id) = await JobAsync();
        var (first, stream) = await OpenAsync(bot, $"/api/jobs/{id}/events");
        Assert.Equal(["status Queued"], await ReadAsync(stream, 1));
        Assert.Equal(2000, stream.Retry);
        var last = stream.Id!;
        first.Dispose();

        await SetAcceptingAsync(true);
        await TestNode.Eventually(() => Log.Read(id).Count == 50);
        var (_, resumed) = await OpenAsync(bot, $"/api/jobs/{id}/events", lastEventId: last);

        var missed = await ReadAsync(resumed, 51);
        Assert.Equal(["status Running", .. Enumerable.Range(1, 50).Select(i => $"line {i}")], missed);
        _gate.SetResult();
        Assert.Equal(["status Succeeded", "end"], await ReadAsync(resumed));
    }

    // L2-072 AC2: the job finished while the client was away: the missed lines, the final status and end.
    [Fact]
    public async Task Reconnecting_after_the_job_finished_gets_the_rest_and_end()
    {
        Agent(before: 10, after: 5);
        var (bot, id) = await JobAsync();
        await TestNode.Eventually(() => Log.Read(id).Count == 10);
        var (first, stream) = await OpenAsync(bot, $"/api/jobs/{id}/events");
        Assert.Equal(["status Running", .. Enumerable.Range(1, 10).Select(i => $"line {i}")], await ReadAsync(stream, 11));
        var last = stream.Id!;
        first.Dispose();

        _gate.SetResult();
        await TestNode.Eventually(() => Store.GetJob(id)?.Status == JobStatus.Succeeded);
        var (_, resumed) = await OpenAsync(bot, $"/api/jobs/{id}/events?lastEventId={Uri.EscapeDataString(last)}");

        Assert.Equal([.. Enumerable.Range(11, 5).Select(i => $"line {i}"), "status Succeeded", "end"], await ReadAsync(resumed));
    }

    // L2-072 AC3: an id that is not one: reset, then the whole stream from the start.
    [Theory]
    [InlineData("garbage")]
    [InlineData("1-2")]
    [InlineData("9223372036854775807-0-0")]
    [InlineData("1-0-0")]
    [InlineData("99999999999999999999-0-0")]
    [InlineData("5-0-9")]
    public async Task An_unknown_place_resets_the_stream(string lastEventId)
    {
        Agent(before: 3, after: 0);
        var (bot, id) = await JobAsync();
        await TestNode.Eventually(() => Log.Read(id).Count == 3);

        var (_, stream) = await OpenAsync(bot, $"/api/jobs/{id}/events", lastEventId);

        Assert.Equal(["reset", "status Running", "line 1", "line 2", "line 3"], await ReadAsync(stream, 5));
    }

    // L2-072 AC3: an id that points past the output recorded here: reset.
    [Fact]
    public async Task A_place_past_the_recorded_output_resets_the_stream()
    {
        Agent(before: 3, after: 0);
        var (bot, id) = await JobAsync();
        await TestNode.Eventually(() => Log.Read(id).Count == 3);
        var (first, stream) = await OpenAsync(bot, $"/api/jobs/{id}/events");
        await ReadAsync(stream, 4);
        var parts = stream.Id!.Split('-');
        first.Dispose();

        var (_, resumed) = await OpenAsync(bot, $"/api/jobs/{id}/events", $"{parts[0]}-40-{parts[2]}");

        Assert.Equal(["reset", "status Running", "line 1", "line 2", "line 3"], await ReadAsync(resumed, 5));
    }

    // L2-072: reconnecting with the id of the final event gives end and nothing else.
    [Fact]
    public async Task Reconnecting_after_end_gives_end_alone()
    {
        Agent(before: 2, after: 0);
        _gate.SetResult();
        var (bot, id) = await JobAsync();
        await TestNode.Eventually(() => Store.GetJob(id)?.Status == JobStatus.Succeeded);
        var (first, stream) = await OpenAsync(bot, $"/api/jobs/{id}/events");
        Assert.Equal(["line 1", "line 2", "status Succeeded", "end"], await ReadAsync(stream));
        var last = stream.Id!;
        first.Dispose();

        var (_, resumed) = await OpenAsync(bot, $"/api/jobs/{id}/events", last);

        Assert.Equal(["end"], await ReadAsync(resumed));
    }
}
