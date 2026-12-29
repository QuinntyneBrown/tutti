// Traces to: L2-307, L2-322
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class OpenTerminalTests
{
    private const string Route = "/api/node/terminal";
    private const string Claude = "claude --dangerously-skip-permissions";
    // L2-322 AC1
    [Theory]
    [InlineData(null, "Up to date")]
    [InlineData("9999.1.0", "Update available · 9999.1.0")]
    [InlineData("0.0.0", "Ahead of main")]
    [InlineData("bad version", "Unknown")]
    public async Task Settings_compares_the_running_build_and_reports_watcher_failures(string? latest, string expected)
    {
        await using var node = On(mac: true);
        Processes(node).Script = (spec, _) => Task.FromResult(spec.Arguments.First() switch
        {
            "update-status" => FakeProcessRunner.Exit(1, "Version watcher — Last check failed (exit 1)."),
            "fetch" => FakeProcessRunner.Exit(0),
            "show" => FakeProcessRunner.Exit(0, latest ?? Node.Health.HealthReport.Version),
            _ => FakeProcessRunner.Exit(1)
        });
        var owner = await node.CreateSessionClientAsync();
        var report = await owner.GetFromJsonAsync<JsonElement>("/api/node/update/status");
        Assert.Equal(expected, report.GetProperty("updates").GetString());
        Assert.Equal("Last check failed", report.GetProperty("watcher").GetString());
        Assert.Empty(Opened(node));
    }

    // L2-322 AC1, AC3
    [Fact]
    public async Task Offline_status_never_claims_a_cached_version_is_current()
    {
        await using var node = On(mac: true);
        Processes(node).Script = (spec, _) => Task.FromResult(spec.Arguments.First() == "update-status"
            ? FakeProcessRunner.Exit(0, "Version watcher — Healthy. Scheduled and idle. Last check succeeded.")
            : FakeProcessRunner.TimedOut("private diagnostics"));
        const string status = "/api/node/update/status";
        Assert.Equal(HttpStatusCode.Unauthorized, (await node.CreateClient().GetAsync(status)).StatusCode);
        var report = await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>(status);
        Assert.Equal("Healthy", report.GetProperty("watcher").GetString());
        Assert.Contains(Processes(node).Runs, run => run.FileName == Path.Combine(AppContext.BaseDirectory, "tutti") && run.Arguments.SequenceEqual(["update-status"]));
        Assert.Equal("Unknown", report.GetProperty("updates").GetString());
        Assert.DoesNotContain(Processes(node).Runs, r => r.Arguments.Contains("show"));
    }

    // L2-322 AC2, AC3
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Only_the_owner_can_prepare_the_fixed_update_prompt(bool windows)
    {
        await using var node = On(windows, !windows);
        const string path = "/api/node/update/terminal";
        var forged = await node.CreateSessionClientAsync();
        forged.DefaultRequestHeaders.Remove("X-CSRF-Token");
        Assert.Equal(HttpStatusCode.Forbidden, (await forged.PostAsync(path, null)).StatusCode);
        Assert.Empty(Opened(node));
        var owner = await node.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync(path, new { command = "evil" })).StatusCode);
        var script = await File.ReadAllTextAsync(Assert.Single(Opened(node)).Arguments[^1]);
        Assert.Contains(windows ? @"C:\projects\tutti" : "$HOME/projects/tutti", script);
        Assert.Contains(windows ? "\"tutti update-check\"" : "'tutti update-check'", script);
        Assert.DoesNotContain("evil", script);
        Assert.DoesNotContain(Claude, script);
        Assert.DoesNotContain(script.Split('\n'), line => line.TrimStart().StartsWith("tutti ", StringComparison.Ordinal));
    }


    private static TestNode On(bool windows = false, bool mac = false, bool desktop = true)
    {
        var node = new TestNode();
        var environment = node.Services.GetRequiredService<FakeEnvironment>();
        (environment.IsWindows, environment.IsMacOS, environment.HasDesktop) = (windows, mac, desktop);
        return node;
    }

    private static FakeProcessRunner Processes(TestNode node) => node.Services.GetRequiredService<FakeProcessRunner>();

    private static ProcessSpec[] Opened(TestNode node) =>
        [.. Processes(node).Runs.Where(run => run.Arguments.Any(a => a.Contains("terminal", StringComparison.OrdinalIgnoreCase)))];

    private static string Folder(TestNode node) => Path.Combine(node.Services.GetRequiredService<IAppDataPaths>().DataDirectory, "terminal");

    // AC2, AC3
    [Fact]
    public async Task On_macos_Terminal_opens_with_the_command_typed()
    {
        await using var node = On(mac: true);
        var owner = await node.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync(Route, null)).StatusCode);

        var run = Assert.Single(Opened(node));
        var script = Path.Combine(Folder(node), "Tutti.command");
        Assert.Equal("/usr/bin/open", run.FileName);
        Assert.Equal(["-a", "Terminal", script], run.Arguments);
        var text = await File.ReadAllTextAsync(script);
        Assert.StartsWith("#!/bin/sh\n", text);
        Assert.Contains($"'{Claude}'", text);
        // Typed, never run: no line of the script starts it.
        Assert.DoesNotContain(text.Split('\n'), line => line.TrimStart().StartsWith("claude", StringComparison.Ordinal));
        Assert.DoesNotContain('\r', text);
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(script));
    }

    // AC2, AC3: Explorer opens it, so that the window outlives a restart of the node.
    [Fact]
    public async Task On_windows_Command_Prompt_opens_with_the_command_typed()
    {
        await using var node = On(windows: true);
        node.Services.GetRequiredService<FakeEnvironment>().Variables["SystemRoot"] = "/windows";
        Processes(node).Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(1)); // Explorer answers 1 also when it worked
        var owner = await node.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync(Route, null)).StatusCode);

        var run = Assert.Single(Opened(node));
        Assert.Equal(Path.Combine("/windows", "explorer.exe"), run.FileName);
        Assert.Equal([Path.Combine(Folder(node), "Tutti.cmd")], run.Arguments);
        var text = await File.ReadAllTextAsync(run.Arguments[0]);
        Assert.Contains("cd /d \"%USERPROFILE%\"\r\n", text);
        Assert.Contains($"-File \"%~dp0type.ps1\" \"{Claude}\"", text);
        Assert.EndsWith("cmd /k & exit\r\n", text);
        Assert.Contains("WriteConsoleInput", await File.ReadAllTextAsync(Path.Combine(Folder(node), "type.ps1")));
    }

    // AC4
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    public async Task Without_a_desktop_or_a_known_system_nothing_opens(bool windows, bool mac, bool desktop)
    {
        await using var node = On(windows, mac, desktop);
        var response = await (await node.CreateSessionClientAsync()).PostAsync(Route, null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Couldn't open a terminal", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        Assert.Empty(Opened(node));
    }

    // AC4
    [Fact]
    public async Task A_refusal_says_so_and_the_owner_can_try_again()
    {
        await using var node = On(mac: true);
        var owner = await node.CreateSessionClientAsync();
        Processes(node).Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(1, "Unable to find application"));
        Assert.Equal(HttpStatusCode.BadGateway, (await owner.PostAsync(Route, null)).StatusCode);
        Processes(node).Script = (_, _) => Task.FromResult(FakeProcessRunner.NotStarted("missing"));
        Assert.Equal(HttpStatusCode.BadGateway, (await owner.PostAsync(Route, null)).StatusCode);
        Processes(node).Script = (_, _) => Task.FromResult(FakeProcessRunner.Exit(0));
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync(Route, null)).StatusCode);
    }

    // AC5: a paired tablet is refused in PairTabletTests.
    [Fact]
    public async Task Only_the_owner_opens_it_and_a_request_changes_nothing()
    {
        await using var node = On(mac: true);
        Assert.Equal(HttpStatusCode.Forbidden, (await node.CreateClient().PostAsync(Route, null)).StatusCode);
        var (token, _) = await JobEventStreamTests.TokenAsync(node, "Script");
        Assert.Equal(HttpStatusCode.Forbidden, (await JobEventStreamTests.Bearer(node, token).PostAsync(Route, null)).StatusCode);
        var forged = await node.CreateSessionClientAsync();
        forged.DefaultRequestHeaders.Remove("X-CSRF-Token");
        Assert.Equal(HttpStatusCode.Forbidden, (await forged.PostAsync(Route, null)).StatusCode);
        Assert.Empty(Opened(node));

        var owner = await node.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync(Route + "?command=evil", new { command = "evil" })).StatusCode);
        Assert.DoesNotContain("evil", await File.ReadAllTextAsync(Opened(node)[0].Arguments[^1]));
    }
}
