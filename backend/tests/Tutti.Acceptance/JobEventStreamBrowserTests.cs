// Traces to: L2-072 AC4
using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Node.Clients;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Worker;
using Tutti.Acceptance.Support;
using Tutti.Testing;

namespace Tutti.Acceptance;

/// <summary>
/// A browser's <c>EventSource</c>, on a page at the node's own origin, reconnects by itself when the node drops it and
/// still gets every line exactly once (L2-072 AC4). Runs headless Chromium through the frontend's Playwright.
/// </summary>
public sealed class JobEventStreamBrowserTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    private Process? _browser;

    public async ValueTask DisposeAsync()
    {
        if (_browser is { HasExited: false }) _browser.Kill(entireProcessTree: true);
        _browser?.Dispose();
        await _node.DisposeAsync();
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "frontend", "package.json")) && Directory.Exists(Path.Combine(dir.FullName, "backend")))
                return dir.FullName;
        throw new InvalidOperationException("The repository root (with frontend/package.json) was not found.");
    }

    /// <summary>Starts the browser script; its reports arrive on the returned channel, one JSON object each.</summary>
    private ChannelReader<JsonElement> Follow(string origin, string path)
    {
        var root = RepoRoot();
        var packageJson = Path.Combine(root, "frontend", "package.json");
        Assert.True(Directory.Exists(Path.Combine(root, "frontend", "node_modules", "@playwright", "test")),
            "Run npm install in frontend: this test drives Chromium through its Playwright.");
        var start = new ProcessStartInfo("node") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in new[] { Path.Combine(root, "backend", "tests", "Tutti.Acceptance", "Browser", "event-source.mjs"), packageJson, origin, path })
            start.ArgumentList.Add(argument);
        var reports = Channel.CreateUnbounded<JsonElement>();
        var errors = new System.Text.StringBuilder();
        _browser = Process.Start(start)!;
        _browser.ErrorDataReceived += (_, e) => { lock (errors) errors.AppendLine(e.Data); };
        _browser.BeginErrorReadLine();
        _ = Task.Run(async () =>
        {
            while (await _browser.StandardOutput.ReadLineAsync() is { } line)
                if (line.StartsWith('{')) reports.Writer.TryWrite(JsonDocument.Parse(line).RootElement.Clone());
            await _browser.WaitForExitAsync();
            lock (errors)
                reports.Writer.TryComplete(_browser.ExitCode == 0 ? null : new InvalidOperationException($"The browser script failed: {errors}"));
        });
        return reports.Reader;
    }

    private static async Task<JsonElement> UntilAsync(ChannelReader<JsonElement> reports, string type, int count = 0)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (true)
        {
            var report = await reports.ReadAsync(timeout.Token);
            if (report.GetProperty("type").GetString() == type && (count == 0 || report.GetProperty("count").GetInt32() == count)) return report;
        }
    }

    [Fact]
    public async Task A_dropped_browser_reconnects_by_itself_and_gets_every_line_once()
    {
        var origin = _node.OnRealPort();
        var away = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var back = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _node.Services.GetRequiredService<FakeAgentRunner>().Streaming = async (_, write, ct) =>
        {
            for (var i = 1; i <= 5; i++) await write($"line {i}");
            await away.Task.WaitAsync(ct);
            for (var i = 6; i <= 8; i++) await write($"line {i}"); // written while the browser is away
            await back.Task.WaitAsync(ct);
            for (var i = 9; i <= 10; i++) await write($"line {i}");
            return new AgentRunResult(0, false);
        };
        await _node.InstallFakeAgentAsync();
        var (token, tokenId) = await JobEventStreamTests.TokenAsync(_node, "Dashboard");
        var id = await JobEventStreamTests.SubmitAsync(JobEventStreamTests.Bearer(_node, token));
        var log = _node.Services.GetRequiredService<OutputLog>();
        await TestNode.Eventually(() => _node.Services.GetRequiredService<LedgerStore>().GetJob(id)?.Status == JobStatus.Running && log.Read(id).Count == 5);

        var reports = Follow(origin, $"/api/jobs/{id}/events?access_token={Uri.EscapeDataString(token)}");
        await UntilAsync(reports, "lines", 5);

        // The node drops the connection mid-job; the job goes on while the browser waits its retry.
        _node.Services.GetRequiredService<ClientStreams>().CloseAll(tokenId);
        away.SetResult();
        await TestNode.Eventually(() => log.Read(id).Count == 8);
        await UntilAsync(reports, "open", 2);
        back.SetResult();
        var done = await UntilAsync(reports, "done");

        Assert.Equal(Enumerable.Range(1, 10).Select(i => $"line {i}"), done.GetProperty("lines").EnumerateArray().Select(l => l.GetString()));
        Assert.Equal(2, done.GetProperty("opens").GetInt32());
        Assert.Equal(0, done.GetProperty("resets").GetInt32());
    }
}
