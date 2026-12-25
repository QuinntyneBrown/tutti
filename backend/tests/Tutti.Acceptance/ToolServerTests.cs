// Traces to: L2-290 (tool servers for jobs)
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>Giving jobs the tools of chosen servers (L2-290), with fake agents that call them the way real ones do.</summary>
public sealed class ToolServerTests
{
    private const string Url = "/api/node/access/tool-servers";
    private const string Password = "p\"ss/wörd+42";

    /// <summary>A server has 30 seconds of the test's clock to answer, which must not go by while this computer is slow.</summary>
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(200);

    private static JsonObject Asks(JsonObject card, params string[] servers)
    {
        card["access"] = new JsonObject { ["toolServers"] = new JsonArray(servers.Select(f => (JsonNode)f).ToArray()) };
        return card;
    }

    private static FakeToolTransport Servers(WorkingNode node) => node.Node.Services.GetRequiredService<FakeToolTransport>();

    private static async Task AddAsync(WorkingNode node, string name, string target, string? signIn = null)
    {
        var response = await node.Client.PutAsJsonAsync($"{Url}/{Uri.EscapeDataString(name)}", new { target, signIn });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task SignInAsync(WorkingNode node, string name, Dictionary<string, string?> values, string? rename = null)
    {
        var response = await node.Client.PutAsJsonAsync($"/api/node/access/sign-ins/{name}", new { values, name = rename });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task<JsonObject> TestAsync(WorkingNode node, string target, string? signIn = null)
    {
        var response = await node.Client.PostAsJsonAsync($"{Url}/test", new { target, signIn });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    /// <summary>What an agent's own command line and files tell it about its tool servers: name, address and key.</summary>
    private static Dictionary<string, (string Address, string Key)> Given(AgentRunRequest request)
    {
        var args = request.Arguments;
        string After(string option) => args[args.ToList().IndexOf(option) + 1];
        if (args.Contains("-c"))
        {
            var key = request.Environment!["TUTTI_TOOLS_TOKEN"]!;
            var settings = args.Where((_, i) => i > 0 && args[i - 1] == "-c").ToArray();
            Assert.All(settings.Where(s => s.Contains("bearer")), s => Assert.EndsWith("bearer_token_env_var=\"TUTTI_TOOLS_TOKEN\"", s));
            Assert.True(args.ToList().LastIndexOf("-c") < args.ToList().IndexOf("--"));
            return settings.Where(s => s.Contains(".url=")).ToDictionary(s => s.Split('.')[1], s => (JsonSerializer.Deserialize<string>(s.Split(".url=")[1])!, key));
        }
        var file = args.Contains("--mcp-config") ? After("--mcp-config")
            : args.Contains("--additional-mcp-config") ? After("--additional-mcp-config").TrimStart('@')
            : args.Contains("--add-dir") ? Path.Combine(After("--add-dir"), ".agents", "mcp_config.json") : null;
        if (file is null) return [];
        Assert.False(Path.GetFullPath(file).StartsWith(Path.GetFullPath(request.WorkingDirectory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
        return JsonNode.Parse(File.ReadAllText(file))!["mcpServers"]!.AsObject().ToDictionary(s => s.Key,
            s => ((string)(s.Value!["url"] ?? s.Value["serverUrl"])!, ((string)s.Value["headers"]!["Authorization"]!)["Bearer ".Length..]));
    }

    private static async Task<HttpResponseMessage> SendAsync(WorkingNode node, (string Address, string Key) server, string method, object? parameters = null, bool notification = false)
    {
        using var client = node.Node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", server.Key);
        return await client.PostAsJsonAsync(new Uri(server.Address).AbsolutePath, notification ? new { jsonrpc = "2.0", method } : (object)new { jsonrpc = "2.0", id = 7, method, @params = parameters ?? new { } });
    }

    private static async Task<JsonObject> AskAsync(WorkingNode node, (string Address, string Key) server, string method, object? parameters = null)
    {
        var response = await SendAsync(node, server, method, parameters);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var answer = (await response.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal(7, (int)answer["id"]!);
        return answer;
    }

    // AC1, AC3, AC5, AC8
    [Fact]
    public async Task An_agent_calls_the_tools_of_the_servers_its_step_asked_for()
    {
        await using var node = await StartAsync();
        using var studio = new HttpToolServer { Accepts = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"owner@studio:{Password}")) };
        await SignInAsync(node, "Studio", new() { ["STUDIO_USER"] = "owner@studio", ["STUDIO_PASS"] = Password });

        var refused = await TestAsync(node, studio.Address);
        Assert.False((bool)refused["ok"]!);
        Assert.Equal("It refused the sign-in (401).", (string?)refused["error"]);
        var tested = await TestAsync(node, studio.Address, "Studio");
        Assert.Equal(["list_sessions", "upload_photo", "create_gallery"], tested["tools"]!.AsArray().Select(t => (string)t!));
        Assert.Empty((await node.GetAsync("/api/node/access"))["toolServers"]!.AsArray());
        Assert.Equal(0, studio.Open);

        await AddAsync(node, "Studio tools", studio.Address, "Studio");
        await AddAsync(node, "Other tools", "other-tools --stdio");
        var saved = (await node.GetAsync("/api/node/access"))["toolServers"]!.AsArray().Single(s => (string)s!["name"]! == "Studio tools")!;
        Assert.Equal((3, "Studio"), ((int)saved["tools"]!, (string)saved["signIn"]!));

        var given = new List<Dictionary<string, (string Address, string Key)>>();
        string? prompt = null;
        node.Agent.Script = async (request, ct) =>
        {
            given.Add(Given(request));
            prompt = request.Arguments.Single(a => a.Contains("You are running as Tutti job"));
            Assert.DoesNotContain(request.Environment!, v => v.Value?.Contains(Password) == true);
            if (given[^1].TryGetValue("tutti-studio-tools", out var server))
            {
                var hello = await AskAsync(node, server, "initialize", new { protocolVersion = "2025-06-18" });
                Assert.Equal("Upload before you publish.", (string?)hello["result"]!["instructions"]);
                Assert.Equal(HttpStatusCode.Accepted, (await SendAsync(node, server, "notifications/initialized", notification: true)).StatusCode);
                Assert.NotNull((await AskAsync(node, server, "server/discover"))["error"]);
                Assert.Equal(3, (await AskAsync(node, server, "tools/list"))["result"]!["tools"]!.AsArray().Count);
                var answer = await AskAsync(node, server, "tools/call", new { name = "upload_photo", arguments = new { photo = "harbour-0412.jpg" } });
                Assert.Equal("Uploaded harbour-0412.jpg", (string?)answer["result"]!["content"]![0]!["text"]);
                Assert.NotNull((await AskAsync(node, server, "tools/call", new { name = "drop_everything" }))["error"]);
                Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(node, server with { Key = "wrong" }, "ping")).StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(node, server with { Address = server.Address.Replace("studio-tools", "other-tools") }, "ping")).StatusCode);
            }
            return await Answers("TUTTI_OK\ndone")(request, ct);
        };
        var run = await node.RunAsync(Card(1), Asks(Card(2, 1), "studio tools"));
        await node.UntilAsync(run, "Succeeded", Step);
        Assert.Empty(given[0]);
        Assert.Equal(["tutti-studio-tools"], given[1].Keys);
        Assert.Contains("tutti-studio-tools", prompt);
        Assert.Empty(Servers(node).Opened);

        // The key ends with the attempt, and so does the connection.
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(node, given[1]["tutti-studio-tools"], "ping")).StatusCode);
        Assert.Equal(0, studio.Open);

        var job = await node.JobAsync(run, 2);
        var page = await node.GetAsync($"/api/jobs/{job.JobId}");
        var call = Assert.Single(page["run"]!["tools"]!.AsArray())!;
        Assert.Equal(("Studio tools", "upload_photo", 1), ((string)call["server"]!, (string)call["tool"]!, (int)page["run"]!["toolCalls"]!));
        var seen = string.Join('\n', node.Ledger.EventsFor(job.JobId).Select(e => JsonSerializer.Serialize(e, LedgerJson.Options))) + page.ToJsonString()
            + await node.Client.GetStringAsync($"/api/workflows/{run}") + await node.Client.GetStringAsync("/api/workflows/access") + string.Join('\n', node.Node.Logs.Messages);
        foreach (var hidden in new[] { "harbour-0412", "owner@studio", Password, studio.Address, given[1]["tutti-studio-tools"].Key }) Assert.DoesNotContain(hidden, seen);

        // The sign-in's list of uses has the job, and its rename follows it here.
        Assert.Equal("Tool server Studio tools", (string?)(await node.GetAsync("/api/node/access"))["signIns"]![0]!["uses"]!.AsArray().Single()!["workflow"]);
        await SignInAsync(node, "Studio", new() { ["STUDIO_USER"] = null, ["STUDIO_PASS"] = null }, rename: "Harbour studio");
        Assert.Contains((await node.GetAsync("/api/node/access"))["toolServers"]!.AsArray(), s => (string?)s!["signIn"] == "Harbour studio");
    }

    // AC3, AC6
    [Theory]
    [InlineData("claude")]
    [InlineData("codex")]
    [InlineData("agy")]
    [InlineData("copilot")]
    public async Task Each_agent_gets_the_server_for_the_run_and_keeps_its_own_arguments(string agent)
    {
        await using var node = await StartAsync(agents: agent);
        await AddAsync(node, "Studio", "\"C:\\Program Files\\studio tools.exe\" --port 0 \"\"");
        IReadOnlyList<string> args = [];
        var key = "";
        node.Agent.Script = async (request, ct) =>
        {
            args = request.Arguments;
            key = Given(request)["tutti-studio"].Key;
            // Claude Code refuses a null here.
            Assert.False((await AskAsync(node, Given(request)["tutti-studio"], "initialize"))["result"]!.AsObject().ContainsKey("instructions"));
            Assert.Equal("ok", (string?)(await AskAsync(node, Given(request)["tutti-studio"], "tools/call", new { name = "list_sessions" }))["result"]!["content"]![0]!["text"]);
            return await Answers("TUTTI_OK\ndone")(request, ct);
        };
        var run = await node.RunAsync(Asks(Card(1), "Studio"));
        await node.UntilAsync(run, "Succeeded", Step);
        Assert.Equal(["C:\\Program Files\\studio tools.exe", "--port", "0", ""], Servers(node).Opened.Single().Command);
        Assert.Contains(agent is "codex" or "copilot" ? "--yolo" : "--dangerously-skip-permissions", args);
        Assert.DoesNotContain(args, a => a.Contains(key));
        Assert.False(Directory.Exists(node.Agent.Runs.Single().WorkingDirectory + ".tools"));
        Assert.Contains((await node.GetAsync("/api/node/access"))["toolAgents"]!.AsArray(), a => (string)a!["name"]! == agent && (bool)a["supported"]!);
    }

    // AC2, AC6
    [Fact]
    public async Task Only_a_computer_with_the_server_and_an_agent_that_supports_it_takes_the_job()
    {
        await using var node = await StartAsync(setup: n => n.WithSetting("Tutti:Agents:claude:Arguments:0", "{prompt}"));
        var run = await node.RunAsync(Asks(Card(1), "Studio tools"));
        for (var i = 0; i < 20; i++) { node.Time.Advance(TimeSpan.FromSeconds(1)); await Task.Delay(5); }
        async Task<string> Waiting() => (string)(await node.GetAsync($"/api/jobs/{(await node.JobAsync(run, 1)).JobId}"))["waiting"]!["message"]!;
        Assert.Contains("the tool server studio-tools", await Waiting());

        await AddAsync(node, "Studio tools", "studio-tools");
        for (var i = 0; i < 20; i++) { node.Time.Advance(TimeSpan.FromSeconds(1)); await Task.Delay(5); }
        Assert.Contains("the tool server studio-tools", await Waiting());
        Assert.False((bool)(await node.GetAsync("/api/node/access"))["toolAgents"]!.AsArray().Single()!["supported"]!);
        Assert.Empty(Servers(node).Opened);

        await node.InstallAsync("claude", "codex");
        await node.UntilAsync(run, "Succeeded", Step);
        Assert.Contains("codex", Path.GetFileNameWithoutExtension(node.Agent.Runs.Single().Executable));
    }

    // AC4
    [Theory]
    [InlineData("missing", "can't be started")]
    [InlineData("silent", "did not answer within 30 seconds")]
    [InlineData("http", "refused the sign-in (401)")]
    public async Task A_server_that_cannot_be_used_fails_the_job_before_its_agent_starts(string target, string reason)
    {
        await using var node = await StartAsync();
        using var http = new HttpToolServer { Accepts = "Bearer right" };
        await SignInAsync(node, "Studio", new() { ["STUDIO_TOKEN"] = "wrong-token" });
        await AddAsync(node, "Good", "good-tools");
        await AddAsync(node, "Studio", target == "http" ? http.Address : target, "Studio");
        var run = await node.RunAsync(Asks(Card(1), "Good", "Studio"));
        await node.UntilAsync(run, "Failed", Step);
        var job = await node.JobAsync(run, 1);
        Assert.Equal("inputs", job.Cause);
        Assert.StartsWith("The tool server Studio can't be used.", job.Result!.Summary);
        Assert.Contains(reason, job.Result.Summary);
        Assert.Empty(node.Agent.Runs);
        Assert.Equal(0, Servers(node).Running);
    }

    // AC7
    [Theory]
    [InlineData("cancel")]
    [InlineData("timeout")]
    [InlineData("crash")]
    public async Task The_servers_stop_when_the_attempt_ends(string how)
    {
        await using var node = await StartAsync();
        await AddAsync(node, "Studio", "studio-tools");
        var called = new TaskCompletionSource();
        Servers(node).Answer = async (_, _, ct) => { called.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); return ""; };
        node.Agent.Script = async (request, ct) =>
        {
            if (how == "crash") throw new InvalidOperationException("boom");
            var call = SendAsync(node, Given(request)["tutti-studio"], "tools/call", new { name = "upload_photo" });
            await called.Task;
            if (how == "timeout") return ([], new AgentRunResult(-1, true));
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException();
        };
        var run = await node.RunAsync(Asks(Card(1), "Studio"));
        if (how == "cancel")
        {
            await node.EventuallyAsync(() => called.Task.IsCompleted, Step);
            Assert.Equal(1, Servers(node).Running);
            await node.PostAsync($"/api/jobs/{(await node.JobAsync(run, 1)).JobId}/cancel");
        }
        await node.EventuallyAsync(() => Servers(node).Opened.Count > 0 && Servers(node).Running == 0, Step);
    }

    // AC1, AC2
    [Fact]
    public async Task Unsafe_addresses_are_refused_and_a_client_cannot_ask()
    {
        await using var node = await StartAsync();
        foreach (var (target, signIn) in new[] { ("", null), ("http://studio.example/mcp", null), ("ftp://studio.example", null), ("https://me:secret@studio.example/mcp", null),
            ("tools \"--open", null), ("tools", "Nobody") })
            Assert.Equal(HttpStatusCode.BadRequest, (await node.Client.PutAsJsonAsync($"{Url}/Studio", new { target, signIn })).StatusCode);
        await AddAsync(node, "Studio", "studio-tools");
        Assert.Equal(["Studio"], (await node.GetAsync("/api/workflows/access"))["toolServers"]!.AsArray().Select(s => (string)s!["name"]!));

        var made = (await (await node.Client.PostAsJsonAsync("/api/client-tokens", new { name = "Studio site" })).Content.ReadFromJsonAsync<JsonObject>())!;
        using var client = node.Node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (string)made["token"]!);
        var job = new { title = "Upload", kind = "review", prompt = "Upload.", requiredCapabilities = new[] { "tools:studio" } };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/jobs", job)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/node/access")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await node.Client.DeleteAsync($"{Url}/Studio")).StatusCode);
        Assert.Empty((await node.GetAsync("/api/node/access"))["toolServers"]!.AsArray());
    }
}
