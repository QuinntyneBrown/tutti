// Traces to: L2-314. Owner job template CRUD, parameters, execution and .job.json exchange.
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

public sealed class JobTemplateTests
{
    private const string Templates = "/api/jobs/templates";
    private const string RunUrl = "/api/jobs/templated";
    private static readonly FactoryMembership Factory = new(Guid.NewGuid(), "Job Template Studio", new byte[32]);

    private static JsonObject Param(string name, string? defaultValue = null, JsonObject? wizard = null)
    {
        var p = new JsonObject { ["name"] = name };
        if (defaultValue is not null) p["defaultValue"] = defaultValue;
        if (wizard is not null) p["wizard"] = wizard;
        return p;
    }

    private static JsonObject Val(string name, string value, int? cardId = null)
    {
        var v = new JsonObject { ["name"] = name, ["value"] = value };
        if (cardId.HasValue) v["cardId"] = cardId.Value;
        return v;
    }

    private static JsonObject Definition(string title = "Release notes", string prompt = "Write release notes for {{service}} in {{format}}.")
    {
        return new JsonObject
        {
            ["title"] = title,
            ["prompt"] = prompt,
            ["priority"] = "high",
            ["maxAttempts"] = 2,
            ["pushBranch"] = true,
            ["modelTier"] = "deep-work",
            ["repository"] = new JsonObject { ["url"] = "https://example.org/app", ["ref"] = "main" },
            ["requiredCapabilities"] = new JsonArray("os:macos"),
            ["parameters"] = new JsonArray(
                Param("service", null, new JsonObject { ["order"] = 1, ["question"] = "Which service?", ["hint"] = "Short name", ["tooltip"] = "Repo folder name", ["example"] = "billing" }),
                Param("format", "markdown")),
        };
    }

    private static JsonObject SaveRequest(Guid? id = null, JsonObject? definition = null, int revision = 0) =>
        new()
        {
            ["id"] = id ?? Guid.NewGuid(),
            ["definition"] = definition ?? Definition(),
            ["revision"] = revision,
        };

    [Fact]
    public async Task Job_templates_survive_restart_without_creating_jobs_and_runs_outlive_delete()
    {
        var dir = Directory.CreateTempSubdirectory("tutti-job-templates-");
        try
        {
            var body = SaveRequest();
            var id = body["id"]!.GetValue<Guid>();
            var uri = $"{Templates}/{id}";
            await using (var node = TestNode.WithData(dir.FullName).JoinFactory(Factory))
            {
                var owner = await node.CreateSessionClientAsync();
                var saved = await owner.PostAsJsonAsync(Templates, body);
                Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
                var savedJson = (await saved.Content.ReadFromJsonAsync<JsonObject>())!;
                Assert.Equal(1, savedJson["revision"]!.GetValue<int>());
                Assert.Empty((await owner.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());
            }

            await using var restarted = TestNode.WithData(dir.FullName).JoinFactory(Factory);
            var client = await restarted.CreateSessionClientAsync();
            var list = (await client.GetFromJsonAsync<JsonArray>(Templates))!;
            var summary = Assert.Single(list)!.AsObject();
            Assert.Equal("Release notes", summary["title"]!.GetValue<string>());
            Assert.Equal(2, summary["parameterCount"]!.GetValue<int>());
            Assert.Equal(1, summary["revision"]!.GetValue<int>());
            Assert.Equal("deep-work", summary["modelTier"]!.GetValue<string>());
            Assert.Null(summary["definition"]);

            var copy = (await client.GetFromJsonAsync<JsonObject>(uri))!;
            Assert.Equal(1, copy["revision"]!.GetValue<int>());
            Assert.True(JsonNode.DeepEquals(body["definition"], copy["definition"]));

            var run = await client.PostAsJsonAsync(RunUrl, new JsonObject
            {
                ["definition"] = copy["definition"]!.DeepClone(),
                ["values"] = new JsonArray(Val("service", "billing")),
                ["templateId"] = id,
            });
            Assert.Equal(HttpStatusCode.Accepted, run.StatusCode);
            var jobId = (await run.Content.ReadFromJsonAsync<JsonObject>())!["jobId"]!.GetValue<Guid>();
            var job = (await client.GetFromJsonAsync<JsonObject>($"/api/jobs/{jobId}"))!;
            Assert.Equal("Write release notes for billing in markdown.", job["draft"]!["prompt"]!.GetValue<string>());
            Assert.Equal("deep-work", job["draft"]!["modelTier"]!.GetValue<string>());
            Assert.Equal("high", job["draft"]!["priority"]!.GetValue<string>());
            Assert.Equal(2, job["draft"]!["maxAttempts"]!.GetValue<int>());
            Assert.True(job["draft"]!["pushBranch"]!.GetValue<bool>());
            Assert.Equal("https://example.org/app", job["draft"]!["repository"]!["url"]!.GetValue<string>());
            Assert.Equal("os:macos", job["draft"]!["requiredCapabilities"]![0]!.GetValue<string>());

            // Saved template and defaults are unchanged after run.
            Assert.True(JsonNode.DeepEquals(copy, await client.GetFromJsonAsync<JsonObject>(uri)));

            // Deleting leaves existing job untouched.
            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(uri + "?revision=1")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(uri)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/jobs/{jobId}")).StatusCode);
            Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Templates))!);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task Retries_are_idempotent_stale_writes_conflict_list_is_sorted_and_leave_clears()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();
        var body = SaveRequest(definition: Definition(title: "zeta job"));
        var uri = $"{Templates}/{body["id"]!.GetValue<Guid>()}";

        async Task<int> Save(JsonObject payload)
        {
            var r = await client.PostAsJsonAsync(Templates, payload);
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            return (await r.Content.ReadFromJsonAsync<JsonObject>())!["revision"]!.GetValue<int>();
        }

        Assert.All(await Task.WhenAll(Save(body), Save(body)), rev => Assert.Equal(1, rev));
        body["revision"] = 1;
        body["definition"]!["title"] = "Zeta updated";
        Assert.Equal(2, await Save(body));
        Assert.Equal(2, await Save(body));

        body["definition"]!["title"] = "Stale overwrite";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(Templates, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync(uri + "?revision=1")).StatusCode);
        Assert.Equal("Zeta updated", (await client.GetFromJsonAsync<JsonObject>(uri))!["definition"]!["title"]!.GetValue<string>());

        var alpha = SaveRequest(definition: Definition(title: "alpha job"));
        Assert.Equal(1, await Save(alpha));
        var list = (await client.GetFromJsonAsync<JsonArray>(Templates))!;
        Assert.Equal(["alpha job", "Zeta updated"], list.Select(i => i!["title"]!.GetValue<string>()).ToArray());

        node.Services.GetRequiredService<LedgerStore>().ClearAll();
        Assert.Empty((await client.GetFromJsonAsync<JsonArray>(Templates))!);
    }

    [Fact]
    public async Task Parameters_follow_workflow_rules_single_pass_limits_and_literal_braces()
    {
        await using var node = new TestNode().JoinFactory(Factory);
        var client = await node.CreateSessionClientAsync();

        // Invalid name, duplicate name, unknown ref, out-of-scope job.x ref, invalid wizard order/length.
        var badName = Definition();
        badName["parameters"]![0]!["name"] = "1bad";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Templates, SaveRequest(definition: badName))).StatusCode);

        var dupName = Definition();
        dupName["parameters"] = new JsonArray(Param("service"), Param("service"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Templates, SaveRequest(definition: dupName))).StatusCode);

        var unknownRef = Definition(prompt: "Do {{missing}}");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Templates, SaveRequest(definition: unknownRef))).StatusCode);

        var scopedRef = Definition(prompt: "Do {{job.service}}");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Templates, SaveRequest(definition: scopedRef))).StatusCode);

        var badWizard = Definition();
        badWizard["parameters"]![0]!["wizard"]!["order"] = 0;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Templates, SaveRequest(definition: badWizard))).StatusCode);

        var longHint = Definition();
        longHint["parameters"]![0]!["wizard"]!["hint"] = new string('h', 501);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Templates, SaveRequest(definition: longHint))).StatusCode);

        // Unparameterized literal double braces stay intact.
        var literal = new JsonObject { ["title"] = "Literal", ["prompt"] = "Keep {{not_a_param}} as is" };
        var litRun = await client.PostAsJsonAsync(RunUrl, new JsonObject { ["definition"] = literal });
        Assert.Equal(HttpStatusCode.Accepted, litRun.StatusCode);
        var litId = (await litRun.Content.ReadFromJsonAsync<JsonObject>())!["jobId"]!.GetValue<Guid>();
        var litJob = (await client.GetFromJsonAsync<JsonObject>($"/api/jobs/{litId}"))!;
        Assert.Equal("Keep {{not_a_param}} as is", litJob["draft"]!["prompt"]!.GetValue<string>());

        // Single-pass non-recursive substitution.
        var singlePass = await client.PostAsJsonAsync(RunUrl, new JsonObject
        {
            ["definition"] = Definition(),
            ["values"] = new JsonArray(Val("service", "{{format}}"), Val("format", "PDF")),
        });
        Assert.Equal(HttpStatusCode.Accepted, singlePass.StatusCode);
        var spId = (await singlePass.Content.ReadFromJsonAsync<JsonObject>())!["jobId"]!.GetValue<Guid>();
        var spJob = (await client.GetFromJsonAsync<JsonObject>($"/api/jobs/{spId}"))!;
        Assert.Equal("Write release notes for {{format}} in PDF.", spJob["draft"]!["prompt"]!.GetValue<string>());

        // Missing required value, blank value, cardId, > 65,536 expanded prompt rejected.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(RunUrl, new JsonObject
        {
            ["definition"] = Definition(),
        })).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(RunUrl, new JsonObject
        {
            ["definition"] = Definition(),
            ["values"] = new JsonArray(Val("service", "   ")),
        })).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(RunUrl, new JsonObject
        {
            ["definition"] = Definition(),
            ["values"] = new JsonArray(Val("service", "ok", cardId: 1)),
        })).StatusCode);

        var hugeDef = Definition(prompt: "{{a}}{{b}}");
        hugeDef["parameters"] = new JsonArray(Param("a"), Param("b"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(RunUrl, new JsonObject
        {
            ["definition"] = hugeDef,
            ["values"] = new JsonArray(Val("a", new string('x', 40_000)), Val("b", new string('y', 30_000))),
        })).StatusCode);

        // Reject sign-in capabilities and publish without repository.
        var signIn = new JsonObject
        {
            ["title"] = "Bad sign-in",
            ["prompt"] = "Do work",
            ["requiredCapabilities"] = new JsonArray("sign-in:app"),
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Templates, SaveRequest(definition: signIn))).StatusCode);
        var publishNoRepo = new JsonObject
        {
            ["title"] = "Bad publish",
            ["prompt"] = "Do work",
            ["requiredCapabilities"] = new JsonArray("git:publish"),
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Templates, SaveRequest(definition: publishNoRepo))).StatusCode);
    }

    [Fact]
    public async Task Job_template_file_exchange_round_trips_and_rejects_bad_files()
    {
        await using var source = new TestNode().JoinFactory(Factory);
        var owner = await source.CreateSessionClientAsync();
        var body = SaveRequest();
        var id = body["id"]!.GetValue<Guid>();
        (await owner.PostAsJsonAsync(Templates, body)).EnsureSuccessStatusCode();

        var download = await owner.GetAsync($"{Templates}/{id}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/json", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("release-notes.job.json", download.Content.Headers.ContentDisposition!.FileNameStar);
        Assert.True(download.Headers.CacheControl?.NoStore);
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());
        var bytes = await download.Content.ReadAsByteArrayAsync();
        var file = JsonNode.Parse(bytes)!.AsObject();
        Assert.Equal("tutti.job", file["format"]!.GetValue<string>());
        Assert.Equal(1, file["version"]!.GetValue<int>());
        Assert.True(JsonNode.DeepEquals(body["definition"], file["definition"]));

        // Upload on another factory creates no template or job.
        await using var dest = new TestNode().JoinFactory(new(Guid.NewGuid(), "Second", new byte[32]));
        var other = await dest.CreateSessionClientAsync();
        var uploaded = await other.PostAsync($"{Templates}/upload", new ByteArrayContent(bytes));
        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        Assert.True(JsonNode.DeepEquals(body["definition"], await uploaded.Content.ReadFromJsonAsync<JsonObject>()));
        Assert.Empty((await other.GetFromJsonAsync<JsonArray>(Templates))!);
        Assert.Empty((await other.GetFromJsonAsync<JsonObject>("/api/jobs"))!["items"]!.AsArray());

        // Draft download.
        var edited = Definition(title: "../My Draft\n2026");
        var draftDl = await other.PostAsJsonAsync($"{Templates}/download", edited);
        Assert.Equal(HttpStatusCode.OK, draftDl.StatusCode);
        Assert.Equal("my-draft-2026.job.json", draftDl.Content.Headers.ContentDisposition!.FileNameStar);

        // Wrong version, malformed JSON, duplicate key, oversized.
        var wrongVer = file.DeepClone().AsObject();
        wrongVer["version"] = 2;
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsync($"{Templates}/upload", new StringContent(wrongVer.ToJsonString(), Encoding.UTF8, "application/json"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsync($"{Templates}/upload", new StringContent("{\"format\":\"tutti.job\",\"format\":\"tutti.job\",\"version\":1,\"definition\":{\"title\":\"a\",\"prompt\":\"b\"}}", Encoding.UTF8, "application/json"))).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await other.PostAsync($"{Templates}/upload", new StringContent(new string('a', 1024 * 1024 + 10), Encoding.UTF8, "application/json"))).StatusCode);
    }

    [Fact]
    public async Task Job_templates_enforce_owner_session_client_token_and_membership_protections()
    {
        await using var node = new TestNode();
        var owner = await node.CreateSessionClientAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await owner.GetAsync(Templates)).StatusCode);

        node.JoinFactory(Factory);
        var unauth = node.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await unauth.GetAsync(Templates)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await unauth.PostAsJsonAsync(Templates, SaveRequest())).StatusCode);

        var tokenResp = await owner.PostAsJsonAsync("/api/client-tokens", new { name = "Job template test" });
        var secret = (await tokenResp.Content.ReadFromJsonAsync<JsonObject>())!["token"]!.GetValue<string>();
        unauth.DefaultRequestHeaders.Authorization = new("Bearer", secret);
        Assert.Equal(HttpStatusCode.Forbidden, (await unauth.GetAsync(Templates)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await unauth.PostAsJsonAsync(RunUrl, new JsonObject { ["definition"] = Definition() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await unauth.DeleteAsync($"{Templates}/{Guid.NewGuid()}?revision=1")).StatusCode);
    }
}
