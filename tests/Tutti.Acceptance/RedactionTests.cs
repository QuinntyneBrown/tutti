// Traces to: L2-048
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Security;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class RedactionTests
{
    // Token-shaped fixtures are assembled at run time so the source holds no literal that secret scanners flag.
    private static readonly string GitHubToken = "ghp" + "_abcdefghijklmnopqrstuvwxyz0123456789";
    private const string CustomSecret = "hunter2-correct-horse";

    private static async Task<JobState> RunJob(TestNode node, Func<AgentRunRequest, CancellationToken, Task<(IReadOnlyList<string>, AgentRunResult)>> script)
    {
        await node.InstallFakeAgentAsync();
        var env = node.Services.GetRequiredService<FakeEnvironment>();
        env.Variables["GITHUB_TOKEN"] = GitHubToken;
        env.Variables["MY_DB_PASSWORD"] = CustomSecret;
        node.Services.GetRequiredService<FakeAgentRunner>().Script = script;

        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "test", ["title"] = "t", ["prompt"] = $"p {Guid.NewGuid()}" });
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var store = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(id)!.Status.IsTerminal());
        return store.GetJob(id)!;
    }

    private static string LedgerText(TestNode node)
    {
        using var connection = new SqliteConnection($"Data Source={Path.Combine(node.DataDirectory, "tutti.db")};Pooling=false");
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT group_concat(body, char(10)) FROM ledger_events; ";
        var events = cmd.ExecuteScalar() as string ?? "";
        cmd.CommandText = "SELECT group_concat(state, char(10)) FROM jobs;";
        return events + (cmd.ExecuteScalar() as string);
    }

    // L2-048 AC1: a token the agent prints shows as [REDACTED] in the stored output and the result.
    [Fact]
    public async Task Printed_tokens_are_redacted()
    {
        await using var node = new TestNode();
        var job = await RunJob(node, (_, _) => Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(
            ([$"token is {GitHubToken}", $"db: {CustomSecret}", "key " + "sk-ant" + "-api03-AAAAAAAAAAAAAAAAAAAAAAAAAAAA end", "done"], new AgentRunResult(0, false))));

        var output = await node.CreateClient().GetStringAsync($"/api/jobs/{job.JobId}/output");

        Assert.Equal("token is [REDACTED]\ndb: [REDACTED]\nkey [REDACTED] end\ndone\n", output);
        Assert.DoesNotContain(GitHubToken, job.Result!.Summary);
        Assert.Contains("token is [REDACTED]", job.Result.Summary);
    }

    // L2-048 AC2: after a run that used credentials, neither the logs nor the ledger hold them.
    [Fact]
    public async Task Logs_and_ledger_hold_no_credentials()
    {
        await using var node = new TestNode();
        var job = await RunJob(node, (_, _) => throw new InvalidOperationException($"auth failed with {GitHubToken} / {CustomSecret}"));

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Contains("[REDACTED]", job.Result!.Summary);
        var logs = string.Join("\n", node.Logs.Messages);
        Assert.Contains("[REDACTED]", logs);
        Assert.DoesNotContain(GitHubToken, logs);
        Assert.DoesNotContain(CustomSecret, logs);
        var ledger = LedgerText(node);
        Assert.DoesNotContain(GitHubToken, ledger);
        Assert.DoesNotContain(CustomSecret, ledger);
    }

    [Theory]
    [InlineData("github_pat", "_11ABCDEFG0123456789_abcdefghijklmnopqrstuvwxyz")]
    [InlineData("AKIA", "QQQQTESTTESTTEST")]
    [InlineData("xox", "b-000000000000-000000000000-testtesttesttest")]
    [InlineData("AIza", "SyA-0000000000testtesttesttesttestte")]
    [InlineData("eyJ", "hbGciOiJIUzI1NiJ9.eyJzdWIiOiJ0ZXN0In0.dGVzdHRlc3R0ZXN0dGVzdA")]
    [InlineData("Authorization: Bearer ", "abcdef0123456789abcdef")]
    public void Known_token_formats_are_redacted(string prefix, string rest)
    {
        var secret = prefix + rest;
        var redactor = new Redactor(new FakeEnvironment());

        Assert.DoesNotContain(secret.Split(' ')[^1], redactor.Redact($"x {secret} y"));
    }

    [Fact]
    public void Short_or_ordinary_values_are_left_alone()
    {
        var env = new FakeEnvironment();
        env.Variables["KEYBOARD_LAYOUT"] = "us";
        env.Variables["PATH"] = "/usr/bin";
        var redactor = new Redactor(env);

        Assert.Equal("layout us in /usr/bin", redactor.Redact("layout us in /usr/bin"));
    }
}
