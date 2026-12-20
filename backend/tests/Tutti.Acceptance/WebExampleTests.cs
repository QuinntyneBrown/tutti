// Traces to: L2-088 (AC1, AC2, AC3, AC4: the web app example)
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;

namespace Tutti.Acceptance;

/// <summary>
/// Uses <c>docs/client-api/examples/web/</c> in headless Chromium, through the frontend's Playwright, from an origin the
/// token allows, against a node behind the gateway (<c>Browser/web-example.mjs</c> drives the page).
/// </summary>
[Collection(nameof(Examples))]
public sealed class WebExampleTests : IAsyncDisposable
{
    internal static readonly string Example = Path.Combine(DocsNode.RepoRoot(), "docs", "client-api", "examples", "web");
    private DocsNode? _docs;

    public async ValueTask DisposeAsync()
    {
        if (_docs is not null) await _docs.DisposeAsync();
    }

    private static async Task<JsonElement> ReportAsync(ExampleProcess browser, string type, int seconds = 60)
    {
        var line = await browser.WaitForLineAsync(l => l.StartsWith('{') && l.Contains($"\"type\":\"{type}\"", StringComparison.Ordinal),
            TimeSpan.FromSeconds(seconds));
        return JsonDocument.Parse(line).RootElement.Clone();
    }

    // L2-088 AC1, AC2, AC3, AC4
    [Fact]
    public async Task The_web_app_sends_follows_reloads_and_cancels_from_an_allowed_origin()
    {
        var root = DocsNode.RepoRoot();
        Assert.True(Directory.Exists(Path.Combine(root, "frontend", "node_modules", "@axe-core", "playwright")),
            "Run npm install in frontend: this test drives Chromium through its Playwright and axe.");
        _docs = await DocsNode.StartAsync();
        var docs = _docs;
        var (token, tokenId) = await docs.TokenAsync("Phone app");
        await using var relay = new TcpRelay(new Uri(docs.Url).Port);

        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        docs.Agent.Streaming = async (request, write, ct) =>
        {
            await write("line 1");
            await release.Task.WaitAsync(ct);
            await write("line 2");
            await write("line 3");
            File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, "Three lines printed.");
            return new AgentRunResult(0, false);
        };

        await using var browser = ExampleProcess.Start("node",
            [Path.Combine(root, "backend", "tests", "Tutti.Acceptance", "Browser", "web-example.mjs"),
             Path.Combine(root, "frontend", "package.json"), Example, $"https://localhost:{relay.Port}"],
            new Dictionary<string, string> { ["TUTTI_TOKEN"] = token }, root);

        var origin = (await ReportAsync(browser, "ready")).GetProperty("origin").GetString()!;
        var owner = await docs.Node.CreateSessionClientAsync();
        (await owner.PatchAsJsonAsync($"/api/client-tokens/{tokenId}", new { allowedOrigins = new[] { origin } })).EnsureSuccessStatusCode();
        await browser.WriteLineAsync("go");

        // AC1, AC3: the first line shows live; the stream is cut; the rest shows once, then the output.
        await ReportAsync(browser, "line1");
        var connections = relay.Accepted;
        Assert.True(relay.Cut() > 0, "The page had no open stream to cut.");
        release.SetResult();
        await browser.WriteLineAsync("go");
        var done = await ReportAsync(browser, "done");
        Assert.Equal(["line 1", "line 2", "line 3"], done.GetProperty("lines").EnumerateArray().Select(l => l.GetString()));
        Assert.Equal("Three lines printed.", done.GetProperty("result").GetString());
        Assert.Equal("Succeeded", done.GetProperty("status").GetString());
        Assert.True(relay.Accepted > connections, "The page never connected again.");

        // AC2
        var reloaded = await ReportAsync(browser, "reloaded");
        Assert.Contains(reloaded.GetProperty("jobs").EnumerateArray(),
            j => j.GetProperty("title").GetString() == "Print three lines" && j.GetProperty("status").GetString() == "Succeeded");

        // AC4
        var a11y = await ReportAsync(browser, "a11y", seconds: 120);
        foreach (var result in a11y.GetProperty("results").EnumerateArray())
        {
            var at = $"{result.GetProperty("width").GetInt32()} px, {result.GetProperty("scheme").GetString()}";
            Assert.False(result.GetProperty("sideways").GetBoolean(), $"The page scrolls sideways at {at}.");
            Assert.True(result.GetProperty("violations").GetArrayLength() == 0, $"axe at {at}: {result.GetProperty("violations")}");
            Assert.True(result.GetProperty("unreachable").GetArrayLength() == 0, $"Not reachable by Tab at {at}: {result.GetProperty("unreachable")}");
        }

        // Cancel a queued job.
        await WaitingReasonTests.SetAsync(docs.Node, new JsonObject { ["accepting"] = false });
        await browser.WriteLineAsync("go");
        var cancelled = await ReportAsync(browser, "cancelled");
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        using var bot = docs.Client(token);
        var page = (await bot.GetFromJsonAsync<JsonObject>("/api/jobs?status=cancelled"))!["items"]!.AsArray();
        var waited = Assert.Single(page, j => j!["title"]!.GetValue<string>() == "Wait for me")!["jobId"]!.GetValue<Guid>();
        var store = docs.Node.Services.GetRequiredService<LedgerStore>();
        Assert.Equal(tokenId, store.GetJob(waited)!.CancelledBy?.Id);

        var exit = await browser.ExitedAsync(TimeSpan.FromSeconds(30));
        Assert.True(exit.Exit == 0, exit.Err);
    }

    // L2-088: the reference describes the web app's files.
    [Fact]
    public void The_reference_describes_the_web_app()
    {
        var reference = File.ReadAllText(Path.Combine(DocsNode.RepoRoot(), "docs", "client-api", "README.md"));
        var files = Directory.Exists(Example) ? Directory.GetFiles(Example).Select(Path.GetFileName).ToList() : [];
        Assert.NotEmpty(files);
        var missing = files.Where(f => !reference.Contains($"examples/web/{f}", StringComparison.Ordinal)).ToList();
        Assert.True(missing.Count == 0, $"Not in the reference: {string.Join(", ", missing)}");
    }
}
