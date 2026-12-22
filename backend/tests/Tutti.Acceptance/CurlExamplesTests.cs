// Traces to: L2-085 (AC1, AC2, AC3: the curl examples)
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;

namespace Tutti.Acceptance;

/// <summary>
/// Runs each script in <c>docs/client-api/examples/curl/</c> against a node behind the gateway, with a certificate from a
/// test authority and the variables the reference names.
/// </summary>
[Collection(nameof(Examples))]
public sealed partial class CurlExamplesTests : IAsyncDisposable
{
    internal static readonly string Examples = Path.Combine(DocsNode.RepoRoot(), "docs", "client-api", "examples", "curl");
    private DocsNode? _docs;
    private DocsNode Docs => _docs!;

    public async ValueTask DisposeAsync()
    {
        if (_docs is not null) await _docs.DisposeAsync();
    }

    [GeneratedRegex(@"^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$")]
    private static partial Regex JobId();

    /// <summary>A token for "Invoice bot", Tutti's address behind the gateway, and the test authority.</summary>
    private async Task<Dictionary<string, string>> EnvAsync()
    {
        _docs ??= await DocsNode.StartAsync();
        var (token, _) = await Docs.TokenAsync("Invoice bot");
        return new() { ["TUTTI_URL"] = Docs.Url, ["TUTTI_TOKEN"] = token, ["TUTTI_CA_CERT"] = Docs.CaFile };
    }

    // On Windows CreateProcess would find the WSL launcher in System32 before Git Bash on PATH.
    private static readonly string Bash = OperatingSystem.IsWindows()
        ? (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(dir => Path.Combine(dir, "bash.exe")).FirstOrDefault(File.Exists) ?? "bash"
        : "bash";

    /// <summary>Runs the example script in Bash.</summary>
    internal static Task<ExampleProcess.Run> ScriptAsync(string script, IEnumerable<string> args, IReadOnlyDictionary<string, string> env,
        Action<string>? onOut = null) =>
        ExampleProcess.RunAsync(Bash, args.Prepend(Path.Combine(Examples, script)), env, Examples, onOut);

    private JobState Job(Guid id) => Docs.Node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private Task Ended(Guid id) => TestNode.Eventually(() => Job(id).Status is JobStatus.Succeeded or JobStatus.Failed or JobStatus.Cancelled, 10_000);

    // L2-085 AC1
    [Fact]
    public async Task Each_script_prints_what_the_reference_says()
    {
        var env = await EnvAsync();

        var whoami = await ScriptAsync("whoami.sh", [], env);
        Assert.True(whoami.Exit == 0, whoami.Err);
        Assert.Equal("Signed in as Invoice bot\n", whoami.Out);

        // A text job: the ID, then the output.
        Docs.Agent.Script = JobOutputTests.Writes("Five lines about the README.", "Read README.md");
        var text = await ScriptAsync("submit-text.sh", ["Summarise README.md in five lines."], env);
        Assert.True(text.Exit == 0, text.Err);
        Assert.Matches(JobId(), text.Out.Trim());
        var textId = Guid.Parse(text.Out.Trim());
        Assert.Equal("Summarise README.md in five lines.", Job(textId).Draft.Title);
        await Ended(textId);
        var textOutput = await ScriptAsync("output.sh", [textId.ToString()], env);
        Assert.True(textOutput.Exit == 0, textOutput.Err);
        Assert.Equal("Five lines about the README.\n", textOutput.Out);

        // A JSON job with a schema, a time limit and an idempotency key: sent twice with one key, it is one job.
        Docs.Agent.Script = JobOutputTests.Writes("{ \"total\": 3 }", "Counted 3 invoices");
        var json = await ScriptAsync("submit-json.sh", ["total.schema.json", "Count the invoices in invoices/.", "invoices-2026-12"], env);
        Assert.True(json.Exit == 0, json.Err);
        var jsonId = Guid.Parse(json.Out.Trim());
        var again = await ScriptAsync("submit-json.sh", ["total.schema.json", "Count the invoices in invoices/.", "invoices-2026-12"], env);
        Assert.Equal(json.Out, again.Out);
        var draft = Job(jsonId).Draft;
        Assert.Equal(600, draft.TimeLimitSeconds);
        Assert.Equal(Tutti.Node.Jobs.OutputFormat.Json, draft.Output!.Format);
        await Ended(jsonId);
        Assert.Equal(JobStatus.Succeeded, Job(jsonId).Status);
        var jsonOutput = await ScriptAsync("output.sh", [jsonId.ToString()], env);
        Assert.True(jsonOutput.Exit == 0, jsonOutput.Err);
        Assert.Equal("{\n  \"total\": 3\n}\n", jsonOutput.Out);

        // The list: one line per job, newest first.
        var list = await ScriptAsync("list-jobs.sh", ["done"], env);
        Assert.True(list.Exit == 0, list.Err);
        Assert.Equal($"{jsonId}  Succeeded  Count the invoices in invoices/.\n{textId}  Succeeded  Summarise README.md in five lines.\n", list.Out);

        // Cancel a queued job; a job that has not ended has no output yet.
        await WaitingReasonTests.SetAsync(Docs.Node, new JsonObject { ["accepting"] = false });
        var queued = Guid.Parse((await ScriptAsync("submit-text.sh", ["Wait for me"], env)).Out.Trim());
        var notYet = await ScriptAsync("output.sh", [queued.ToString()], env);
        Assert.Equal(1, notYet.Exit);
        Assert.Equal("The job is Queued: it has no output yet.\n", notYet.Err);
        var cancel = await ScriptAsync("cancel.sh", [queued.ToString()], env);
        Assert.True(cancel.Exit == 0, cancel.Err);
        Assert.Equal($"Cancel requested: {queued} is Cancelled\n", cancel.Out);
    }

    // L2-085 AC1: follow prints each line once, even when its connection drops mid-job, and the statuses on stderr.
    [Fact]
    public async Task Follow_prints_every_line_once_across_a_dropped_connection()
    {
        var env = await EnvAsync();
        await using var relay = new TcpRelay(new Uri(Docs.Url).Port);
        env["TUTTI_URL"] = $"https://localhost:{relay.Port}";

        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Docs.Agent.Streaming = async (request, write, ct) =>
        {
            await write("line 1");
            await release.Task.WaitAsync(ct);
            await write("line 2");
            await write("line 3");
            return new AgentRunResult(0, false);
        };
        var id = Guid.Parse((await ScriptAsync("submit-text.sh", ["Print three lines"], env)).Out.Trim());

        var printed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var follow = ScriptAsync("follow.sh", [id.ToString()], env, line => { if (line == "line 1") printed.TrySetResult(); });
        await printed.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var connections = relay.Accepted;
        Assert.True(relay.Cut() > 0, "follow.sh had no open connection to cut.");
        release.SetResult();

        var run = await follow;
        Assert.True(run.Exit == 0, run.Err);
        Assert.Equal("line 1\nline 2\nline 3\n", run.Out);
        Assert.True(relay.Accepted > connections, "follow.sh never connected again.");
        Assert.Contains("[Running]", run.Err);
        Assert.EndsWith("[Succeeded]\n", run.Err);
    }

    // L2-085 AC1, AC2: a real callback checks out; changed by one byte, it does not.
    [Fact]
    public async Task The_signature_check_passes_a_real_callback_and_fails_a_changed_one()
    {
        var env = await EnvAsync();
        await using var receiver = await CallbackReceiver.StartAsync();
        const string secret = "a long random string of your own";
        using var bot = Docs.Client(env["TUTTI_TOKEN"]);
        var draft = new JsonObject
        {
            ["kind"] = "custom", ["title"] = "Call me back", ["prompt"] = "Say done.",
            ["callback"] = new JsonObject { ["url"] = receiver.Url(), ["secret"] = secret },
        };
        using var answer = await bot.PostAsync("/api/jobs", new StringContent(draft.ToJsonString(), Encoding.UTF8, "application/json"));
        Assert.True(answer.IsSuccessStatusCode, await answer.Content.ReadAsStringAsync());
        await TestNode.Eventually(() => !receiver.Requests.IsEmpty, 15_000);
        Assert.True(receiver.Requests.TryPeek(out var callback));

        var folder = Directory.CreateTempSubdirectory("tutti-callback-").FullName;
        try
        {
            var body = Path.Combine(folder, "body.json");
            await File.WriteAllBytesAsync(body, Encoding.UTF8.GetBytes(callback.Body));
            var check = new Dictionary<string, string> { ["TUTTI_CALLBACK_SECRET"] = secret };

            var good = await ScriptAsync("verify-signature.sh", [callback.Header("Tutti-Signature"), body], check);
            Assert.True(good.Exit == 0, good.Err + good.Out);
            Assert.Equal("good signature\n", good.Out);

            var bytes = Encoding.UTF8.GetBytes(callback.Body);
            bytes[bytes.Length / 2] ^= 0x01; // one byte changed
            await File.WriteAllBytesAsync(body, bytes);
            var bad = await ScriptAsync("verify-signature.sh", [callback.Header("Tutti-Signature"), body], check);
            Assert.Equal(1, bad.Exit);
            Assert.Equal("bad signature\n", bad.Out);
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    // L2-085: every script is described in the reference, and every script the reference names exists.
    [Fact]
    public void The_reference_describes_every_script()
    {
        var reference = File.ReadAllText(Path.Combine(DocsNode.RepoRoot(), "docs", "client-api", "README.md"));
        var scripts = Directory.Exists(Examples) ? Directory.GetFiles(Examples, "*.sh").Select(Path.GetFileName).ToList() : [];
        Assert.NotEmpty(scripts);
        var missing = scripts.Where(s => !reference.Contains($"examples/curl/{s}", StringComparison.Ordinal)).ToList();
        Assert.True(missing.Count == 0, $"Not in the reference: {string.Join(", ", missing)}");
    }

    // L2-085 AC3
    [Fact]
    public void The_certificate_section_shows_curl_on_macOS_Linux_and_Windows()
    {
        var reference = File.ReadAllText(Path.Combine(DocsNode.RepoRoot(), "docs", "client-api", "README.md")).ReplaceLineEndings("\n");
        var start = reference.IndexOf("\n## Certificates\n", StringComparison.Ordinal);
        Assert.True(start >= 0, "The reference has no Certificates section.");
        var end = reference.IndexOf("\n## ", start + 4, StringComparison.Ordinal);
        var section = end < 0 ? reference[start..] : reference[start..end];

        foreach (var (system, command) in new[] { ("macOS", "/usr/bin/curl"), ("Linux", "--cacert tutti-ca.pem"), ("Windows", "curl.exe --ssl-no-revoke") })
        {
            var heading = section.IndexOf($"### curl on {system}", StringComparison.Ordinal);
            Assert.True(heading >= 0, $"No heading for curl on {system}.");
            var next = section.IndexOf("\n### ", heading + 4, StringComparison.Ordinal);
            var part = next < 0 ? section[heading..] : section[heading..next];
            Assert.True(part.Contains("```", StringComparison.Ordinal) && part.Contains(command, StringComparison.Ordinal),
                $"curl on {system} shows no command with {command}.");
        }
    }
}
