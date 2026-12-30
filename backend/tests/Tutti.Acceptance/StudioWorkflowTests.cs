// Traces to: L2-291 (shared workflows for a photography studio)
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Tutti.Acceptance.Support;
using Tutti.Node.Seams;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>
/// The shared studio workflows (L2-291), each run by a fake agent against <see cref="FakeStudio"/>. The agent sends only
/// requests that its prompt lists, so a list that is too short fails the run and one that is too long fails the check.
/// </summary>
public sealed partial class StudioWorkflowTests : IDisposable
{
    private const string Combined = "studio-finished-shoot";
    private static readonly string Folder = Path.Combine(DocsNode.RepoRoot(), "docs", "workflows");
    private readonly string _photos = Directory.CreateTempSubdirectory("tutti-shoot-").FullName;

    public StudioWorkflowTests()
    {
        foreach (var name in new[] { "a.jpg", "b.jpg", "c.jpg" }) File.WriteAllBytes(Path.Combine(_photos, name), Picture(name));
    }

    public void Dispose()
    {
        try { Directory.Delete(_photos, recursive: true); } catch (IOException) { }
    }

    private static byte[] Picture(string name) => [0xFF, 0xD8, 0xFF, (byte)name[0]];

    // ---- What each workflow is run with, what its agent plans, and what the studio holds after

    private sealed record Scenario(string[] Values, Action<FakeStudio> Seed, Func<FakeStudio, string, JsonArray> Plan, Action<FakeStudio> Check, string Refuse);

    private static JsonObject Change(string what, string method, string path, JsonObject? body, string find, JsonObject where) =>
        new() { ["what"] = what, ["method"] = method, ["path"] = path, ["body"] = body, ["find"] = new JsonObject { ["path"] = find, ["where"] = where } };

    private static JsonObject Create(string list, JsonObject body, string key) =>
        Change("Add", "POST", "/api/admin/" + list, body, "/api/admin/" + list, new() { [key] = body[key]!.DeepClone() });

    private static JsonObject Set(string path, JsonObject body, int version)
    {
        var where = body.DeepClone().AsObject();
        body["expectedVersion"] = version;
        return Change("Change", "PUT", "/api/admin/" + path, body, "/api/admin/" + path, where);
    }

    private static string Id(FakeStudio studio, string list) => studio.List(list)[0]["id"]!.GetValue<string>();
    private static void Session(FakeStudio studio) => studio.Add("sessions", new() { ["name"] = "Lake portraits", ["clientIds"] = new JsonArray(), ["state"] = "Active" });
    private static void Photos(FakeStudio studio)
    {
        Session(studio);
        foreach (var name in new[] { "a.jpg", "b.jpg", "c.jpg" }) studio.Add("photos", new() { ["name"] = name, ["sessionId"] = Id(studio, "sessions"), ["state"] = "Ready" });
    }

    private static JsonArray Clients(FakeStudio studio)
    {
        var session = "/api/admin/sessions/" + Id(studio, "sessions");
        return
        [
            Change("Invite", "POST", "/api/admin/invitations", new() { ["email"] = "ada@example.test" }, "/api/admin/clients", new() { ["email"] = "ada@example.test" }),
            Change("Give the gallery", "PUT", session + "/clients", new() { ["clientIds"] = new JsonArray("{1.id}"), ["expectedVersion"] = 1 }, session, new() { ["clientIds"] = new JsonArray("{1.id}") }),
        ];
    }

    private static JsonArray Gallery(FakeStudio studio) =>
        [Create("public-galleries", new() { ["title"] = "By the lake", ["slug"] = "by-the-lake", ["photoIds"] = new JsonArray([.. studio.List("photos").Take(2).Select(p => p["id"]!.DeepClone())]), ["published"] = true }, "slug")];

    private static readonly Dictionary<string, Scenario> Scenarios = new()
    {
        ["studio-account-access"] = new([], _ => { }, (_, _) => [], s => Assert.Equal("/api/auth/recovery", Assert.Single(s.Changes).Path), "recovery"),
        ["studio-setup"] = new(["Changes=Two softboxes"], s => s.Send("GET", "/api/admin/studio-details"), (_, _) =>
        [
            Set("studio-details", new() { ["phone"] = "416 555 0100" }, 0),
            Create("studios", new() { ["name"] = "Loft" }, "name"),
            Create("photographers", new() { ["name"] = "Sam" }, "name"),
            Set("photographers/{3.id}/schedule", new() { ["workingWindows"] = new JsonArray() }, 0),
            Create("equipment", new() { ["name"] = "Softbox", ["quantity"] = 2 }, "name"),
            Create("vendors", new() { ["name"] = "Glow" }, "name"),
        ], s =>
        {
            Assert.Equal("416 555 0100", s.Single("studio-details")["phone"]!.GetValue<string>());
            foreach (var list in new[] { "studios", "photographers", "equipment", "vendors" }) Assert.Single(s.List(list));
        }, "equipment"),
        ["studio-prices"] = new(["Changes=Weddings 250 an hour"], _ => { }, (_, _) =>
        [
            Set("rates", new() { ["wedding"] = "250.00" }, 0), Set("discounts", new() { ["threshold"] = 120 }, 0),
            Create("print-options", new() { ["name"] = "Large", ["unitPrice"] = "45.00" }, "name"),
        ], s => Assert.Equal("45.00", Assert.Single(s.List("print-options"))["unitPrice"]!.GetValue<string>()), "discounts"),
        ["studio-website"] = new(["Changes=A spring offer"], _ => { }, (_, _) =>
        [
            Change("Publish", "PUT", "/api/admin/content/home", new() { ["heading"] = "Hello", ["publish"] = true, ["expectedVersion"] = 0 }, "/api/admin/content", new() { ["pageKey"] = "home", ["publishedHeading"] = "Hello" }),
            Create("promotions", new() { ["title"] = "Spring", ["published"] = true }, "title"),
        ], s => Assert.True(Assert.Single(s.List("promotions"))["published"]!.GetValue<bool>()), "promotions"),
        ["studio-blog-article"] = new(["Brief=How we light"], _ => { }, (_, _) =>
        [
            Change("Save", "POST", "/blog/api/articles", new() { ["title"] = "Light", ["body"] = "Words", ["abstract"] = "Short" }, "/blog/api/articles", new() { ["title"] = "Light" }),
            Change("Publish", "PATCH", "/blog/api/articles/{1.articleId}/publish", new() { ["published"] = true }, "/blog/api/articles/{1.articleId}", new() { ["published"] = true }),
        ], s => Assert.True(Assert.Single(s.List("articles"))["published"]!.GetValue<bool>()), "publish"),
        ["studio-inbox"] = new([], s => { s.Add("inquiries", new() { ["state"] = "Submitted" }); s.Add("print-requests", new() { ["state"] = "Submitted" }); }, (s, _) =>
            [.. new[] { "inquiries", "print-requests" }.Select(l => $"/api/admin/{l}/{Id(s, l)}").Select(p => (JsonNode)Change("Mark as reviewed", "POST", p + "/review", new() { ["expectedVersion"] = 1 }, p, new() { ["state"] = "Reviewed" }))],
            s => Assert.All(s.List("inquiries").Concat(s.List("print-requests")), r => Assert.Equal("Reviewed", r["state"]!.GetValue<string>())), "print-requests"),
        ["studio-sessions"] = new(["Changes=Lake portraits on 3 May"], _ => { }, (_, _) => [Create("sessions", new() { ["name"] = "Lake portraits" }, "name")], s => Assert.Single(s.List("sessions")), "sessions"),
        ["studio-photo-upload"] = new(["Session=Lake portraits"], Session, (_, _) => [], s => Assert.Equal(3, s.List("photos").Count), "complete"),
        ["studio-photo-review"] = new(["Session=Lake portraits"], Photos, (_, _) => [], s => Assert.Empty(s.Changes), "none"),
        ["studio-photo-suggestions"] = new(["Session=Lake portraits"], Photos, (_, _) => [], s => Assert.All(s.Changes, c => Assert.EndsWith("/analysis", c.Path)), "analysis"),
        ["studio-client-gallery"] = new(["Session=Lake portraits", "Clients=ada@example.test"], Session, (s, _) => Clients(s),
            s => Assert.Equal(Id(s, "clients"), Assert.Single(s.List("sessions")[0]["clientIds"]!.AsArray())!.GetValue<string>()), "/clients"),
        ["studio-public-gallery"] = new(["Session=Lake portraits", "GalleryTitle=By the lake", "Photos=a.jpg, b.jpg"], Photos, (s, _) => Gallery(s), s => Assert.True(Assert.Single(s.List("public-galleries"))["published"]!.GetValue<bool>()), "public-galleries"),
        ["studio-photo-retention"] = new(["Session=Lake portraits", "Request=Delete the photos for good"], Photos, (s, _) =>
        {
            var session = "/api/admin/sessions/" + Id(s, "sessions");
            return [Change("Delete 3 photos for good", "POST", session + "/photo-deletion", new() { ["impactRevision"] = "r1", ["confirm"] = true }, session + "/retention", new() { ["state"] = "Deleted" })];
        }, s => Assert.All(s.List("photos"), p => Assert.Equal("Deleted", p["state"]!.GetValue<string>())), "photo-deletion"),
        [Combined] = new(["Session=Lake portraits", "Clients=ada@example.test", "GalleryTitle=By the lake"], Session, (s, title) => title.Contains("client", StringComparison.Ordinal) ? Clients(s) : Gallery(s), s =>
        {
            Assert.Equal(3, s.List("photos").Count);
            Assert.Single(s.List("clients"));
            Assert.Equal(2, Assert.Single(s.List("public-galleries"))["photoIds"]!.AsArray().Count);
        }, "invitations"),
    };

    public static TheoryData<string> Files => [.. Scenarios.Keys];
    public static TheoryData<string> Changing => [.. Scenarios.Where(s => s.Value.Refuse != "none").Select(s => s.Key)];
    public static TheoryData<string> Approved => [.. Scenarios.Keys.Except(["studio-account-access"])];

    private static JsonObject Definition(string file) => JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, file + ".workflow.json")))!["definition"]!.AsObject();

    /// <summary>Every graph of a file: its own, then those of its nested workflows.</summary>
    private static IEnumerable<JsonObject[]> Graphs(JsonObject definition)
    {
        var cards = definition["cards"]!.AsArray().Select(c => c!.AsObject()).ToArray();
        return cards.Where(c => c["workflow"] is not null).SelectMany(c => Graphs(c["workflow"]!.AsObject())).Prepend(cards);
    }

    private static IEnumerable<string> Texts(JsonNode? node) => node switch
    {
        JsonObject o => o.SelectMany(p => Texts(p.Value)),
        JsonArray a => a.SelectMany(Texts),
        JsonValue v when v.TryGetValue<string>(out var text) => [text],
        _ => [],
    };

    // ---- The agent

    [GeneratedRegex(@"^- (GET|POST|PUT|PATCH|DELETE) (/\S+)", RegexOptions.Multiline)] private static partial Regex Listed { get; }
    [GeneratedRegex(@"^# (.+)$", RegexOptions.Multiline)] private static partial Regex Title { get; }
    [GeneratedRegex(@"\\?\{[^{}]+\}")] private static partial Regex Blank { get; }

    private static (string Method, string Path)[] Requests(string prompt) => [.. Listed.Matches(prompt).Select(m => (m.Groups[1].Value, m.Groups[2].Value.Split('?')[0]))];
    private static bool Signs(string path) => path is "/api/auth/antiforgery" or "/api/auth/login" or "/api/auth/logout" or "/api/auth/session";

    /// <summary>What needs no approval: signing in, looking up an address, sending photos in, and asking for previews or suggestions.</summary>
    private static bool Free((string Method, string Path) request) => request.Method == "GET" || Signs(request.Path) ||
        request.Path is "/api/auth/recovery" or "/api/public/locations/resolve" || request.Path.EndsWith("/analysis", StringComparison.Ordinal) ||
        request.Path.Contains("/uploads", StringComparison.Ordinal) || request.Path.EndsWith("/retry", StringComparison.Ordinal) || request.Path.EndsWith("/retry-preview", StringComparison.Ordinal);

    private sealed class Agent(FakeStudio studio, Scenario scenario)
    {
        public List<string> Titles { get; } = [];
        public List<string> Failures { get; } = [];

        public Task<(IReadOnlyList<string>, AgentRunResult)> RunAsync(AgentRunRequest run, CancellationToken ct)
        {
            var prompt = run.Arguments.Single(a => a.Contains("You are running as Tutti job", StringComparison.Ordinal));
            var title = Title.Match(prompt).Groups[1].Value.Trim();
            lock (Titles) Titles.Add(title);
            string answer;
            try { Work(title, prompt, run.Environment!); answer = "TUTTI_OK\n" + title; }
            catch (Exception ex) { Failures.Add(ex.Message); answer = "TUTTI_FAILED\n" + ex.Message.ReplaceLineEndings(" "); }
            return Answers(answer)(run, ct);
        }

        private void Work(string title, string prompt, IReadOnlyDictionary<string, string?> environment)
        {
            Assert.Equal("owner@example.test", environment["STUDIO_USER"]);
            Assert.NotNull(environment["STUDIO_PASSWORD"]);
            var allowed = Requests(prompt).Select(r => (r.Method, Path: new Regex("^" + Blank.Replace(Regex.Escape(r.Path), "[^/]+") + "$"))).ToArray();
            JsonNode Send(string method, string path, JsonNode? body = null) =>
                allowed.Any(a => a.Method == method && a.Path.IsMatch(path)) ? studio.Send(method, path, body) : throw new InvalidOperationException($"\"{title}\" may not send {method} {path}.");
            void Publish(string name, byte[] bytes) => File.WriteAllBytes(Path.Combine(environment["TUTTI_ARTIFACTS_DIR"]!, name), bytes);
            string Given(string name) => Directory.EnumerateFiles(environment["TUTTI_INPUT_DIR"]!, name, SearchOption.AllDirectories).Single();
            JsonNode SessionPhotos() => Send("GET", $"/api/admin/sessions/{Send("GET", "/api/admin/sessions")[0]!["id"]}/photos")["photos"]!;

            if (title.StartsWith("Plan ", StringComparison.Ordinal))
            {
                Publish("plan.json", Encoding.UTF8.GetBytes(new JsonObject { ["changes"] = scenario.Plan(studio, title) }.ToJsonString()));
                return;
            }
            switch (title)
            {
                case "Make the approved changes":
                    Apply(JsonNode.Parse(File.ReadAllText(Given("plan.json")))!["changes"]!.AsArray(), Send);
                    break;
                case "Check the sign-in" or "Check the sign-in again":
                    Send("GET", "/api/auth/session");
                    break;
                case "Send the recovery email":
                    if (prompt.Contains("Send a recovery email\"}", StringComparison.Ordinal)) Send("POST", "/api/auth/recovery");
                    break;
                case "Upload the photos":
                    var session = Send("GET", "/api/admin/sessions")[0]!["id"]!.GetValue<string>();
                    var there = SessionPhotos().AsArray().Select(p => p!["name"]!.GetValue<string>()).ToHashSet();
                    foreach (var file in Directory.EnumerateFiles(environment["TUTTI_FOLDER_PHOTOS"]!).Select(f => Path.GetFileName(f)!).Where(f => !there.Contains(f)).Order())
                    {
                        var batch = Send("POST", $"/api/admin/sessions/{session}/uploads", new JsonObject { ["files"] = new JsonArray(new JsonObject { ["name"] = file }) });
                        Send("POST", $"/api/admin/uploads/{batch["id"]}/files/{batch["files"]![0]!["photoId"]}/complete");
                    }
                    break;
                case "Get the previews" or "Get the suggestions":
                    foreach (var photo in SessionPhotos().AsArray())
                    {
                        Send("GET", $"/api/admin/photos/{photo!["id"]}/preview");
                        Publish(photo["name"]!.GetValue<string>(), Picture(photo["name"]!.GetValue<string>()));
                    }
                    if (title == "Get the suggestions") Send("GET", $"/api/admin/analysis/{Send("POST", $"/api/admin/sessions/{studio.List("sessions")[0]["id"]}/analysis")["id"]}");
                    break;
                case "Record the choice":
                    Assert.Contains("\"photos\":[", prompt);
                    Publish("chosen.json", "[]"u8.ToArray());
                    break;
                default: throw new InvalidOperationException($"No one can do \"{title}\".");
            }
        }

        // What the prompt of the step asks of an agent, word for word: skip what is there, else send exactly what was approved.
        private static void Apply(JsonArray changes, Func<string, string, JsonNode?, JsonNode> send)
        {
            var records = new List<JsonNode?>();
            foreach (var change in changes)
            {
                string Fill(string text) => Regex.Replace(text, @"\{(\d+)\.(\w+)\}", m => records[int.Parse(m.Groups[1].Value) - 1]![m.Groups[2].Value]!.ToString());
                var find = JsonNode.Parse(Fill(change!["find"]!.ToJsonString()))!;
                JsonNode? Found()
                {
                    var answer = send("GET", find["path"]!.GetValue<string>(), null);
                    var all = answer as JsonArray ?? answer["items"] as JsonArray ?? [answer.DeepClone()];
                    return all.FirstOrDefault(r => find["where"]!.AsObject().All(w => JsonNode.DeepEquals(w.Value, r![w.Key])));
                }
                if (Found() is { } done) { records.Add(done); continue; }
                send(change["method"]!.GetValue<string>(), Fill(change["path"]!.GetValue<string>()), JsonNode.Parse(Fill(change["body"]!.ToJsonString())));
                records.Add(Found() ?? throw new InvalidOperationException("The change can't be seen in the studio."));
            }
        }
    }

    // ---- The owner

    private async Task<WorkingNode> StudioNodeAsync(string file, Agent agent)
    {
        var node = await StartAsync();
        var definition = Definition(file);
        await node.PostAsync("/api/workflows/templates", new { id = Guid.NewGuid(), definition, revision = 0 });
        var key = (await node.GetAsync("/api/node/access"))["workflows"]!.AsArray()
            .Single(w => w!["title"]!.GetValue<string>() == definition["title"]!.GetValue<string>())!["key"]!.GetValue<string>();
        var signIn = new { values = new Dictionary<string, string> { ["STUDIO_USER"] = "owner@example.test", ["STUDIO_PASSWORD"] = "correct horse" }, workflows = new[] { key } };
        Assert.True((await node.Client.PutAsJsonAsync("/api/node/access/sign-ins/Studio", signIn)).IsSuccessStatusCode);
        Assert.True((await node.Client.PutAsJsonAsync("/api/node/access/folders/Photos", new { path = _photos, access = "read" })).IsSuccessStatusCode);
        node.Agent.Script = agent.RunAsync;
        return node;
    }

    private static async Task<Guid> RunAsync(WorkingNode node, string file, Scenario scenario)
    {
        var id = Guid.NewGuid();
        var values = scenario.Values.Prepend("StudioAddress=https://studio.example.test").Select(v => v.Split('=', 2)).Select(v => new { name = v[0], value = v[1] });
        var response = await node.Client.PostAsJsonAsync("/api/workflows", new { id, definition = Definition(file), values });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return id;
    }

    private static async Task<string[]> StatesAsync(WorkingNode node, Guid run)
    {
        var detail = await node.RunDetailAsync(run);
        var inner = new List<string>();
        foreach (var sub in detail["subRuns"]?.AsArray() ?? [])
        {
            inner.Add($"step {sub!["cardId"]} {sub["status"]}");
            if ((await node.Client.GetAsync($"/api/workflows/{sub["runId"]}")).IsSuccessStatusCode) inner.AddRange(await StatesAsync(node, sub["runId"]!.GetValue<Guid>()));
        }
        return [$"{detail["definition"]!["title"]} is {detail["status"]}: jobs {string.Join(", ", detail["jobs"]!.AsArray().Select(j => $"{j!["cardId"]} {j["status"]}"))}, pauses {detail["pauses"]?.ToJsonString()}", .. inner];
    }

    /// <summary>Goes through a run as the owner does, and decides at every pause, also in nested runs, until it is over.</summary>
    private static async Task<string> FollowAsync(WorkingNode node, Guid run, Func<JsonNode, bool>? approve = null)
    {
        for (var deadline = DateTime.UtcNow.AddSeconds(60); DateTime.UtcNow < deadline;)
        {
            var detail = await node.RunDetailAsync(run);
            if (detail["status"]!.GetValue<string>() is "Succeeded" or "Failed" or "Cancelled") return detail["status"]!.GetValue<string>();
            await DecideAsync(detail, run);
            node.Time.Advance(TimeSpan.FromMilliseconds(500));
            await Task.Delay(15);
        }
        throw new TimeoutException(string.Join('\n', await StatesAsync(node, run)));

        async Task DecideAsync(JsonNode detail, Guid id)
        {
            foreach (var inner in detail["subRuns"]?.AsArray() ?? [])
                if (inner!["runId"]?.GetValue<Guid>() is { } child && await node.Client.GetAsync($"/api/workflows/{child}") is { IsSuccessStatusCode: true } found)
                    await DecideAsync((await found.Content.ReadFromJsonAsync<JsonObject>())!, child);
            foreach (var pause in detail["pauses"]?.AsArray() ?? [])
            {
                if (pause!["status"]!.GetValue<string>() != "Paused") continue;
                var url = $"/api/workflows/{id}/pauses/{pause["cardId"]}";
                var form = await node.GetAsync(url);
                var card = detail["definition"]!["cards"]!.AsArray().Single(c => c!["id"]!.GetValue<int>() == pause["cardId"]!.GetValue<int>())!;
                if (card["decision"] is null)
                {
                    await node.PostAsync(url + "/continue");
                    continue;
                }
                // Only a decision passes such a pause.
                Assert.Equal(HttpStatusCode.Conflict, (await node.Client.PostAsync(url + "/continue", null)).StatusCode);
                var yes = approve?.Invoke(form) ?? true;
                var answers = new JsonObject();
                foreach (var question in card["decision"]!["questions"]?.AsArray() ?? [])
                    if (question!["type"]!.GetValue<string>() == "files")
                        answers["photos"] = new JsonArray([.. form["files"]!.AsArray().SelectMany(f => f!["files"]!.AsArray().Where(a => a!["name"]!.GetValue<string>().EndsWith(".jpg", StringComparison.Ordinal)).Take(2)
                            .Select(a => (JsonNode)new JsonObject { ["jobId"] = f["jobId"]!.DeepClone(), ["artifactId"] = a!["id"]!.DeepClone() }))]);
                    else if (question["options"] is JsonArray options) answers[question["name"]!.GetValue<string>()] = options[^1]!.DeepClone();
                    else if (question["name"]!.GetValue<string>() == "delete") answers["delete"] = "Lake portraits";
                var response = await node.Client.PostAsJsonAsync(url + "/decide", new { round = form["round"]!.GetValue<int>(), approve = yes, reason = yes ? null : "Not like this.", answers });
                Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            }
        }
    }

    // ---- AC1

    [Fact]
    public void Every_journey_has_a_file()
    {
        var readme = File.ReadAllText(Path.Combine(Folder, "README.md"));
        var rows = Regex.Matches(readme, @"^\| (\d+) \| (.+?) \| \[.+?\]\((studio-[a-z-]+)\.workflow\.json\) \|", RegexOptions.Multiline);
        Assert.Equal(Enumerable.Range(1, 21), rows.Select(r => int.Parse(r.Groups[1].Value)));
        var files = Directory.EnumerateFiles(Folder, "studio-*.workflow.json").Select(f => Path.GetFileName(f).Split('.')[0]).ToHashSet();
        Assert.Superset(rows.Select(r => r.Groups[3].Value).ToHashSet(), files);
        Assert.Equal(files.Order(), Scenarios.Keys.Order());
        Assert.Contains($"({Combined}.workflow.json)", readme);
    }

    // AC1, AC2: the files are what their source writes
    [Fact]
    public async Task The_files_match_their_source()
    {
        var (exit, output, error) = await ExampleProcess.RunAsync("node", [Path.Combine(Folder, "studio-journeys.mjs"), "--check"], new Dictionary<string, string>(), Folder);
        Assert.True(exit == 0, output + error);
        Assert.Equal(["studio-photo-upload", "studio-photo-review", "studio-photo-suggestions", "studio-client-gallery", "studio-public-gallery"],
            Definition(Combined)["cards"]!.AsArray().Select(c => Scenarios.Keys.Single(k => Definition(k)["title"]!.GetValue<string>() == c!["title"]!.GetValue<string>())));
    }

    // ---- AC3, AC6

    [Theory, MemberData(nameof(Files))]
    public async Task A_file_can_be_opened_and_changes_nothing_before_an_approval(string file)
    {
        var text = File.ReadAllText(Path.Combine(Folder, file + ".workflow.json"));
        foreach (var said in Texts(JsonNode.Parse(text)))
            Assert.DoesNotMatch(@"https?://|\w@\w|\b[A-Za-z]:\\|/(home|Users)/|localhost|\d{3}[ -]\d{3}[ -]\d{4}", said);
        await using var node = await StartAsync();
        var opened = await node.Client.PostAsync("/api/workflows/upload", new StringContent(text, Encoding.UTF8, "application/json"));
        Assert.True(opened.IsSuccessStatusCode, await opened.Content.ReadAsStringAsync());

        foreach (var cards in Graphs(Definition(file)))
        {
            var byId = cards.ToDictionary(c => c["id"]!.GetValue<int>());
            bool Approval(JsonObject card) => card["after"]!.AsArray().Select(i => byId[i!.GetValue<int>()]).Any(b => b["decision"]?["approval"]?.GetValue<bool>() == true || Approval(b));
            foreach (var card in cards.Where(c => c["kind"]?.GetValue<string>() is not ("pause" or "workflow")))
            {
                var prompt = card["prompt"]!.GetValue<string>();
                Assert.StartsWith("# " + card["title"], prompt);
                Assert.Equal(["Studio"], card["access"]!["signIns"]!.AsArray().Select(s => s!.GetValue<string>()));
                Assert.NotEmpty(Requests(prompt));
                if (prompt.Contains("chosen.json", StringComparison.Ordinal) && card["title"]!.GetValue<string>() == "Record the choice") Assert.True(Approval(card));
                foreach (var request in Requests(prompt)) Assert.True(Free(request) || Approval(card), $"{card["title"]}: {request} comes before an approval.");
            }
        }
    }

    // ---- AC2–AC5: every file, run by the fake agent

    [Theory, MemberData(nameof(Files))]
    public async Task It_does_its_work_once_the_owner_approves_and_repeats_nothing(string file)
    {
        var (studio, scenario) = (new FakeStudio(), Scenarios[file]);
        scenario.Seed(studio);
        await using var node = await StudioNodeAsync(file, new Agent(studio, scenario));
        var run = await RunAsync(node, file, scenario);
        Assert.Equal("Succeeded", await FollowAsync(node, run, _ =>
        {
            // Nothing that needs an approval was sent before the first one of a run.
            if (file != Combined) Assert.All(studio.Changes, c => Assert.True(Free((c.Method, c.Path)), c.ToString()));
            return true;
        }));
        scenario.Check(studio);

        // Suggestions may be asked for again; they change nothing. The recovery email is what the owner chose again.
        var before = studio.Changes.Where(c => !c.Path.EndsWith("/analysis", StringComparison.Ordinal)).ToList();
        Assert.Equal("Succeeded", await FollowAsync(node, await RunAsync(node, file, scenario)));
        if (file != "studio-account-access") Assert.Equal(before, studio.Changes.Where(c => !c.Path.EndsWith("/analysis", StringComparison.Ordinal)));
    }

    [Theory, MemberData(nameof(Approved))]
    public async Task A_declined_approval_changes_nothing(string file)
    {
        var (studio, scenario) = (new FakeStudio(), Scenarios[file]);
        scenario.Seed(studio);
        var agent = new Agent(studio, scenario);
        await using var node = await StudioNodeAsync(file, agent);
        var asked = 0;
        var status = await FollowAsync(node, await RunAsync(node, file, scenario), _ => { asked++; return false; });
        if (file == "studio-photo-upload")
        {
            Assert.Equal("Succeeded", status); // it only sends photos in, and asks nothing
            return;
        }
        Assert.Equal("Cancelled", status);
        Assert.Equal(4, asked); // it was sent back three times, then the branch stopped
        Assert.DoesNotContain("Make the approved changes", agent.Titles);
        Assert.DoesNotContain("Record the choice", agent.Titles);
        Assert.All(studio.Changes, c => Assert.True(Free((c.Method, c.Path)), c.ToString()));
    }

    [Theory, MemberData(nameof(Changing))]
    public async Task A_failed_step_stops_the_run_and_a_resume_does_only_the_rest(string file)
    {
        var (studio, scenario) = (new FakeStudio(), Scenarios[file]);
        scenario.Seed(studio);
        studio.RefuseOnce = scenario.Refuse;
        var agent = new Agent(studio, scenario);
        await using var node = await StudioNodeAsync(file, agent);
        var run = await RunAsync(node, file, scenario);
        Assert.Equal("Failed", await FollowAsync(node, run));
        Assert.Null(studio.RefuseOnce);
        Assert.StartsWith("503 at", Assert.Single(agent.Failures));

        await node.PostAsync($"/api/workflows/{run}/resume");
        Assert.Equal("Succeeded", await FollowAsync(node, run));
        scenario.Check(studio);
        var changes = studio.Changes.Where(c => !c.Path.EndsWith("/uploads", StringComparison.Ordinal) && !c.Path.EndsWith("/analysis", StringComparison.Ordinal)).ToList();
        Assert.Equal(changes.Distinct(), changes);
    }
}
