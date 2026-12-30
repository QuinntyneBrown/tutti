// Traces to: L2-337
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Agents;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

public sealed class AgentSignInExpiryTests
{
    private static string ClaudeBin => OperatingSystem.IsWindows() ? "claude.exe" : "claude";
    private static string CodexBin => OperatingSystem.IsWindows() ? "codex.exe" : "codex";

    private static string FakeInstall(params string[] names)
    {
        var dir = Directory.CreateTempSubdirectory("tutti-signin-").FullName;
        foreach (var name in names) File.WriteAllText(Path.Combine(dir, name), "");
        return dir;
    }

    // L2-337 AC1, AC4: claude auth status reports loginExpiresAt; sensitive fields are discarded.
    [Fact]
    public async Task Claude_reports_sign_in_expiry_without_exposing_account_details()
    {
        var expires = DateTimeOffset.Parse("2027-01-09T22:21:50Z");
        await using var node = new TestNode();
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = FakeInstall(ClaudeBin);
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
        {
            if (spec.Arguments.SequenceEqual(["--version"]))
                return Task.FromResult(FakeProcessRunner.Exit(0, "2.1.358 (Claude Code)"));
            if (spec.Arguments.SequenceEqual(["auth", "status"]))
                return Task.FromResult(FakeProcessRunner.Exit(0, """
                    {"loggedIn":true,"loginExpiresAt":"2027-01-09T22:21:50Z","email":"owner@example.com","orgId":"secret-org"}
                    """));
            return Task.FromResult(FakeProcessRunner.Exit(1, ""));
        };

        var registry = node.Services.GetRequiredService<AgentRegistry>();
        await registry.ProbeAllAsync(CancellationToken.None);

        var body = await node.CreateClient().GetStringAsync("/api/node");
        Assert.DoesNotContain("owner@example.com", body);
        Assert.DoesNotContain("secret-org", body);

        using var doc = JsonDocument.Parse(body);
        var claude = doc.RootElement.GetProperty("agents").EnumerateArray()
            .Single(a => a.GetProperty("name").GetString() == "claude");
        Assert.True(claude.GetProperty("installed").GetBoolean());
        Assert.Equal(expires, claude.GetProperty("signInExpiresAt").GetDateTimeOffset());

        var announce = node.Services.GetRequiredService<LocalAnnouncement>()
            .Build(new IPEndPoint(IPAddress.Loopback, 47700));
        Assert.Contains($"tutti:signin-exp:claude:{expires.ToUnixTimeSeconds()}", announce.Capabilities);
    }

    // L2-337 AC1: loggedIn: false classifies claude as signed-out.
    [Fact]
    public async Task Claude_logged_out_is_classified_as_signed_out()
    {
        await using var node = new TestNode();
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = FakeInstall(ClaudeBin);
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            spec.Arguments.SequenceEqual(["--version"])
                ? Task.FromResult(FakeProcessRunner.Exit(0, "2.1.358 (Claude Code)"))
                : Task.FromResult(FakeProcessRunner.Exit(0, """{"loggedIn":false}"""));

        await node.Services.GetRequiredService<AgentRegistry>().ProbeAllAsync(CancellationToken.None);
        var info = await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/node");
        var claude = info.GetProperty("agents").EnumerateArray()
            .Single(a => a.GetProperty("name").GetString() == "claude");

        Assert.False(claude.GetProperty("installed").GetBoolean());
        Assert.Equal("signed-out", claude.GetProperty("reason").GetString());
    }

    // L2-337 AC4: agents without expiry reporting omit signInExpiresAt and announce no expiry.
    [Fact]
    public async Task Codex_without_expiry_omits_sign_in_expiry()
    {
        await using var node = new TestNode();
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = FakeInstall(CodexBin);
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            spec.Arguments.SequenceEqual(["--version"])
                ? Task.FromResult(FakeProcessRunner.Exit(0, "codex-cli 0.180.0"))
                : Task.FromResult(FakeProcessRunner.Exit(0, "Logged in using ChatGPT"));

        await node.Services.GetRequiredService<AgentRegistry>().ProbeAllAsync(CancellationToken.None);
        var info = await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/node");
        var codex = info.GetProperty("agents").EnumerateArray()
            .Single(a => a.GetProperty("name").GetString() == "codex");

        Assert.True(codex.GetProperty("installed").GetBoolean());
        Assert.False(codex.TryGetProperty("signInExpiresAt", out _));
        var announce = node.Services.GetRequiredService<LocalAnnouncement>()
            .Build(new IPEndPoint(IPAddress.Loopback, 47700));
        Assert.DoesNotContain(announce.Capabilities, c => c.StartsWith("tutti:signin-exp:", StringComparison.Ordinal));
    }

    // L2-337 AC3: an agent signed out during a run emits a sign-in event so the owner can receive an email.
    [Fact]
    public async Task Signed_out_agent_during_run_sends_workflow_email()
    {
        await using var node = await StartAsync();
        (await node.Client.PutAsJsonAsync("/api/workflows/email", new
        {
            email = "owner@example.org", host = "smtp.example.org", port = 587, username = "owner", password = "app-password",
        })).EnsureSuccessStatusCode();
        var mailer = node.Node.Services.GetRequiredService<FakeWorkflowMailer>();
        var definition = Definition(Card(1));
        definition["unattended"] = new JsonObject { ["email"] = new JsonObject { ["failed"] = true } };
        node.Agent.Script = (request, ct) => Answers(null, exit: 1, output: "not logged in")(request, ct);

        var run = await node.RunDefinitionAsync(definition);
        await node.EventuallyAsync(() =>
        {
            node.Time.Advance(TimeSpan.FromMinutes(1));
            return !mailer.Attempts.IsEmpty;
        });

        var sent = Assert.Single(mailer.Attempts);
        Assert.Contains("signed out", sent.Body, StringComparison.OrdinalIgnoreCase);
    }
}
