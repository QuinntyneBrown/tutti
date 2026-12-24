// Traces to: L2-053 AC1 (structured JSON logs, rolling daily, kept 14 days)
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class StructuredLogTests
{
    private static string LogFolder(TestNode node) => Path.Combine(node.DataDirectory, "logs");

    /// <summary>Every line of every log file, parsed; each line must be one JSON object.</summary>
    private static List<JsonElement> Lines(TestNode node) =>
        [.. Directory.GetFiles(LogFolder(node), "tutti-*.jsonl").Order()
            .SelectMany(f => { using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var r = new StreamReader(s); return r.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries); })
            .Select(l => JsonDocument.Parse(l).RootElement.Clone())];

    private static string? Text(JsonElement line, string name) => line.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    // L2-053 AC1: filtering the logs by a job's ID finds its claim, start, the agent's exit code and its completion.
    [Fact]
    public async Task One_job_can_be_followed_through_the_logs_by_its_id()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
            Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["it broke"], new AgentRunResult(3, false)));
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "implement", ["title"] = "Logged", ["prompt"] = $"Log me {Guid.NewGuid()}", ["maxAttempts"] = 1 });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var store = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(id)?.Status.IsTerminal() == true);

        var nodeId = node.Services.GetRequiredService<LocalLedger>().NodeId.ToString();
        List<string> story = [];
        await TestNode.Eventually(() =>
        {
            story = [.. Lines(node).Where(l => Text(l, "jobId") == id.ToString()).Select(l => Text(l, "message")!)];
            return story.Any(m => m.Contains("failed"));
        });
        Assert.Contains(story, m => m.Contains("claimed"));
        Assert.Contains(story, m => m.Contains("starting agent"));
        Assert.Contains(story, m => m.Contains("exited with code 3"));
        Assert.Contains(story, m => m.Contains("failed") && m.Contains("exit code 3"));

        foreach (var line in Lines(node))
        {
            Assert.NotNull(Text(line, "timestamp"));
            Assert.NotNull(Text(line, "level"));
            Assert.NotNull(Text(line, "category"));
        }
        Assert.All(Lines(node).Where(l => Text(l, "jobId") == id.ToString()), l => Assert.Equal(nodeId, Text(l, "nodeId")));
    }

    [Fact]
    public async Task Peer_ids_have_their_own_field_and_secrets_are_redacted()
    {
        await using var node = new TestNode();
        _ = node.Services.GetRequiredService<LedgerStore>();
        var logger = node.Services.GetRequiredService<ILogger<StructuredLogTests>>();
        var peer = Guid.NewGuid();
        var token = "ghp_" + new string('a', 36);

        logger.LogWarning("Peer {PeerId} sent {Token}", peer, token);

        await TestNode.Eventually(() => Lines(node).Any(l => Text(l, "peerId") == peer.ToString()));
        var line = Lines(node).Single(l => Text(l, "peerId") == peer.ToString());
        Assert.Equal("Warning", Text(line, "level"));
        Assert.Equal(typeof(StructuredLogTests).FullName, Text(line, "category"));
        Assert.DoesNotContain(token, line.GetRawText());
        Assert.Contains("[REDACTED]", Text(line, "message"));
    }

    // L2-053: one file per day (UTC), and files older than 14 days are deleted.
    [Fact]
    public async Task Logs_roll_daily_and_are_kept_14_days()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));
        await using var node = new TestNode().OnNetwork(new SimulatedNetwork(time, seed: 76), time, "a");
        Directory.CreateDirectory(LogFolder(node));
        var old = Path.Combine(LogFolder(node), "tutti-20260224.jsonl");   // 15 days before the next day
        var recent = Path.Combine(LogFolder(node), "tutti-20260226.jsonl"); // 13 days before it
        File.WriteAllText(old, "");
        File.WriteAllText(recent, "");
        _ = node.Services.GetRequiredService<LedgerStore>();
        var logger = node.Services.GetRequiredService<ILogger<StructuredLogTests>>();

        logger.LogInformation("First day");
        await TestNode.Eventually(() => File.Exists(Path.Combine(LogFolder(node), "tutti-20260310.jsonl")));

        time.Advance(TimeSpan.FromDays(1));
        logger.LogInformation("Second day");
        await TestNode.Eventually(() => File.Exists(Path.Combine(LogFolder(node), "tutti-20260311.jsonl")));
        await TestNode.Eventually(() => !File.Exists(old));

        Assert.True(File.Exists(recent));
        Assert.Contains(Lines(node), l => Text(l, "message") == "Second day" && Text(l, "timestamp")!.StartsWith("2026-03-11"));
    }
}
