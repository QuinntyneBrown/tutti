// Traces to: L2-019 AC2, L2-038 AC1 (jobs on this computer)
using System.Diagnostics;
using System.Net;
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

public class OutputStreamTests
{
    private static async Task<Guid> Submit(TestNode node)
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement",
            ["title"] = "Stream output",
            ["prompt"] = $"Print things {Guid.NewGuid()}",
        });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static JobState Job(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private static async Task<SseReader> OpenStreamAsync(TestNode node, Guid id)
    {
        var client = await node.CreateSessionClientAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/jobs/{id}/output");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        return new SseReader(await response.Content.ReadAsStreamAsync());
    }

    private static string[] Texts(string data) =>
        JsonDocument.Parse(data).RootElement.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("text").GetString()!).ToArray();

    // L2-038 AC1 (local): the stream starts with what was recorded, then each new line arrives promptly, then ends with the run.
    [Fact]
    public async Task Running_job_output_is_streamed_as_it_is_written()
    {
        await using var node = new TestNode();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        node.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, _) =>
        {
            await write("Cloned ledger at main");
            await gate.Task;
            await write("Running tests");
            return new AgentRunResult(0, false);
        };
        await node.InstallFakeAgentAsync();
        var id = await Submit(node);
        var log = node.Services.GetRequiredService<OutputLog>();
        await TestNode.Eventually(() => log.Read(id).Count == 1);

        using var stream = await OpenStreamAsync(node, id);
        var (name, data) = await stream.NextAsync();
        Assert.Equal("snapshot", name);
        Assert.Equal(["Cloned ledger at main"], Texts(data));
        var first = JsonDocument.Parse(data).RootElement.GetProperty("lines")[0];
        Assert.True(first.TryGetProperty("at", out var at) && at.GetDateTimeOffset() != default);

        var clock = Stopwatch.StartNew();
        gate.SetResult();
        (name, data) = await stream.NextAsync();
        Assert.True(clock.ElapsedMilliseconds < 2000, $"took {clock.ElapsedMilliseconds} ms");
        Assert.Equal("output", name);
        Assert.Equal(["Running tests"], Texts(data));

        Assert.Equal("end", (await stream.NextAsync()).Name);
        await TestNode.Eventually(() => Job(node, id).Status == JobStatus.Succeeded);
    }

    // A finished job's stream is its recorded output and then the end.
    [Fact]
    public async Task Finished_job_stream_sends_snapshot_then_end()
    {
        await using var node = new TestNode();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
            Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["one", "two"], new AgentRunResult(0, false)));
        await node.InstallFakeAgentAsync();
        var id = await Submit(node);
        await TestNode.Eventually(() => Job(node, id).Status.IsTerminal());

        using var stream = await OpenStreamAsync(node, id);
        var (name, data) = await stream.NextAsync();
        Assert.Equal("snapshot", name);
        Assert.Equal(["one", "two"], Texts(data));
        Assert.Equal("end", (await stream.NextAsync()).Name);
    }

    [Fact]
    public async Task Unknown_job_output_is_not_found()
    {
        await using var node = new TestNode();
        var client = await node.CreateSessionClientAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/jobs/{Guid.NewGuid()}/output");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(request)).StatusCode);
    }

    // L2-019 AC2: past 10 MiB the oldest output is dropped and the log starts with "Output truncated".
    [Fact]
    public async Task Output_past_10_MiB_drops_the_oldest_lines()
    {
        await using var node = new TestNode();
        var line = new string('x', 1000);
        var count = 11 * 1024; // about 11 MiB of text
        node.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, _) =>
        {
            for (var i = 0; i < count; i++) await write($"{i:00000} {line}");
            return new AgentRunResult(0, false);
        };
        await node.InstallFakeAgentAsync();
        var id = await Submit(node);
        await TestNode.Eventually(() => Job(node, id).Status.IsTerminal(), timeoutMs: 30000);

        var log = node.Services.GetRequiredService<OutputLog>();
        Assert.True(new FileInfo(log.PathFor(id)).Length <= OutputLog.MaxBytes);
        var text = await node.CreateClient().GetStringAsync($"/api/jobs/{id}/output");
        var lines = text.TrimEnd('\n').Split('\n');
        Assert.Equal(OutputLog.TruncatedMarker, lines[0]);
        Assert.StartsWith($"{count - 1:00000} ", lines[^1]);
        Assert.DoesNotContain(lines, l => l.StartsWith("00000 "));
    }

    // L2-019: output logs are kept for 7 days.
    [Fact]
    public async Task Logs_older_than_7_days_are_deleted()
    {
        await using var node = new TestNode();
        var log = node.Services.GetRequiredService<OutputLog>();
        Guid old = Guid.NewGuid(), recent = Guid.NewGuid();
        log.Append(old, "old");
        log.Append(recent, "recent");
        var now = DateTimeOffset.UtcNow;
        File.SetLastWriteTimeUtc(log.PathFor(old), now.AddDays(-8).UtcDateTime);
        File.SetLastWriteTimeUtc(log.PathFor(recent), now.AddDays(-6).UtcDateTime);

        Assert.Equal(1, log.Sweep(now));

        Assert.False(File.Exists(log.PathFor(old)));
        Assert.True(File.Exists(log.PathFor(recent)));
    }
}
