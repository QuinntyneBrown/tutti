// Traces to: L2-049 (AC1, AC3; AC2 is the settings drawer's consent dialog, settings-drawer.spec.ts)
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Adapters;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class OwnerConsentTests
{
    private static readonly FactoryMembership Studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));

    private static async Task<Guid> Submit(TestNode node)
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["kind"] = "implement", ["title"] = "Consent", ["prompt"] = $"Do it {Guid.NewGuid()}",
        });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static async Task<JsonElement> Settings(TestNode node) =>
        await (await node.CreateSessionClientAsync()).GetFromJsonAsync<JsonElement>("/api/node/settings");

    private static JobState Job(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    // L2-049 AC1: a node that has just joined claims nothing until its owner turns accepting on.
    [Fact]
    public async Task A_newly_joined_node_claims_nothing_until_the_owner_accepts()
    {
        await using var node = new TestNode();
        node.JoinFactory(Studio);
        await node.InstallFakeAgentAsync();

        var settings = await Settings(node);
        Assert.False(settings.GetProperty("accepting").GetBoolean());
        Assert.False(settings.TryGetProperty("consentedAt", out _));

        var id = await Submit(node);
        await Task.Delay(1500);
        Assert.Equal(JobStatus.Queued, Job(node, id).Status);

        var client = await node.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true })).StatusCode);
        await TestNode.Eventually(() => Job(node, id).Status == JobStatus.Succeeded);
        Assert.True((await Settings(node)).GetProperty("consentedAt").GetDateTimeOffset() != default);
    }

    // The consent is the owner's: once given, it survives leaving and joining again; until then a node on its own runs its own jobs (L2-010 AC3).
    [Fact]
    public async Task A_node_on_its_own_accepts_its_own_jobs_until_it_joins()
    {
        await using var node = new TestNode();
        Assert.True((await Settings(node)).GetProperty("accepting").GetBoolean());

        node.JoinFactory(Studio);
        Assert.False((await Settings(node)).GetProperty("accepting").GetBoolean());

        var client = await node.CreateSessionClientAsync();
        await client.PutAsJsonAsync("/api/node/settings", new JsonObject { ["accepting"] = true });
        node.Services.GetRequiredService<CurrentFactory>().Clear();
        node.JoinFactory(Studio);
        Assert.True((await Settings(node)).GetProperty("accepting").GetBoolean());
    }

    // L2-049 AC3: the agent runs as the node's own user: no shell, no elevation verb, no other account, no sudo.
    [Fact]
    public async Task The_agent_runs_as_the_same_user_without_elevation()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var id = await Submit(node);
        await TestNode.Eventually(() => Job(node, id).Status.IsTerminal());

        var run = Assert.Single(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
        Assert.Equal(OperatingSystem.IsWindows() ? "claude.exe" : "claude", Path.GetFileName(run.Executable));
        Assert.DoesNotContain(run.Arguments, a => a is "sudo" or "runas" or "doas" or "pkexec");

        var info = ProcessRunner.StartInfo(new ProcessSpec(run.Executable, run.Arguments, run.WorkingDirectory, run.Timeout));
        Assert.False(info.UseShellExecute);
        Assert.Equal("", info.Verb);
        Assert.True(string.IsNullOrEmpty(info.UserName));
        Assert.Equal(run.Executable, info.FileName);
    }
}
