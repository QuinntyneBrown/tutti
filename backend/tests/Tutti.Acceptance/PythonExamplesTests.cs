// Traces to: L2-087 (AC1, AC2, AC3: the Python examples)
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;

namespace Tutti.Acceptance;

/// <summary>
/// Runs each example in <c>docs/client-api/examples/python/</c> with Python 3 against a node behind the gateway, with
/// a certificate from a test authority and the variables the reference names.
/// <c>-B</c> keeps Python from writing <c>__pycache__</c> into the repository.
/// </summary>
[Collection(nameof(Examples))]
public sealed partial class PythonExamplesTests : IAsyncDisposable
{
    internal static readonly string Examples = Path.Combine(DocsNode.RepoRoot(), "docs", "client-api", "examples", "python");
    private static readonly string Python = OperatingSystem.IsWindows() ? "python" : "python3";
    private const string Secret = "a long random string of your own";
    private DocsNode? _docs;
    private DocsNode Docs => _docs!;

    public async ValueTask DisposeAsync()
    {
        if (_docs is not null) await _docs.DisposeAsync();
    }

    [GeneratedRegex(@"^Sent job ([0-9a-f-]{36})$", RegexOptions.Multiline)]
    private static partial Regex SentJob();

    [GeneratedRegex(@"Listening on port (\d+)")]
    private static partial Regex Listening();

    /// <summary>A token for "Invoice bot", Tutti's address behind the gateway, and the test authority.</summary>
    private async Task<Dictionary<string, string>> EnvAsync()
    {
        _docs ??= await DocsNode.StartAsync();
        var (token, _) = await Docs.TokenAsync("Invoice bot");
        return new() { ["TUTTI_URL"] = Docs.Url, ["TUTTI_TOKEN"] = token, ["TUTTI_CA_CERT"] = Docs.CaFile };
    }

    internal static Task<ExampleProcess.Run> PythonAsync(string example, IEnumerable<string> args, IReadOnlyDictionary<string, string> env,
        Action<string>? onOut = null) =>
        ExampleProcess.RunAsync(Python, args.Prepend(Path.Combine(Examples, example)).Prepend("-B"), env, Examples, onOut);

    private JobState Job(Guid id) => Docs.Node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private static Guid Sent(ExampleProcess.Run run) =>
        SentJob().Match(run.Err) is { Success: true } m ? Guid.Parse(m.Groups[1].Value) : throw new Xunit.Sdk.XunitException($"No \"Sent job\" line: {run.Err}");

    // L2-087 AC1
    [Fact]
    public async Task Submit_and_wait_prints_the_output_and_exits_by_the_result()
    {
        var env = await EnvAsync();

        Docs.Agent.Script = JobOutputTests.Writes("Five lines about the README.", "Read README.md");
        var text = await PythonAsync("submit_and_wait.py", ["Summarise README.md in five lines."], env);
        Assert.True(text.Exit == 0, text.Err);
        Assert.Equal("Five lines about the README.\n", text.Out);
        Assert.Equal("Summarise README.md in five lines.", Job(Sent(text)).Draft.Title);
        Assert.EndsWith("Succeeded\n", text.Err);

        Docs.Agent.Script = JobOutputTests.Writes("{ \"total\": 3 }", "Counted 3 invoices");
        var json = await PythonAsync("submit_and_wait.py", ["--schema", "total.schema.json", "Count the invoices in invoices/."], env);
        Assert.True(json.Exit == 0, json.Err);
        Assert.Equal("{\n  \"total\": 3\n}\n", json.Out);
        Assert.Equal(Tutti.Node.Jobs.OutputFormat.Json, Job(Sent(json)).Draft.Output!.Format);
        Assert.NotNull(Job(Sent(json)).IdempotencyKey);

        Docs.Agent.Script = JobOutputTests.Writes("{ \"total\": \"three\" }");
        var failed = await PythonAsync("submit_and_wait.py", ["--schema", "total.schema.json", "Count the invoices in invoices/."], env);
        Assert.Equal(1, failed.Exit);
        Assert.Contains("The job failed: The output does not match the schema", failed.Err);
    }

    // L2-087 AC1: whoami.py trusts the authority in TUTTI_CA_CERT, and says what to do without it.
    [Fact]
    public async Task Whoami_trusts_the_authority_in_TUTTI_CA_CERT()
    {
        var env = await EnvAsync();
        var trusted = await PythonAsync("whoami.py", [], env);
        Assert.True(trusted.Exit == 0, trusted.Err);
        Assert.Equal("Signed in as Invoice bot\n", trusted.Out);

        env.Remove("TUTTI_CA_CERT");
        var untrusted = await PythonAsync("whoami.py", [], env);
        Assert.Equal(1, untrusted.Exit);
        Assert.Contains("Tutti's certificate is not trusted", untrusted.Err);
        Assert.Contains("TUTTI_CA_CERT", untrusted.Err);
    }

    // L2-087 AC3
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
        using var bot = Docs.Client(env["TUTTI_TOKEN"]);
        var draft = new JsonObject { ["kind"] = "custom", ["title"] = "Print three lines", ["prompt"] = "Print three lines." };
        using var submitted = await bot.PostAsync("/api/jobs", new StringContent(draft.ToJsonString(), Encoding.UTF8, "application/json"));
        var id = (await submitted.Content.ReadFromJsonAsync<JsonObject>())!["jobId"]!.GetValue<Guid>();

        var printed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var follow = PythonAsync("follow.py", [id.ToString()], env, line => { if (line == "line 1") printed.TrySetResult(); });
        await printed.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var connections = relay.Accepted;
        Assert.True(relay.Cut() > 0, "follow.py had no open connection to cut.");
        release.SetResult();

        var run = await follow;
        Assert.True(run.Exit == 0, run.Err);
        Assert.Equal("line 1\nline 2\nline 3\n", run.Out);
        Assert.True(relay.Accepted > connections, "follow.py never connected again.");
        Assert.Contains("[Running]", run.Err);
        Assert.EndsWith("[Succeeded]\n", run.Err);
    }

    // L2-087 AC1, AC2: Tutti's own callback is accepted; the same callback changed by one byte is refused with 401.
    [Fact]
    public async Task The_callback_handler_accepts_Tuttis_callbacks_and_refuses_a_changed_body()
    {
        var env = await EnvAsync();
        var serverEnv = new Dictionary<string, string> { ["TUTTI_CALLBACK_SECRET"] = Secret };
        await using var server = ExampleProcess.Start(Python, ["-B", Path.Combine(Examples, "callback_server.py"), "0"], serverEnv, Examples);
        await server.WaitForLineAsync(l => Listening().IsMatch(l), TimeSpan.FromSeconds(20));
        var port = int.Parse(Listening().Match(server.Out).Groups[1].Value);

        var withSecret = new Dictionary<string, string>(env) { ["TUTTI_CALLBACK_SECRET"] = Secret };
        var sent = await PythonAsync("submit_and_wait.py", ["--callback", $"http://127.0.0.1:{port}/tutti", "Say done."], withSecret);
        Assert.True(sent.Exit == 0, sent.Err);
        var id = Sent(sent);
        await server.WaitForLineAsync(l => l == $"job.succeeded {id} Succeeded", TimeSpan.FromSeconds(20));

        await using var receiver = await CallbackReceiver.StartAsync();
        using var bot = Docs.Client(env["TUTTI_TOKEN"]);
        var draft = new JsonObject
        {
            ["kind"] = "custom", ["title"] = "Call me back", ["prompt"] = "Say done.",
            ["callback"] = new JsonObject { ["url"] = receiver.Url(), ["secret"] = Secret },
        };
        using var answer = await bot.PostAsync("/api/jobs", new StringContent(draft.ToJsonString(), Encoding.UTF8, "application/json"));
        Assert.True(answer.IsSuccessStatusCode, await answer.Content.ReadAsStringAsync());
        await TestNode.Eventually(() => !receiver.Requests.IsEmpty, 15_000);
        Assert.True(receiver.Requests.TryPeek(out var callback));

        using var http = new HttpClient();
        async Task<HttpStatusCode> PostAsync(byte[] body)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{port}/tutti") { Content = new ByteArrayContent(body) };
            request.Content.Headers.ContentType = new("application/json");
            request.Headers.Add("Tutti-Signature", callback.Header("Tutti-Signature"));
            request.Headers.Add("Tutti-Delivery", Guid.NewGuid().ToString());
            using var response = await http.SendAsync(request);
            return response.StatusCode;
        }

        var bytes = Encoding.UTF8.GetBytes(callback.Body);
        Assert.Equal(HttpStatusCode.NoContent, await PostAsync(bytes));
        bytes[bytes.Length / 2] ^= 0x01;
        Assert.Equal(HttpStatusCode.Unauthorized, await PostAsync(bytes));
        await server.WaitForLineAsync(l => l == "bad signature", TimeSpan.FromSeconds(5));
    }

    // L2-087: every example is described in the reference, and its Certificates section shows Python and requests.
    [Fact]
    public void The_reference_describes_every_example_and_how_Python_trusts_Tutti()
    {
        var reference = File.ReadAllText(Path.Combine(DocsNode.RepoRoot(), "docs", "client-api", "README.md")).ReplaceLineEndings("\n");
        var examples = Directory.Exists(Examples) ? Directory.GetFiles(Examples, "*.py").Select(Path.GetFileName).ToList() : [];
        Assert.NotEmpty(examples);
        var missing = examples.Where(e => !reference.Contains($"examples/python/{e}", StringComparison.Ordinal)).ToList();
        Assert.True(missing.Count == 0, $"Not in the reference: {string.Join(", ", missing)}");

        var start = reference.IndexOf("\n### Python\n", reference.IndexOf("\n## Certificates\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.True(start >= 0, "The Certificates section has no Python part.");
        var end = reference.IndexOf("\n## ", start, StringComparison.Ordinal);
        var python = reference[start..end];
        foreach (var shown in new[] { "ssl.create_default_context(cafile=", "verify=", "REQUESTS_CA_BUNDLE" })
            Assert.True(python.Contains(shown, StringComparison.Ordinal), $"The Python part does not show {shown}.");
    }
}
