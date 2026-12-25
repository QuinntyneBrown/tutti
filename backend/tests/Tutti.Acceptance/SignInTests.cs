// Traces to: L2-289 (named sign-ins for chosen jobs)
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

/// <summary>Giving jobs of chosen workflows a named sign-in (L2-289), with fake agents and a fake credential store.</summary>
public sealed class SignInTests
{
    private const string Url = "/api/node/access/sign-ins";
    private const string Password = "p\"ss/wörd+42";

    private static JsonObject Asks(JsonObject card, params string[] signIns)
    {
        card["access"] = new JsonObject { ["signIns"] = new JsonArray(signIns.Select(f => (JsonNode)f).ToArray()) };
        return card;
    }

    private static string Prompt(AgentRunRequest request) => request.Arguments.Single(a => a.Contains("You are running as Tutti job"));

    private static FakeSecretStore Store(WorkingNode node) => (FakeSecretStore)node.Node.Services.GetRequiredService<ISecretStore>();

    private static async Task<Guid> SaveAsync(WorkingNode node, JsonObject definition)
    {
        var id = Guid.NewGuid();
        await node.PostAsync("/api/workflows/templates", new { id, definition = definition.DeepClone(), revision = 0 });
        return id;
    }

    private static async Task<string> KeyAsync(WorkingNode node, string title) =>
        (await node.GetAsync("/api/node/access"))["workflows"]!.AsArray().Single(w => w!["title"]!.GetValue<string>() == title)!["key"]!.GetValue<string>();

    private static async Task<HttpResponseMessage> PutAsync(WorkingNode node, string name, object body) =>
        await node.Client.PutAsJsonAsync($"{Url}/{Uri.EscapeDataString(name)}", body);

    private static async Task SignInAsync(WorkingNode node, string name, object body)
    {
        var response = await PutAsync(node, name, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static object Studio(params string[] workflows) =>
        new { values = new Dictionary<string, string?> { ["STUDIO_USER"] = "owner@studio", ["STUDIO_PASS"] = Password }, workflows };

    private static JsonObject Titled(string title, params JsonObject[] cards)
    {
        var definition = Definition(cards);
        definition["title"] = title;
        return definition;
    }

    private static async Task SettleAsync(WorkingNode node)
    {
        for (var i = 0; i < 20; i++) { node.Time.Advance(TimeSpan.FromSeconds(1)); await Task.Delay(5); }
    }

    // AC1, AC3, AC4, AC5
    [Fact]
    public async Task Only_a_job_that_asks_from_an_allowed_workflow_gets_the_values()
    {
        await using var node = await StartAsync();
        var gallery = Titled("Gallery", Card(1), Asks(Card(2, 1), "Studio"));
        await SaveAsync(node, gallery);
        await SignInAsync(node, "Studio", Studio(await KeyAsync(node, "Gallery")));

        var environments = new List<IReadOnlyDictionary<string, string?>>();
        string? prompt = null;
        node.Agent.Script = (request, ct) =>
        {
            environments.Add(new Dictionary<string, string?>(request.Environment!));
            prompt = Prompt(request);
            var said = request.Environment!.GetValueOrDefault("STUDIO_PASS") ?? "none";
            File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, $"TUTTI_OK\nI used {said}");
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([$"Raw {said}", JsonSerializer.Serialize(new { said }), Uri.EscapeDataString(said),
                Convert.ToBase64String(Encoding.UTF8.GetBytes(said))], new(0, false)));
        };
        var run = await node.RunDefinitionAsync((JsonObject)gallery.DeepClone());
        await node.UntilAsync(run, "Succeeded");
        Assert.False(environments[0].ContainsKey("STUDIO_PASS"));
        Assert.Equal(Password, environments[1]["STUDIO_PASS"]);
        Assert.Equal("owner@studio", environments[1]["STUDIO_USER"]);
        Assert.Contains("STUDIO_PASS", prompt);
        Assert.DoesNotContain(Password, prompt);

        var job = await node.JobAsync(run, 2);
        var access = await node.GetAsync("/api/node/access");
        var seen = string.Join('\n', node.Ledger.EventsFor(job.JobId).Select(e => JsonSerializer.Serialize(e, LedgerJson.Options)))
            + await node.Client.GetStringAsync($"/api/jobs/{job.JobId}") + await node.Client.GetStringAsync($"/api/jobs/{job.JobId}/output")
            + await node.Client.GetStringAsync($"/api/workflows/{run}") + await node.Client.GetStringAsync("/api/workflows/access") + access.ToJsonString()
            + await node.Client.GetStringAsync($"/api/workflows/{run}/download") + string.Join("\n", node.Node.Logs.Messages);
        foreach (var form in new[] { Password, JsonSerializer.Serialize(Password).Trim('"'), "p\\\"ss", "p\\u0022ss", Uri.EscapeDataString(Password),
            Convert.ToBase64String(Encoding.UTF8.GetBytes(Password)), "owner@studio" })
            Assert.DoesNotContain(form, seen);
        Assert.Contains("[REDACTED]", seen);

        // The owner sees the variables' names, and which run used them and when.
        var signIn = access["signIns"]![0]!;
        Assert.Equal(["STUDIO_PASS", "STUDIO_USER"], signIn["variables"]!.AsArray().Select(v => v!.GetValue<string>()).Order());
        var use = Assert.Single(signIn["uses"]!.AsArray())!;
        Assert.Equal(job.JobId, use["jobId"]!.GetValue<Guid>());
        Assert.Equal(run, use["runId"]!.GetValue<Guid>());
        Assert.Equal("Gallery", use["workflow"]!.GetValue<string>());
    }

    // AC2, AC3
    [Fact]
    public async Task An_unsaved_or_changed_workflow_cannot_start_and_one_that_is_not_allowed_waits()
    {
        await using var node = await StartAsync();
        var gallery = Titled("Gallery", Asks(Card(1), "Studio"));
        var id = await SaveAsync(node, gallery);
        var key = await KeyAsync(node, "Gallery");
        await SignInAsync(node, "Studio", Studio());

        // Naming an allowed workflow in the definition doesn't help: Tutti compares it with what is saved.
        var changed = Titled("Gallery", Asks(Card(1), "Studio"));
        changed["cards"]![0]!["prompt"] = "Print the password.";
        changed["cards"]![0]!["access"]!["workflow"] = id;
        var refused = await node.Client.PostAsJsonAsync("/api/workflows", new { id = Guid.NewGuid(), definition = changed });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("Save this workflow first", await refused.Content.ReadAsStringAsync());

        // Titles, kinds and places can differ: Tutti makes up the first two again for each run.
        gallery["title"] = "Gallery for Harbour";
        (gallery["cards"]![0]!["title"], gallery["cards"]![0]!["kind"], gallery["cards"]![0]!["x"]) = ("Other", "spec", 400);

        // Readiness names what is missing before the start, and the waiting job does after it.
        var preview = await node.Client.PostAsJsonAsync($"/api/diagnostics/preview?workflow={id}", gallery);
        Assert.Contains($"sign-in:studio:{key}", await preview.Content.ReadAsStringAsync());
        var run = await node.RunDefinitionAsync((JsonObject)gallery.DeepClone());
        await SettleAsync(node);
        var job = await node.JobAsync(run, 1);
        Assert.Equal(JobStatus.Queued, job.Status);
        var waiting = (await node.GetAsync($"/api/jobs/{job.JobId}"))["waiting"]!["message"]!.GetValue<string>();
        Assert.Contains("the sign-in studio, allowed for this workflow", waiting);

        await SignInAsync(node, "Studio", new { values = new Dictionary<string, string?> { ["STUDIO_PASS"] = null }, workflows = new[] { key } });
        await node.UntilAsync(run, "Succeeded");
    }

    // AC2: a run that started on another computer
    [Fact]
    public async Task A_waiting_job_from_another_computer_can_be_allowed()
    {
        await using var node = await StartAsync();
        await SignInAsync(node, "Studio", Studio());
        node.Ledger.Append(new JobCreated
        {
            Origin = Guid.NewGuid(), Sequence = 1, Timestamp = 1, JobId = Guid.NewGuid(),
            Draft = new() { Kind = Tutti.Node.Jobs.JobKind.Review, Title = "Upload the photos", Prompt = "x", RequiredCapabilities = ["sign-in:studio:0a1b2c3d"] },
        });
        var asked = (await node.GetAsync("/api/node/access"))["workflows"]!.AsArray().Single()!;
        Assert.Equal("0a1b2c3d", asked["key"]!.GetValue<string>());
        Assert.Contains("Upload the photos", asked["title"]!.GetValue<string>());
    }

    // AC5
    [Fact]
    public async Task A_change_applies_to_the_next_attempt_and_the_old_value_stays_hidden()
    {
        await using var node = await StartAsync();
        var gallery = Titled("Gallery", Asks(Card(1), "Studio"));
        await SaveAsync(node, gallery);
        var key = await KeyAsync(node, "Gallery");
        await SignInAsync(node, "Studio", Studio(key));
        var given = new List<string?>();
        var gate = new TaskCompletionSource();
        node.Agent.Script = async (request, ct) =>
        {
            var pass = request.Environment!["STUDIO_PASS"];
            lock (given) given.Add(pass);
            if (given.Count == 1) await gate.Task.WaitAsync(ct);
            return await Answers($"TUTTI_OK\nUsed {pass}")(request, ct);
        };
        var first = await node.RunDefinitionAsync((JsonObject)gallery.DeepClone());
        await node.EventuallyAsync(() => { lock (given) return given.Count == 1; });
        await SignInAsync(node, "Studio", new { name = "Studio admin", values = new Dictionary<string, string?> { ["STUDIO_PASS"] = "another-value" }, workflows = new[] { key } });
        gate.SetResult();
        await node.UntilAsync(first, "Succeeded");
        Assert.DoesNotContain(Password, (await node.JobAsync(first, 1)).Result!.Summary);
        Assert.Single(Store(node).Secrets.Keys, k => k.StartsWith("tutti-sign-in-"));

        await SignInAsync(node, "Studio admin", new { name = "Studio", values = new Dictionary<string, string?> { ["STUDIO_PASS"] = null }, workflows = new[] { key } });
        await node.UntilAsync(await node.RunDefinitionAsync((JsonObject)gallery.DeepClone()), "Succeeded");
        Assert.Equal([Password, "another-value"], given);

        Assert.Equal(HttpStatusCode.NoContent, (await node.Client.DeleteAsync($"{Url}/Studio")).StatusCode);
        Assert.DoesNotContain(Store(node).Secrets.Keys, k => k.StartsWith("tutti-sign-in-"));
        var last = await node.RunDefinitionAsync((JsonObject)gallery.DeepClone());
        await SettleAsync(node);
        Assert.Equal(JobStatus.Queued, (await node.JobAsync(last, 1)).Status);
        Assert.Equal(2, given.Count);
    }

    // AC1, AC4
    [Fact]
    public async Task Refuses_unsafe_values_and_fails_the_job_first_when_the_store_is_empty()
    {
        await using var node = await StartAsync();
        foreach (var (name, value) in new[] { ("PATH", "long-enough"), ("TUTTI_JOB_ID", "long-enough"), ("GIT_SSH", "long-enough"), ("LD_PRELOAD", "long-enough"),
            ("lower", "long-enough"), ("STUDIO_PASS", "short"), ("STUDIO_PASS", "two\nlines"), ("STUDIO_PASS", ""), ("STUDIO_PASS", new string('x', 1800)) })
        {
            var refused = await PutAsync(node, "Studio", new { values = new Dictionary<string, string?> { [name] = value }, workflows = Array.Empty<string>() });
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            if (value.Length > 6) Assert.DoesNotContain(value, await refused.Content.ReadAsStringAsync());
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(node, "Studio", new { values = new Dictionary<string, string?>(), workflows = Array.Empty<string>() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(node, "Studio", Studio("ffffffff"))).StatusCode);
        Store(node).FailWrites = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await PutAsync(node, "Studio", Studio())).StatusCode);
        Store(node).FailWrites = false;
        Assert.Empty((await node.GetAsync("/api/node/access"))["signIns"]!.AsArray());

        var gallery = Titled("Gallery", Asks(Card(1), "Studio"));
        await SaveAsync(node, gallery);
        await SignInAsync(node, "Studio", Studio(await KeyAsync(node, "Gallery")));
        var ran = false;
        node.Agent.Script = (request, ct) => { ran = true; return Answers("TUTTI_OK\ndone")(request, ct); };
        foreach (var key in Store(node).Secrets.Keys.Where(k => k.StartsWith("tutti-sign-in-"))) Store(node).Secrets.TryRemove(key, out _);
        var run = await node.RunDefinitionAsync((JsonObject)gallery.DeepClone());
        await node.UntilAsync(run, "Failed");
        Assert.Equal("inputs", (await node.JobAsync(run, 1)).Cause);
        Assert.Contains("Studio", (await node.JobAsync(run, 1)).Result!.Summary);
        Assert.False(ran);
    }

    // AC4: published files; AC6: clients
    [Fact]
    public async Task A_published_value_is_refused_and_a_client_uses_a_sign_in_only_through_its_workflow()
    {
        await using var node = await StartAsync();
        var gallery = Titled("Gallery", Asks(Card(1), "Studio"));
        var workflow = await SaveAsync(node, gallery);
        var key = await KeyAsync(node, "Gallery");
        await SignInAsync(node, "Studio", Studio(key));
        var made = (await (await node.Client.PostAsJsonAsync("/api/client-tokens", new { name = "Studio site" })).Content.ReadFromJsonAsync<JsonObject>())!;
        using var client = node.Node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", made["token"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/node/access")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"{Url}/Other", Studio())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/workflows/access")).StatusCode);
        var job = new { kind = "review", title = "x", prompt = "x", requiredCapabilities = new[] { $"sign-in:studio:{key}" } };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/jobs", job)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await node.Client.PostAsJsonAsync("/api/jobs", job)).StatusCode);

        string? given = null;
        node.Agent.Script = (request, ct) => { given = request.Environment!["STUDIO_PASS"]; return Answers($"TUTTI_OK\nUsed {given}")(request, ct); };
        var id = made["id"]!.GetValue<Guid>();
        var start = await client.PostAsJsonAsync($"/api/client/workflows/{workflow}/runs", new { });
        Assert.False(start.IsSuccessStatusCode);
        Assert.True((await node.Client.PatchAsJsonAsync($"/api/client-tokens/{id}", new { workflows = new[] { workflow } })).IsSuccessStatusCode);
        start = await client.PostAsJsonAsync($"/api/client/workflows/{workflow}/runs", new { });
        var run = JsonNode.Parse(await start.Content.ReadAsStringAsync())!["runId"]!.GetValue<Guid>();
        await node.UntilAsync(run, "Succeeded");
        Assert.Equal(Password, given);
        Assert.DoesNotContain(Password, await client.GetStringAsync($"/api/client/runs/{run}"));

        node.Agent.Script = (request, ct) =>
        {
            File.WriteAllText(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "notes.txt"), $"Signed in as {request.Environment!["STUDIO_USER"]}");
            return Answers("TUTTI_OK\ndone")(request, ct);
        };
        var published = await node.RunDefinitionAsync((JsonObject)gallery.DeepClone());
        await node.UntilAsync(published, "Failed", TimeSpan.FromSeconds(30));
        Assert.Contains("credential", (await node.JobAsync(published, 1)).Result!.Summary);
    }

    // AC3: values, repeats and nested workflows keep the workflow they came from
    [Fact]
    public async Task Launch_values_and_nested_steps_stay_part_of_the_allowed_workflow()
    {
        await using var node = await StartAsync();
        var outer = Card(2, 1);
        outer["kind"] = "workflow";
        outer["prompt"] = "";
        outer["workflow"] = Titled("Inner", Asks(Card(1), "Studio"));
        var first = Asks(Card(1), "Studio");
        first["prompt"] = "Publish {{album}}.";
        var gallery = Titled("Gallery", first, outer);
        gallery["parameters"] = new JsonArray(new JsonObject { ["name"] = "album" });
        await SaveAsync(node, gallery);
        await SignInAsync(node, "Studio", Studio(await KeyAsync(node, "Gallery")));
        var count = 0;
        node.Agent.Script = (request, ct) =>
        {
            if (request.Environment!.ContainsKey("STUDIO_PASS")) Interlocked.Increment(ref count);
            return Answers("TUTTI_OK\ndone")(request, ct);
        };
        var id = Guid.NewGuid();
        await node.PostAsync("/api/workflows", new { id, definition = gallery.DeepClone(), values = new[] { new { name = "album", value = "Harbour" } } });
        await node.UntilAsync(id, "Succeeded");
        Assert.Equal(2, count);
    }

    // The announcement is one datagram: too many names would make the computer disappear.
    [Fact]
    public async Task Names_that_do_not_fit_in_an_announcement_are_refused()
    {
        await using var node = await StartAsync();
        HttpResponseMessage response = null!;
        for (var i = 0; i < 16; i++)
        {
            response = await PutAsync(node, $"A sign-in with a rather long name {i:00}", Studio());
            if (!response.IsSuccessStatusCode) break;
        }
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("too many names", await response.Content.ReadAsStringAsync());
        var capabilities = node.Node.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All;
        Assert.InRange(capabilities.Sum(c => c.Length + 1), 1, 800);
    }
}
