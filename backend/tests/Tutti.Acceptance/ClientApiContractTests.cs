// Traces to: L2-084 (AC1, AC2: the client API's OpenAPI document)
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Clients;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Acceptance;

/// <summary>
/// <c>docs/client-api/openapi.yaml</c> against a node behind the gateway (L2-084): the documented requests are sent,
/// every documented answer is provoked, and each answer is checked against its documented status, type, headers and
/// schema. Every client route of the node must be documented, and nothing else.
/// </summary>
public sealed class ClientApiContractTests : IAsyncDisposable
{
    private static readonly string DocumentPath = Path.Combine(DocsNode.RepoRoot(), "docs", "client-api", "openapi.yaml");

    /// <summary>
    /// Documented answers that the walk through the routes does not provoke, and where they are checked instead. A
    /// <c>429</c> on any route comes from the same sign-in limit, checked on <c>GET /api/client</c> below; a stream's
    /// <c>429</c> for 20 open streams is checked by <c>JobEventStreamTests</c> (L2-070 AC6).
    /// </summary>
    private static readonly IReadOnlySet<string> NotProvoked = new HashSet<string>
    {
        "GET /api/client 429", // Ten_failed_sign_ins_lock_the_address_out_as_documented
        "POST /api/jobs 429", "GET /api/jobs 429", "GET /api/jobs/{id} 429", "POST /api/jobs/{id}/cancel 429",
        "GET /api/jobs/{id}/events 429", "GET /api/jobs/{id}/output 429",
        "GET /api/jobs/{id}/artifacts 429", "GET /api/jobs/{id}/artifacts/{artifactId} 429",
        "GET /api/client/job-templates 429", "POST /api/client/job-templates/{id}/jobs 429", "POST /api/client/job-templates/{id}/jobs 503",
        "GET /api/client/workflows 429", "POST /api/client/workflows/{id}/runs 429", "GET /api/client/runs/{id} 429", "GET /api/client/runs/{id}/events 429",
        "POST /api/client/workflows/{id}/runs 503", // Storage that can't be written, as for every other route that stores work
    };

    private readonly OpenApiDocument _document = OpenApiDocument.Load(DocumentPath);
    private readonly HashSet<string> _covered = [];
    private readonly List<string> _failures = [];
    private DocsNode? _docs;

    public async ValueTask DisposeAsync()
    {
        if (_docs is not null) await _docs.DisposeAsync();
    }

    private DocsNode Docs => _docs!;

    private JobState Job(Guid id) => Docs.Node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    /// <summary>Checks <paramref name="response"/> as the documented <paramref name="status"/> answer of an operation.</summary>
    private async Task CheckAsync(string method, string path, int status, HttpResponseMessage response, string? label = null)
    {
        var operation = _document.Find(method, path);
        var where = $"{operation.Name} {status}{(label is null ? "" : $" ({label})")}";
        _covered.Add($"{operation.Name} {status}");
        if ((int)response.StatusCode != status)
        {
            _failures.Add($"{where}: answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            return;
        }
        var documented = _document.Response(operation, status);
        foreach (var (name, header) in documented["headers"] as JsonObject ?? [])
            if (header?["required"]?.GetValue<bool>() == true &&
                !response.Headers.NonValidated.Contains(name) && !response.Content.Headers.NonValidated.Contains(name))
                _failures.Add($"{where}: no {name} header");

        var mediaType = response.Content.Headers.ContentType?.MediaType ?? "";
        var content = documented["content"] as JsonObject ?? [];
        if (!content.ContainsKey(mediaType))
        {
            _failures.Add($"{where}: answered {mediaType}, documented {string.Join(", ", content.Select(c => c.Key))}");
            return;
        }
        if (mediaType == "text/event-stream")
        {
            await CheckEventsAsync(where, response, (JsonObject)content[mediaType]!["x-events"]!);
            return;
        }
        var body = await response.Content.ReadAsStringAsync();
        if (OpenApiDocument.SchemaOf(documented, mediaType) is not { } schema || !mediaType.EndsWith("json", StringComparison.Ordinal)) return;
        foreach (var error in _document.Check(JsonNode.Parse(body), schema))
            _failures.Add($"{where}: {error}\n  {body}");
    }

    /// <summary>Reads a stream to its <c>end</c> and checks each event's data against its documented schema.</summary>
    private async Task CheckEventsAsync(string where, HttpResponseMessage response, JsonObject events)
    {
        using var stream = new SseReader(await response.Content.ReadAsStreamAsync());
        var seen = new List<string>();
        while (true)
        {
            var (name, data) = await stream.NextAsync(timeoutMs: 15_000);
            if (name.StartsWith(':')) continue;
            seen.Add(name);
            if (events[name] is not JsonObject schema)
            {
                _failures.Add($"{where}: an undocumented event {name}");
                continue;
            }
            foreach (var error in _document.Check(JsonNode.Parse(data), schema))
                _failures.Add($"{where}, event {name}: {error}\n  {data}");
            if (name == "end") break;
        }
        if (seen.Count < 2) _failures.Add($"{where}: only {string.Join(", ", seen)}");
    }

    private static HttpRequestMessage Stream(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        return request;
    }

    private static HttpRequestMessage WithOrigin(HttpMethod method, string url)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("Origin", "https://not-allowed.example");
        if (method == HttpMethod.Post) request.Content = JsonContent.Create(new JsonObject());
        return request;
    }

    /// <summary>The request body examples of <c>POST /api/jobs</c>, by name.</summary>
    private IReadOnlyList<(string Name, JsonNode Body)> DraftExamples() =>
        (_document.Find("POST", "/api/jobs").Body["requestBody"]!["content"]!["application/json"]!["examples"] as JsonObject)!
        .Select(e => (e.Key, e.Value!["value"]!.DeepClone())).ToList();

    // L2-084 AC1
    [Fact]
    public async Task Every_documented_route_answers_as_documented()
    {
        _docs = await DocsNode.StartAsync();
        Docs.Agent.Script = (request, ct) =>
        {
            File.WriteAllText(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "invoice.csv"), "total\n3\n");
            return JobOutputTests.Writes("{ \"total\": 3 }", "Read 3 invoices", "Wrote the total")(request, ct);
        };
        var (token, _) = await Docs.TokenAsync("Invoice bot");
        var http = Docs.Client(token);
        var stranger = Docs.Client("tutti_" + new string('A', 43)); // token-shaped, and no token of this node
        var unknown = Guid.NewGuid();

        // GET /api/client
        await CheckAsync("GET", "/api/client", 200, await http.GetAsync("/api/client"));
        await CheckAsync("GET", "/api/client", 401, await stranger.GetAsync("/api/client"));
        await CheckAsync("GET", "/api/client", 403, await http.SendAsync(WithOrigin(HttpMethod.Get, "/api/client")));

        // POST /api/jobs: each documented example, sent while no computer accepts jobs, so each waits with a reason.
        await WaitingReasonTests.SetAsync(Docs.Node, new JsonObject { ["accepting"] = false });
        var sent = new Dictionary<string, Guid>();
        foreach (var (name, body) in DraftExamples())
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/jobs") { Content = JsonContent.Create(body) };
            request.Headers.Add("Idempotency-Key", $"docs-{name}");
            var response = await http.SendAsync(request);
            await CheckAsync("POST", "/api/jobs", 202, response, $"example {name}");
            if (response.IsSuccessStatusCode) sent[name] = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["jobId"]!.GetValue<Guid>();
        }
        Assert.True(sent.Count == DraftExamples().Count, string.Join("\n", _failures));

        // The same key and body again: the first answer, marked as replayed.
        using (var again = new HttpRequestMessage(HttpMethod.Post, "/api/jobs") { Content = JsonContent.Create(DraftExamples()[0].Body) })
        {
            again.Headers.Add("Idempotency-Key", $"docs-{DraftExamples()[0].Name}");
            var replay = await http.SendAsync(again);
            Assert.Equal("true", replay.Headers.GetValues("Idempotency-Replayed").Single());
            await CheckAsync("POST", "/api/jobs", 202, replay, "replayed");
        }
        using (var reused = new HttpRequestMessage(HttpMethod.Post, "/api/jobs") { Content = JsonContent.Create(DraftExamples()[1].Body) })
        {
            reused.Headers.Add("Idempotency-Key", $"docs-{DraftExamples()[0].Name}");
            await CheckAsync("POST", "/api/jobs", 422, await http.SendAsync(reused));
        }
        await CheckAsync("POST", "/api/jobs", 400, await http.PostAsJsonAsync("/api/jobs", new JsonObject { ["kind"] = "poem", ["title"] = "x", ["prompt"] = "x" }));
        await CheckAsync("POST", "/api/jobs", 400, await http.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "x", ["prompt"] = "x", ["callback"] = new JsonObject { ["url"] = "https://example.com/hook", ["secret"] = new string('s', 32) },
        }), "a callback off the home network");
        await CheckAsync("POST", "/api/jobs", 401, await stranger.PostAsJsonAsync("/api/jobs", DraftExamples()[0].Body));
        await CheckAsync("POST", "/api/jobs", 403, await http.SendAsync(WithOrigin(HttpMethod.Post, "/api/jobs")));
        await CheckAsync("POST", "/api/jobs", 413, await http.PostAsJsonAsync("/api/jobs", new JsonObject
        {
            ["title"] = "Too long", ["prompt"] = new string('p', 140 * 1024),
        }));

        // A queued job, with its waiting reason.
        await CheckAsync("GET", "/api/jobs/{id}", 200, await http.GetAsync($"/api/jobs/{sent["text"]}"), "queued");
        // Cancel the jobs that would reach a repository or a callback address, then let the others run.
        await CheckAsync("POST", "/api/jobs/{id}/cancel", 202, await http.PostAsync($"/api/jobs/{sent["repository"]}/cancel", null));
        await CheckAsync("POST", "/api/jobs/{id}/cancel", 202, await http.PostAsync($"/api/jobs/{sent["callback"]}/cancel", null));
        await CheckAsync("GET", "/api/jobs/{id}", 200, await http.GetAsync($"/api/jobs/{sent["callback"]}"), "cancelled, with its callback");
        await WaitingReasonTests.SetAsync(Docs.Node, new JsonObject { ["accepting"] = true });
        var done = sent["json"];
        await TestNode.Eventually(() => Job(done).Status == JobStatus.Succeeded && Job(sent["text"]).Status == JobStatus.Succeeded, 15_000);

        await CheckAsync("GET", "/api/jobs/{id}", 200, await http.GetAsync($"/api/jobs/{done}"), "succeeded");
        await CheckAsync("GET", "/api/jobs/{id}", 404, await http.GetAsync($"/api/jobs/{unknown}"));
        await CheckAsync("GET", "/api/jobs/{id}", 401, await stranger.GetAsync($"/api/jobs/{done}"));
        await CheckAsync("GET", "/api/jobs/{id}", 403, await http.SendAsync(WithOrigin(HttpMethod.Get, $"/api/jobs/{done}")));

        // GET /api/jobs, with the documented query examples.
        var query = string.Join("&", _document.Find("GET", "/api/jobs").Body["parameters"]!.AsArray()
            .Where(p => p!["example"] is not null).Select(p => $"{p!["name"]}={p["example"]}"));
        await CheckAsync("GET", "/api/jobs", 200, await http.GetAsync($"/api/jobs?{query}"), query);
        await CheckAsync("GET", "/api/jobs", 200, await http.GetAsync("/api/jobs?status=done&limit=1"), "a page with a next cursor");
        await CheckAsync("GET", "/api/jobs", 400, await http.GetAsync("/api/jobs?status=finished"));
        await CheckAsync("GET", "/api/jobs", 401, await stranger.GetAsync("/api/jobs"));
        await CheckAsync("GET", "/api/jobs", 403, await http.SendAsync(WithOrigin(HttpMethod.Get, "/api/jobs")));

        await CheckAsync("POST", "/api/jobs/{id}/cancel", 409, await http.PostAsync($"/api/jobs/{done}/cancel", null));
        await CheckAsync("POST", "/api/jobs/{id}/cancel", 404, await http.PostAsync($"/api/jobs/{unknown}/cancel", null));
        await CheckAsync("POST", "/api/jobs/{id}/cancel", 401, await stranger.PostAsync($"/api/jobs/{done}/cancel", null));
        await CheckAsync("POST", "/api/jobs/{id}/cancel", 403, await http.SendAsync(WithOrigin(HttpMethod.Post, $"/api/jobs/{done}/cancel")));

        foreach (var route in new[] { "events", "output" })
        {
            var path = $"/api/jobs/{{id}}/{route}";
            await CheckAsync("GET", path, 200, await http.GetAsync($"/api/jobs/{done}/{route}"), "without a stream");
            await CheckAsync("GET", path, 200, await http.SendAsync(Stream($"/api/jobs/{done}/{route}"), HttpCompletionOption.ResponseHeadersRead), "a stream");
            await CheckAsync("GET", path, 404, await http.GetAsync($"/api/jobs/{unknown}/{route}"));
            await CheckAsync("GET", path, 401, await stranger.GetAsync($"/api/jobs/{done}/{route}"));
            await CheckAsync("GET", path, 403, await http.SendAsync(WithOrigin(HttpMethod.Get, $"/api/jobs/{done}/{route}")));
        }

        // L2-097. A client can list and download publications from its own jobs.
        const string list = "/api/jobs/{id}/artifacts";
        const string download = list + "/{artifactId}";
        var id = Assert.Single(Job(done).Result!.Artifacts!).Id;
        foreach (var path in new[] { list, download })
        {
            var url = path.Replace("{id}", done.ToString()).Replace("{artifactId}", id.ToString());
            await CheckAsync("GET", path, 200, await http.GetAsync(url));
            await CheckAsync("GET", path, 401, await stranger.GetAsync(url));
            await CheckAsync("GET", path, 403, await http.SendAsync(WithOrigin(HttpMethod.Get, url)));
            var missing = path == list ? done : id;
            await CheckAsync("GET", path, 404, await http.GetAsync(url.Replace(missing.ToString(), unknown.ToString())));
        }
        using (var db = Docs.Node.Services.GetRequiredService<NodeDatabase>().Open())
            NodeDatabase.Execute(db, "UPDATE job_artifacts SET content=zeroblob(length(content))");
        await CheckAsync("GET", download, 503, await http.GetAsync($"/api/jobs/{done}/artifacts/{id}"));

        // A node of its own: ten refused sign-ins would lock this address out.
        await Docs.DisposeAsync();
        _docs = await DocsNode.StartAsync();
        Docs.Agent.Script = WorkingNode.Answers("Done.");
        await WaitingReasonTests.SetAsync(Docs.Node, new JsonObject { ["accepting"] = true });
        await CheckJobTemplateRoutesAsync(Docs.Client("tutti_" + new string('A', 43)), unknown);
        await CheckWorkflowRoutesAsync(Docs.Client("tutti_" + new string('A', 43)), unknown);

        var documented = _document.Operations().SelectMany(o => o.Statuses.Select(s => $"{o.Name} {s}")).ToHashSet();
        foreach (var answer in documented.Except(_covered).Except(NotProvoked).Order())
            _failures.Add($"{answer}: documented, but nothing here provokes it");
        foreach (var answer in NotProvoked.Except(documented).Order())
            _failures.Add($"{answer}: listed as not provoked, but not documented");
        Assert.True(_failures.Count == 0, string.Join("\n", _failures));
    }

    /// <summary>L2-317. The routes that list and start saved job templates.</summary>
    private async Task CheckJobTemplateRoutesAsync(HttpClient stranger, Guid unknown)
    {
        const string list = "/api/client/job-templates", start = list + "/{id}/jobs";
        var factory = Docs.Node.Services.GetRequiredService<Tutti.Node.Factory.CurrentFactory>();
        factory.Set(new(Guid.NewGuid(), "Studio", new byte[32]));
        using var owner = await Docs.Node.CreateSessionClientAsync();
        var template = Guid.NewGuid();
        var saved = await owner.PostAsJsonAsync("/api/jobs/templates", new
        {
            id = template,
            revision = 0,
            definition = new
            {
                title = "Release notes",
                prompt = "Write notes for {{service}} in {{format}}.",
                parameters = new object[]
                {
                    new { name = "service" },
                    new { name = "format", defaultValue = "markdown" },
                },
            },
        });
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        var (token, id) = await Docs.TokenAsync("Release website");
        var chosen = await owner.PatchAsJsonAsync($"/api/client-tokens/{id}", new { jobTemplates = new[] { template } });
        Assert.True(chosen.IsSuccessStatusCode, await chosen.Content.ReadAsStringAsync());
        var http = Docs.Client(token);
        var jobs = $"{list}/{template}/jobs";

        await CheckAsync("GET", list, 200, await http.GetAsync(list));
        await CheckAsync("GET", list, 401, await stranger.GetAsync(list));
        await CheckAsync("GET", list, 403, await http.SendAsync(WithOrigin(HttpMethod.Get, list)));

        var examples = _document.Find("POST", start).Body["requestBody"]!["content"]!["application/json"]!["examples"]!.AsObject();
        foreach (var (name, example) in examples)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, jobs) { Content = JsonContent.Create(example!["value"]) };
            request.Headers.Add("Idempotency-Key", "docs-jt-" + name);
            await CheckAsync("POST", start, 202, await http.SendAsync(request), name);
        }
        using (var reused = new HttpRequestMessage(HttpMethod.Post, jobs) { Content = JsonContent.Create(new { parameters = new { service = "other" } }) })
        {
            reused.Headers.Add("Idempotency-Key", "docs-jt-release");
            await CheckAsync("POST", start, 422, await http.SendAsync(reused));
        }
        await CheckAsync("POST", start, 400, await http.PostAsJsonAsync(jobs, new { parameters = new { } }));
        await CheckAsync("POST", start, 401, await stranger.PostAsJsonAsync(jobs, new { }));
        await CheckAsync("POST", start, 403, await http.SendAsync(WithOrigin(HttpMethod.Post, jobs)));
        await CheckAsync("POST", start, 404, await http.PostAsJsonAsync($"{list}/{unknown}/jobs", new { }));
        await CheckAsync("POST", start, 413, await http.PostAsJsonAsync(jobs, new { parameters = new { service = new string('p', 140 * 1024) } }));
        factory.Clear();
        await CheckAsync("POST", start, 409, await http.PostAsJsonAsync(jobs, new { parameters = new { service = "billing" } }));
    }

    /// <summary>L2-285. The routes that start and follow a saved workflow.</summary>
    private async Task CheckWorkflowRoutesAsync(HttpClient stranger, Guid unknown)
    {
        const string list = "/api/client/workflows", start = list + "/{id}/runs", read = "/api/client/runs/{id}", events = read + "/events";
        var factory = Docs.Node.Services.GetRequiredService<Tutti.Node.Factory.CurrentFactory>();
        factory.Set(new(Guid.NewGuid(), "Studio", new byte[32]));
        using var owner = await Docs.Node.CreateSessionClientAsync();
        var definition = WorkingNode.Definition(WorkingNode.Card(1), WorkingNode.Card(2, 1));
        definition["parameters"] = new JsonArray(new JsonObject { ["name"] = "client" });
        definition["cards"]![0]!["prompt"] = "Prepare the gallery for {{client}}.";
        definition["cards"]![1]!["prompt"] = "Use the {{job.style}} style.";
        definition["cards"]![1]!["parameters"] = new JsonArray(new JsonObject { ["name"] = "style", ["defaultValue"] = "plain" });
        var workflow = Guid.NewGuid();
        var saved = await owner.PostAsJsonAsync("/api/workflows/templates", new { id = workflow, definition, revision = 0 });
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        var (token, id) = await Docs.TokenAsync("Studio website");
        var chosen = await owner.PatchAsJsonAsync($"/api/client-tokens/{id}", new { workflows = new[] { workflow } });
        Assert.True(chosen.IsSuccessStatusCode, await chosen.Content.ReadAsStringAsync());
        var http = Docs.Client(token);
        var runs = $"{list}/{workflow}/runs";

        await CheckAsync("GET", list, 200, await http.GetAsync(list));
        await CheckAsync("GET", list, 401, await stranger.GetAsync(list));
        await CheckAsync("GET", list, 403, await http.SendAsync(WithOrigin(HttpMethod.Get, list)));

        var examples = _document.Find("POST", start).Body["requestBody"]!["content"]!["application/json"]!["examples"]!.AsObject();
        var run = Guid.Empty;
        foreach (var (name, example) in examples)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, runs) { Content = JsonContent.Create(example!["value"]) };
            request.Headers.Add("Idempotency-Key", "docs-run-" + name);
            var response = await http.SendAsync(request);
            await CheckAsync("POST", start, 202, response, name);
            if (response.IsSuccessStatusCode) run = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["runId"]!.GetValue<Guid>();
        }
        Assert.True(run != Guid.Empty, string.Join("\n", _failures));
        using (var reused = new HttpRequestMessage(HttpMethod.Post, runs) { Content = JsonContent.Create(new { parameters = new { client = "Another" } }) })
        {
            reused.Headers.Add("Idempotency-Key", "docs-run-gallery");
            await CheckAsync("POST", start, 422, await http.SendAsync(reused));
        }
        await CheckAsync("POST", start, 400, await http.PostAsJsonAsync(runs, new { parameters = new { } }));
        await CheckAsync("POST", start, 401, await stranger.PostAsJsonAsync(runs, new { }));
        await CheckAsync("POST", start, 403, await http.SendAsync(WithOrigin(HttpMethod.Post, runs)));
        await CheckAsync("POST", start, 404, await http.PostAsJsonAsync($"{list}/{unknown}/runs", new { }));
        await CheckAsync("POST", start, 413, await http.PostAsJsonAsync(runs, new { parameters = new { client = new string('p', 140 * 1024) } }));

        foreach (var path in new[] { read, events })
        {
            var url = path.Replace("{id}", run.ToString());
            await CheckAsync("GET", path, 200, await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead));
            await CheckAsync("GET", path, 401, await stranger.GetAsync(url));
            await CheckAsync("GET", path, 403, await http.SendAsync(WithOrigin(HttpMethod.Get, url)));
            await CheckAsync("GET", path, 404, await http.GetAsync(path.Replace("{id}", unknown.ToString())));
        }
        factory.Clear();
        await CheckAsync("POST", start, 409, await http.PostAsJsonAsync(runs, new { parameters = new { client = "Harbour" } }));
    }

    // L2-084 AC1: the sign-in limit, the 429 every route can give.
    [Fact]
    public async Task Ten_failed_sign_ins_lock_the_address_out_as_documented()
    {
        _docs = await DocsNode.StartAsync();
        var stranger = Docs.Client("tutti_" + new string('B', 43));
        for (var i = 0; i < Tutti.Node.Security.SignInLimiter.MaxFailures; i++) Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/api/client")).StatusCode);

        var locked = await stranger.GetAsync("/api/client");
        Assert.NotNull(locked.Headers.RetryAfter);
        await CheckAsync("GET", "/api/client", 429, locked);
        Assert.True(_failures.Count == 0, string.Join("\n", _failures));
    }

    // L2-084 AC2
    [Fact]
    public void Every_client_route_is_documented_and_nothing_else()
    {
        var (undocumented, extra) = Compare(ClientRoutes.All, _document);
        Assert.True(undocumented.Count == 0 && extra.Count == 0, Explain(undocumented, extra));
    }

    // L2-084 AC2: a route the document lacks fails, and is named.
    [Fact]
    public void A_client_route_missing_from_the_document_is_named()
    {
        var trimmed = OpenApiDocument.Parse(File.ReadAllText(DocumentPath));
        trimmed.Root["paths"]!.AsObject().Remove("/api/jobs/{id}/cancel");

        var (undocumented, extra) = Compare(ClientRoutes.All, trimmed);

        Assert.Equal(["POST /api/jobs/{id}/cancel"], undocumented);
        Assert.Empty(extra);
        Assert.Contains("POST /api/jobs/{id}/cancel is a client route that openapi.yaml does not describe", Explain(undocumented, extra));
    }

    private static (IReadOnlyList<string> Undocumented, IReadOnlyList<string> Extra) Compare(IReadOnlyList<string> routes, OpenApiDocument document)
    {
        var described = document.Operations().Select(o => o.Name).ToHashSet();
        return (routes.Where(r => !described.Contains(r)).ToList(), described.Where(d => !routes.Contains(d)).Order().ToList());
    }

    private static string Explain(IReadOnlyList<string> undocumented, IReadOnlyList<string> extra) =>
        string.Join("\n", undocumented.Select(r => $"{r} is a client route that openapi.yaml does not describe.")
            .Concat(extra.Select(r => $"openapi.yaml describes {r}, which is not a client route.")));
}
