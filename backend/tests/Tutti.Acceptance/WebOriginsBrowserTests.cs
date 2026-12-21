// Traces to: L2-078 (AC1, AC2, AC7: a web app on another origin, in a real browser)
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Tutti.Acceptance.Support;
using static Tutti.Acceptance.JobEventStreamTests;

namespace Tutti.Acceptance;

/// <summary>
/// A page served from a second origin calls the node with a token in headless Chromium, through the frontend's
/// Playwright: the browser enforces CORS, so this checks what a real web app can and cannot do (L2-078).
/// </summary>
public sealed class WebOriginsBrowserTests : IAsyncDisposable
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

    private static async Task<JsonElement> ReportAsync(Process browser, string type, System.Text.StringBuilder errors)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        while (await browser.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
        {
            if (!line.StartsWith('{')) continue;
            var report = JsonDocument.Parse(line).RootElement.Clone();
            if (report.GetProperty("type").GetString() == type) return report;
        }
        lock (errors) throw new InvalidOperationException($"The browser script ended before '{type}': {errors}");
    }

    [Fact]
    public async Task A_web_app_on_an_allowed_origin_lists_sends_and_streams_and_another_origin_is_blocked()
    {
        var origin = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        var (token, id) = await TokenAsync(_node, "Phone app");

        var root = RepoRoot();
        var packageJson = Path.Combine(root, "frontend", "package.json");
        Assert.True(Directory.Exists(Path.Combine(root, "frontend", "node_modules", "@playwright", "test")),
            "Run npm install in frontend: this test drives Chromium through its Playwright.");
        var start = new ProcessStartInfo("node")
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            Environment = { ["TUTTI_TOKEN"] = token },
        };
        foreach (var argument in new[] { Path.Combine(root, "backend", "tests", "Tutti.Acceptance", "Browser", "web-app.mjs"), packageJson, origin })
            start.ArgumentList.Add(argument);
        var errors = new System.Text.StringBuilder();
        _browser = Process.Start(start)!;
        _browser.ErrorDataReceived += (_, e) => { lock (errors) errors.AppendLine(e.Data); };
        _browser.BeginErrorReadLine();

        var ready = await ReportAsync(_browser, "ready", errors);
        var app = ready.GetProperty("app").GetString()!;
        var owner = await _node.CreateSessionClientAsync();
        (await owner.PatchAsJsonAsync($"/api/client-tokens/{id}", new { allowedOrigins = new[] { app } })).EnsureSuccessStatusCode();
        await _browser.StandardInput.WriteLineAsync("go");
        await _browser.StandardInput.FlushAsync();
        var done = await ReportAsync(_browser, "done", errors);

        var allowed = done.GetProperty("app");
        Assert.Equal(200, allowed.GetProperty("list").GetProperty("status").GetInt32());
        Assert.Equal(202, allowed.GetProperty("send").GetProperty("status").GetInt32());
        Assert.StartsWith("/api/jobs/", allowed.GetProperty("send").GetProperty("location").GetString()); // an exposed header
        Assert.True(allowed.GetProperty("stream").GetProperty("open").GetBoolean());

        var errorsSeen = allowed.GetProperty("errors").EnumerateArray().ToArray();
        Assert.All(errorsSeen.Take(10), error => Assert.Equal(401, error.GetProperty("status").GetInt32()));
        Assert.Equal(429, errorsSeen[10].GetProperty("status").GetInt32());
        Assert.InRange(errorsSeen[10].GetProperty("retry").GetInt32(), 1, 60);

        var blocked = done.GetProperty("other");
        Assert.True(blocked.GetProperty("list").TryGetProperty("blocked", out _), blocked.ToString());
        Assert.True(blocked.GetProperty("send").TryGetProperty("blocked", out _), blocked.ToString());
        Assert.False(blocked.GetProperty("list").TryGetProperty("count", out _));
    }
}
