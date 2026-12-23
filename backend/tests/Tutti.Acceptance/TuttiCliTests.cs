// Traces to: L2-260, L2-079 (AC1-AC9: tutti submit and tutti jobs)
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Cli;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using static Tutti.Acceptance.JobEventStreamTests;

namespace Tutti.Acceptance;

/// <summary>
/// The <c>tutti</c> command against a node on a real port, run in this process with its own environment, standard
/// streams and working folder, as a terminal would run it (L2-079).
/// </summary>
public sealed class TuttiCliTests : IAsyncDisposable
{
    private readonly TestNode _node = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("tutti-cli-").FullName;

    public async ValueTask DisposeAsync()
    {
        await _node.DisposeAsync();
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    internal sealed record Run(int Exit, string Out, string Err);

    internal static Task<Run> TuttiAsync(string[] args, IReadOnlyDictionary<string, string> environment, string folder, string stdin = "",
        CancellationToken cancel = default) => StartTutti(args, environment, folder, cancel, stdin).Run;

    /// <summary>Starts <c>tutti</c>; its standard error can be read while it runs.</summary>
    internal static (Task<Run> Run, LiveWriter Err) StartTutti(string[] args, IReadOnlyDictionary<string, string> environment, string folder,
        CancellationToken cancel = default, string stdin = "")
    {
        var output = new LiveWriter();
        var error = new LiveWriter();
        var context = new CliContext(name => environment.GetValueOrDefault(name), new StringReader(stdin), output, error, folder,
            RetryDelay: TimeSpan.FromMilliseconds(10), PollInterval: TimeSpan.FromMilliseconds(25), Cancel: cancel);
        var run = Task.Run(async () => new Run(await TuttiCli.RunAsync(args, context), output.ToString(), error.ToString()));
        return (run, error);
    }

    /// <summary>A text writer that may be read from another thread while it is written.</summary>
    internal sealed class LiveWriter : TextWriter
    {
        private readonly System.Text.StringBuilder _text = new();

        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;

        public override void Write(char value)
        {
            lock (_text) _text.Append(value);
        }

        public override void Write(string? value)
        {
            lock (_text) _text.Append(value);
        }

        public override void Write(char[] buffer, int index, int count)
        {
            lock (_text) _text.Append(buffer, index, count);
        }

        public override string ToString()
        {
            lock (_text) return _text.ToString();
        }
    }

    private Task<Run> TuttiAsync(string token, string url, params string[] args) =>
        TuttiAsync(args, new Dictionary<string, string> { ["TUTTI_TOKEN"] = token, ["TUTTI_URL"] = url }, _folder);

    private JobState Job(Guid id) => _node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private static Guid OneId(Run run)
    {
        Assert.True(run.Exit == 0, run.Err);
        var lines = run.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Single(lines);
        return Guid.Parse(lines[0].Trim());
    }

    // L2-260
    [Fact]
    public async Task Local_only_submit_uses_the_connected_node_and_no_factory_sequence()
    {
        var url = _node.OnRealPort();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        var id = OneId(await TuttiAsync(token, url, "submit", "--local-only", "Review the draft"));
        Assert.Equal("Laptop CLI", Job(id).Client!.Name);
        Assert.Empty(_node.Services.GetRequiredService<LedgerStore>().Digest());
    }

    // L2-079 AC1
    [Fact]
    public async Task Submit_prints_one_job_id_and_the_job_is_the_clients_with_the_prompt_as_its_title()
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");

        var id = OneId(await TuttiAsync(token, url, "submit", "Summarise the README"));

        var job = Job(id);
        Assert.Equal("Laptop CLI", job.Client!.Name);
        Assert.Equal(ClientKind.Cli, job.Client.Kind);
        Assert.Equal("Summarise the README", job.Draft.Title);
        Assert.Equal("Summarise the README", job.Draft.Prompt);
        Assert.Equal(JobKind.Custom, job.Draft.Kind);
        Assert.NotNull(job.IdempotencyKey); // made up by tutti, so a retry finds the same job
    }

    [Fact]
    public async Task The_title_is_the_prompts_first_line_cut_at_200_characters_unless_kind_and_title_are_given()
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");

        var long1 = new string('a', 250);
        var first = Job(OneId(await TuttiAsync(token, url, "submit", $"{long1}\nsecond line")));
        Assert.Equal(new string('a', 200), first.Draft.Title);

        var second = Job(OneId(await TuttiAsync(token, url, "--url", url, "submit", "--kind", "review", "--title", "Review the parser",
            "Look at the parser for off-by-one errors")));
        Assert.Equal(JobKind.Review, second.Draft.Kind);
        Assert.Equal("Review the parser", second.Draft.Title);
    }

    // L2-079 AC2
    [Fact]
    public async Task Without_TUTTI_TOKEN_any_command_says_how_to_get_one_and_exits_3()
    {
        foreach (var command in new[] { new[] { "submit", "x" }, new[] { "jobs" } })
        {
            var run = await TuttiAsync(command, new Dictionary<string, string> { ["TUTTI_URL"] = "http://127.0.0.1:9" }, _folder);
            Assert.Equal(3, run.Exit);
            Assert.Equal("TUTTI_TOKEN is not set. Create a client in Tutti, under Clients & network, then export TUTTI_TOKEN=<token>.",
                run.Err.Trim());
            Assert.Equal("", run.Out);
        }
    }

    // L2-079 AC2
    [Fact]
    public async Task A_revoked_token_is_refused_with_Tuttis_reason_and_exits_3()
    {
        var url = _node.OnRealPort();
        var (token, id) = await TokenAsync(_node, "Laptop CLI");
        (await (await _node.CreateSessionClientAsync()).DeleteAsync($"/api/client-tokens/{id}")).EnsureSuccessStatusCode();

        foreach (var command in new[] { new[] { "submit", "x" }, new[] { "jobs" } })
        {
            var run = await TuttiAsync(token, url, command);
            Assert.Equal(3, run.Exit);
            Assert.Equal("Tutti refused the token: This token is not valid. Ask the owner of the computer for a new one.", run.Err.Trim());
        }
    }

    // L2-079 AC3
    [Fact]
    public async Task A_prompt_from_standard_input_with_json_output_a_schema_and_a_time_limit()
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        const string schema = """{ "type": "object", "required": ["fixed"], "properties": { "fixed": { "type": "boolean" } } }""";
        File.WriteAllText(Path.Combine(_folder, "result.json"), schema);

        var run = await TuttiAsync(["submit", "-", "--format", "json", "--schema", "result.json", "--time-limit", "10m"],
            new Dictionary<string, string> { ["TUTTI_TOKEN"] = token, ["TUTTI_URL"] = url }, _folder, stdin: "Fix the flaky test\n");

        var job = Job(OneId(run));
        Assert.Equal("Fix the flaky test", job.Draft.Prompt);
        Assert.Equal("Fix the flaky test", job.Draft.Title);
        Assert.Equal(OutputFormat.Json, job.Draft.Output!.Format);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(schema), JsonNode.Parse(job.Draft.Output.Schema!.Value.GetRawText())));
        Assert.Equal(600, job.Draft.TimeLimitSeconds);
    }

    [Theory]
    [InlineData("90", 90)]
    [InlineData("2h", 7200)]
    [InlineData("1h30m", 5400)]
    [InlineData("90s", 90)]
    public async Task A_time_limit_in_seconds_or_as_a_duration(string given, int seconds)
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        var job = Job(OneId(await TuttiAsync(token, url, "submit", "--time-limit", given, "Run the slow tests")));
        Assert.Equal(seconds, job.Draft.TimeLimitSeconds);
    }

    [Fact]
    public async Task Key_repo_and_callback_go_into_the_job_with_the_secret_from_the_environment()
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        var environment = new Dictionary<string, string>
        {
            ["TUTTI_TOKEN"] = token, ["TUTTI_URL"] = url, ["TUTTI_CALLBACK_SECRET"] = "a-callback-secret-of-32-characters!",
        };

        var run = await TuttiAsync(["submit", "--key", "nightly-2026-12-20", "--repo", "git@github.com:studio/app.git@release/1.2",
            "--callback", "http://127.0.0.1:9/done", "Build the release notes"], environment, _folder);
        var job = Job(OneId(run));
        Assert.Equal("nightly-2026-12-20", job.IdempotencyKey);
        Assert.Equal("git@github.com:studio/app.git", job.Draft.Repository!.Url);
        Assert.Equal("release/1.2", job.Draft.Repository.Ref);
        Assert.Equal("a-callback-secret-of-32-characters!", _node.Services.GetRequiredService<Tutti.Node.Callbacks.CallbackSecrets>().Find(job.JobId)!.Secret);

        // The same key again is the same job, as Tutti promises.
        Assert.Equal(job.JobId, OneId(await TuttiAsync(["submit", "--key", "nightly-2026-12-20", "--repo", "git@github.com:studio/app.git@release/1.2",
            "--callback", "http://127.0.0.1:9/done", "Build the release notes"], environment, _folder)));

        var https = Job(OneId(await TuttiAsync(token, url, "submit", "--repo", "https://github.com/studio/app.git", "Tidy the imports")));
        Assert.Equal("https://github.com/studio/app.git", https.Draft.Repository!.Url);
        Assert.Null(https.Draft.Repository.Ref);
    }

    [Fact]
    public async Task A_callback_without_TUTTI_CALLBACK_SECRET_is_wrong_usage()
    {
        var run = await TuttiAsync("tutti_unused", "http://127.0.0.1:9", "submit", "--callback", "http://127.0.0.1:9/done", "x");
        Assert.Equal(2, run.Exit);
        Assert.Contains("TUTTI_CALLBACK_SECRET", run.Err);
    }

    // L2-079 AC4
    [Fact]
    public async Task When_the_first_answer_is_lost_the_retry_finds_the_same_job()
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        await using var proxy = new DroppingProxy(url, drop: 1);

        var id = OneId(await TuttiAsync(token, proxy.Address, "submit", "Summarise the README"));

        Assert.Equal(1, proxy.Dropped);
        var jobs = await Bearer(_node, token).GetFromJsonAsync<JsonElement>("/api/jobs");
        var only = Assert.Single(jobs.GetProperty("items").EnumerateArray());
        Assert.Equal(id, only.GetProperty("jobId").GetGuid());
    }

    // L2-079 AC5
    [Fact]
    public async Task With_no_computer_accepting_it_prints_the_id_and_the_waiting_message_and_exits_0()
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        await WaitingReasonTests.SetAsync(_node, new JsonObject { ["accepting"] = false });
        var (token, _) = await TokenAsync(_node, "Laptop CLI");

        var run = await TuttiAsync(token, url, "submit", "Summarise the README");

        Assert.Equal(JobStatus.Queued, Job(OneId(run)).Status);
        Assert.Equal("No computer can take this job. None is accepting jobs. It stays queued until an owner turns on Accept jobs, or you cancel it.",
            run.Err.Trim());
    }

    // L2-079 AC6
    [Fact]
    public async Task Jobs_lists_exactly_the_clients_jobs_newest_first_with_id_status_time_and_title()
    {
        var url = _node.OnRealPort();
        await _node.InstallFakeAgentAsync();
        await WaitingReasonTests.SetAsync(_node, new JsonObject { ["accepting"] = false }); // they stay Queued
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        var (other, _) = await TokenAsync(_node, "Report bot");
        var ids = new List<Guid>();
        foreach (var title in new[] { "First job", "Second job", "Third job" })
        {
            ids.Add(OneId(await TuttiAsync(token, url, "submit", title)));
            await Task.Delay(5);
        }
        OneId(await TuttiAsync(other, url, "submit", "Someone else's job"));

        var run = await TuttiAsync(token, url, "jobs");

        Assert.Equal(0, run.Exit);
        var lines = run.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Matches(@"^ID\s+STATUS\s+CREATED\s+TITLE$", lines[0].TrimEnd());
        var rows = lines.Skip(1).ToList();
        Assert.Equal(3, rows.Count);
        Assert.Equal(ids.AsEnumerable().Reverse(), rows.Select(r => Guid.Parse(r[..36])));
        Assert.Matches(@"^\S{36}\s+Queued\s+\d{4}-\d{2}-\d{2} \d{2}:\d{2}\s+Third job$", rows[0].TrimEnd());

        var filtered = await TuttiAsync(token, url, "jobs", "--status", "done");
        Assert.Equal(0, filtered.Exit);
        Assert.Equal("", filtered.Out);
        Assert.Equal("No jobs.", filtered.Err.Trim());

        var unknown = await TuttiAsync(token, url, "jobs", "--status", "sleeping");
        Assert.Equal(4, unknown.Exit);
        Assert.Contains("status: Must be one of", unknown.Err);
    }

    // L2-079 AC7
    [Fact]
    public async Task A_token_given_as_an_argument_is_wrong_usage()
    {
        foreach (var args in new[] { new[] { "submit", "--token", "abc", "x" }, new[] { "jobs", "--token=abc" } })
        {
            var run = await TuttiAsync(args, new Dictionary<string, string>(), _folder);
            Assert.Equal(2, run.Exit);
            Assert.Contains("tutti reads the token only from TUTTI_TOKEN", run.Err);
            Assert.DoesNotContain("abc", run.Err);
        }
    }

    // L2-079 AC8
    [Fact]
    public async Task A_schema_file_that_is_not_json_is_named_with_the_problem_and_nothing_is_sent()
    {
        var url = _node.OnRealPort();
        var (token, _) = await TokenAsync(_node, "Laptop CLI");
        File.WriteAllText(Path.Combine(_folder, "bad.json"), "{ \"type\": \"object\",\n  oops }");

        var run = await TuttiAsync(token, url, "submit", "--schema", "bad.json", "x");

        Assert.Equal(2, run.Exit);
        Assert.StartsWith("bad.json is not valid JSON (line 2, column 3):", run.Err.Trim());
        Assert.Empty((await Bearer(_node, token).GetFromJsonAsync<JsonElement>("/api/jobs")).GetProperty("items").EnumerateArray());

        var missing = await TuttiAsync(token, url, "submit", "--schema", "missing.json", "x");
        Assert.Equal(2, missing.Exit);
        Assert.Equal("Can't read missing.json: there is no such file.", missing.Err.Trim());
    }

    [Theory]
    [InlineData("submit")]
    [InlineData("submit --format yaml x")]
    [InlineData("submit --time-limit soon x")]
    [InlineData("submit --kind chores x")]
    [InlineData("submit --colour x")]
    [InlineData("deploy")]
    [InlineData("")]
    public async Task Wrong_usage_exits_2_with_a_reason_and_no_call(string line)
    {
        var run = await TuttiAsync(line.Split(' ', StringSplitOptions.RemoveEmptyEntries),
            new Dictionary<string, string> { ["TUTTI_TOKEN"] = "tutti_unused", ["TUTTI_URL"] = "http://127.0.0.1:9" }, _folder);
        Assert.Equal(2, run.Exit);
        Assert.NotEqual("", run.Err.Trim());
        Assert.Equal("", run.Out);
    }

    [Fact]
    public async Task Tutti_out_of_reach_exits_5()
    {
        var port = Ports.FreeTcpPort();
        var run = await TuttiAsync("tutti_unused", $"http://127.0.0.1:{port}", "jobs");
        Assert.Equal(5, run.Exit);
        Assert.StartsWith($"Can't reach Tutti at http://127.0.0.1:{port}", run.Err.Trim());
    }

    [Fact]
    public async Task Help_lists_the_commands_and_needs_no_token()
    {
        var run = await TuttiAsync(["--help"], new Dictionary<string, string>(), _folder);
        Assert.Equal(0, run.Exit);
        foreach (var word in new[] { "submit", "jobs", "TUTTI_TOKEN", "TUTTI_URL", "--url" }) Assert.Contains(word, run.Out);
    }

    // L2-079 AC9: the program itself, as the installer puts it on PATH, prints the version in VERSION.
    [Fact]
    public async Task Version_prints_the_version_in_VERSION()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "VERSION"))) root = root.Parent!;
        var expected = File.ReadAllText(Path.Combine(root.FullName, "VERSION")).Trim();

        Assert.Equal(expected, (await TuttiAsync(["--version"], new Dictionary<string, string>(), _folder)).Out.Trim());

        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, UseShellExecute = false };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "tutti.dll"));
        start.ArgumentList.Add("--version");
        using var process = Process.Start(start)!;
        var printed = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.Equal(0, process.ExitCode);
        Assert.Equal(expected, printed.Trim());
    }
}
