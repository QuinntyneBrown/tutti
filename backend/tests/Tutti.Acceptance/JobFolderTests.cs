// Traces to: L2-351, L2-288 (local folders for jobs)
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Security;
using Tutti.Testing;
using static Tutti.Acceptance.Support.WorkingNode;

namespace Tutti.Acceptance;

/// <summary>Letting a job use a chosen folder on its computer (L2-288), with fake agents.</summary>
public sealed class JobFolderTests : IDisposable
{
    private const string Url = "/api/node/access/folders";
    private readonly string _root = Directory.CreateTempSubdirectory("tutti-folders-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private string Folder(string name)
    {
        var path = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
        File.WriteAllText(Path.Combine(path, "a.txt"), "original");
        return path;
    }

    private static JsonObject Asks(JsonObject card, params string[] folders)
    {
        card["access"] = new JsonObject { ["folders"] = new JsonArray(folders.Select(f => (JsonNode)f).ToArray()) };
        return card;
    }

    private static async Task OfferAsync(WorkingNode node, string name, string path, string access)
    {
        var response = await node.Client.PutAsJsonAsync($"{Url}/{Uri.EscapeDataString(name)}", new { path, access });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static string Prompt(AgentRunRequest request) => request.Arguments.Single(a => a.Contains("You are running as Tutti job"));

    // AC8. Direct owner destinations.
    [Fact]
    public async Task Owner_destinations_do_not_need_folder_grants()
    {
        await using var node = await StartAsync();
        var card = Card(1);
        card["prompt"] = "Publish a repository and leave its checkout on the Desktop.";
        var run = await node.RunAsync(card);
        await node.UntilAsync(run, "Succeeded");
        var request = Assert.Single(node.Agent.Runs);
        var prompt = Prompt(request);
        Assert.Contains("Use requested destinations directly", prompt);
        Assert.DoesNotContain("Settings > Job access", prompt);
        Assert.DoesNotContain("only other work locations", prompt);
        Assert.DoesNotContain(request.Environment!.Keys, key => key.StartsWith("TUTTI_FOLDER_"));
        Assert.EndsWith(card["prompt"]!.ToString(), prompt);
    }

    // AC3
    [Theory]
    [InlineData("var")]
    [InlineData("tmp")]
    [InlineData("etc")]
    public void System_aliases_are_private_only_on_macOS(string root)
    {
        var redactor = new Redactor(new FakeEnvironment());
        var alias = $"/{root}/Photos";
        redactor.CoverPaths([("/private" + alias, "[folder Photos]")]);
        Assert.Equal("[folder Photos]/a", redactor.MaskPaths("/private" + alias + "/a"));
        Assert.Equal(OperatingSystem.IsMacOS() ? "[folder Photos]/a" : alias + "/a", redactor.MaskPaths(alias + "/a"));
        Assert.Equal(alias + "-other", redactor.MaskPaths(alias + "-other"));
    }

    // AC1, AC2, AC3
    [Fact]
    public async Task Only_the_agent_gets_the_path_of_a_folder_its_step_asked_for()
    {
        var path = Folder("Library");
        await using var node = await StartAsync();
        Assert.Empty((await node.GetAsync("/api/node/access"))["folders"]!.AsArray());
        var run = await node.RunAsync(Card(1), Asks(Card(2, 1), "Photo library"));
        await node.EventuallyAsync(async () => (await node.JobAsync(run, 2)).LastAttempt?.Cause == "inputs");
        Assert.Contains("photo-library", (await node.JobAsync(run, 2)).LastAttempt!.Summary);

        string? prompt = null, first = null, given = null;
        node.Agent.Script = (request, ct) =>
        {
            prompt = Prompt(request);
            given = request.Environment!.GetValueOrDefault("TUTTI_FOLDER_PHOTO_LIBRARY");
            first = File.ReadAllText(Path.Combine(given!, "a.txt"));
            File.WriteAllText(Path.Combine(given!, "a.txt"), "edited");
            File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, $"TUTTI_OK\nEdited {given}{Path.DirectorySeparatorChar}a.txt and {given!.Replace('\\', '/')}/b.txt");
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>(([$"Reading {given.ToUpperInvariant()} or {path}", "{\"path\":\"" + given.Replace("\\", "\\\\") + "\"}"], new(0, false)));
        };
        await OfferAsync(node, "Photo library", path, "write");
        await node.UntilAsync(run, "Succeeded");
        var configured = (await node.GetAsync("/api/node/access"))["folders"]![0]!["path"]!.GetValue<string>();
        Assert.Equal(configured, given);
        Assert.Contains(configured, prompt);
        Assert.DoesNotContain("Work only inside it.", prompt);
        Assert.Contains("No folder registration is required", prompt);
        Assert.Contains("You may read and change it", prompt);
        Assert.Contains("Photo library", prompt);
        Assert.Equal("original", first);
        Assert.Equal("edited", File.ReadAllText(Path.Combine(path, "a.txt")));

        // The owner's settings know the path. The ledger, the run, the job and its output do not.
        Assert.Contains("Library", configured);
        var job = await node.JobAsync(run, 2);
        var seen = string.Join('\n', node.Ledger.EventsFor(job.JobId).Select(e => System.Text.Json.JsonSerializer.Serialize(e, LedgerJson.Options)))
            + await node.Client.GetStringAsync($"/api/jobs/{job.JobId}") + await node.Client.GetStringAsync($"/api/jobs/{job.JobId}/output")
            + await node.Client.GetStringAsync($"/api/workflows/{run}") + await node.Client.GetStringAsync("/api/workflows/access");
        foreach (var form in new[] { configured, path, path.Replace('\\', '/'), path.Replace("\\", "\\\\"), path.Replace("\\", "\\\\\\\\") })
            Assert.DoesNotContain(form, seen, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[folder Photo library]", seen);
        Assert.Contains("folder:photo-library", job.Draft.RequiredCapabilities);
    }

    [Fact]
    public async Task Unavailable_alias_still_runs_repair_with_the_available_aliases()
    {
        await using var node = await StartAsync();
        var path = Folder("Library");
        for (var i = 0; i < 24; i++) await OfferAsync(node, $"A long library name {i}", path, "write");
        var run = await node.RunAsync(Asks(Card(1), "Absent", "A long library name 9"));
        await node.UntilAsync(run, "Succeeded", TimeSpan.FromMinutes(1));
        var request = Assert.Single(node.Agent.Runs);
        Assert.Contains("absent", Prompt(request));
        Assert.True(request.Environment!.ContainsKey("TUTTI_FOLDER_A_LONG_LIBRARY_NAME_9"));
        Assert.Equal(1, (await node.JobAsync(run, 1)).AttemptCount);
    }

    // AC7
    [Fact]
    public async Task Read_only_gives_the_job_a_copy()
    {
        var path = Folder("Contracts");
        await using var node = await StartAsync();
        await OfferAsync(node, "Contracts", path, "read");
        string? given = null;
        node.Agent.Script = (request, ct) =>
        {
            given = request.Environment!["TUTTI_FOLDER_CONTRACTS"]!;
            Assert.DoesNotContain(path, Prompt(request));
            Assert.Contains("This is a copy. Changes to it are lost", Prompt(request));
            Assert.Equal("original", File.ReadAllText(Path.Combine(given, "a.txt")));
            File.WriteAllText(Path.Combine(given, "a.txt"), "edited");
            return Answers("TUTTI_OK\ndone")(request, ct);
        };
        var run = await node.RunAsync(Asks(Card(1), "contracts"));
        await node.UntilAsync(run, "Succeeded");
        Assert.Equal("original", File.ReadAllText(Path.Combine(path, "a.txt")));
        await node.EventuallyAsync(() => !Directory.Exists(given));
    }

    // AC4
    [Fact]
    public async Task Missing_folder_opens_an_input_ticket_before_launch()
    {
        await using var node = await StartAsync();
        var data = node.Node.DataDirectory;
        var path = Folder("Library");
        await OfferAsync(node, "Drive", Path.GetPathRoot(_root)!, "write");
        await OfferAsync(node, "Parent", Path.GetDirectoryName(data)!, "write");
        await OfferAsync(node, "Future", Path.Combine(_root, "none"), "write");
        foreach (var (wrong, name) in new[] { ("relative", "a"), (path, "no/slash"), (path, "") })
        {
            var refused = await node.Client.PutAsJsonAsync($"{Url}/{(name == "" ? "%20" : Uri.EscapeDataString(name))}", new { path = wrong, access = "write" });
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await node.Client.PutAsJsonAsync($"{Url}/a", new { path, access = "all" })).StatusCode);
        await OfferAsync(node, "Library", path, "write");
        await OfferAsync(node, "Other", Directory.CreateDirectory(Path.Combine(path, "in")).FullName, "write");
        var ran = false;
        node.Agent.Script = (request, ct) => { ran = true; return Answers("TUTTI_OK\ndone")(request, ct); };
        Directory.Delete(path, recursive: true);
        var run = await node.RunAsync(Asks(Card(1), "Library"));
        await node.EventuallyAsync(async () => (await node.JobAsync(run, 1)).LastAttempt is not null);
        var job = await node.JobAsync(run, 1);
        Assert.Equal("inputs", job.LastAttempt!.Cause);
        Assert.Contains("Library", job.LastAttempt!.Summary);
        Assert.DoesNotContain(_root, job.LastAttempt.Summary);
        Assert.False(ran);
    }

    // AC4: links
    [Fact]
    public async Task Linked_contents_do_not_prevent_registration()
    {
        var path = Folder("Library");
        var outside = Folder("Outside");
        var link = Path.Combine(path, "link");
        if (OperatingSystem.IsWindows())
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd", $"/c mklink /J \"{link}\" \"{outside}\"") { CreateNoWindow = true })!.WaitForExit();
        else Directory.CreateSymbolicLink(link, outside);
        await using var node = await StartAsync();
        await OfferAsync(node, "Library", path, "write");
        Directory.Delete(link);
        await OfferAsync(node, "Library", path, "write");
    }

    // AC5, AC6
    [Fact]
    public async Task Writers_and_readers_share_folders()
    {
        await using var node = await StartAsync();
        await node.SetAsync(new { slots = 4 });
        await OfferAsync(node, "Library", Folder("Library"), "write");
        await OfferAsync(node, "Contracts", Folder("Contracts"), "read");
        var gate = new TaskCompletionSource();
        var now = new Dictionary<string, int>();
        var most = new Dictionary<string, int>();
        node.Agent.Script = async (request, ct) =>
        {
            var name = request.Environment!.Keys.Single(k => k.StartsWith("TUTTI_FOLDER_"));
            lock (now) most[name] = Math.Max(most.GetValueOrDefault(name), now[name] = now.GetValueOrDefault(name) + 1);
            await gate.Task.WaitAsync(ct);
            lock (now) now[name]--;
            return await Answers("TUTTI_OK\ndone")(request, ct);
        };
        var run = await node.RunAsync(Asks(Card(1), "Library"), Asks(Card(2), "Library"), Asks(Card(3), "Contracts"), Asks(Card(4), "Contracts"));
        await node.EventuallyAsync(() => { lock (now) return now.Values.Sum() == 4; });
        for (var i = 0; i < 20; i++) { node.Time.Advance(TimeSpan.FromSeconds(1)); await Task.Delay(5); }

        // Taking the folder away does not stop either active writer.
        Assert.Equal(HttpStatusCode.NoContent, (await node.Client.DeleteAsync($"{Url}/Library")).StatusCode);
        gate.SetResult();
        await node.EventuallyAsync(() => { lock (now) return now.Values.Sum() == 0; });
        for (var i = 0; i < 20; i++) { node.Time.Advance(TimeSpan.FromSeconds(1)); await Task.Delay(5); }
        Assert.Equal(2, most["TUTTI_FOLDER_LIBRARY"]);
        Assert.Equal(2, most["TUTTI_FOLDER_CONTRACTS"]);
        var statuses = new[] { (await node.JobAsync(run, 1)).Status, (await node.JobAsync(run, 2)).Status };
        Assert.Equal([JobStatus.Succeeded, JobStatus.Succeeded], statuses.Order());
    }

    // AC2, AC3: clients, files and published paths
    [Fact]
    public async Task Clients_cannot_ask_for_a_folder_and_a_published_path_is_refused()
    {
        var path = Folder("Library");
        await using var node = await StartAsync();
        await OfferAsync(node, "Library", path, "write");
        var token = (await (await node.Client.PostAsJsonAsync("/api/client-tokens", new { name = "Studio" })).Content.ReadFromJsonAsync<JsonObject>())!["token"]!.GetValue<string>();
        using var client = node.Node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var asked = await client.PostAsJsonAsync("/api/jobs", new { title = "x", prompt = "x", requiredCapabilities = new[] { "folder:library" } });
        Assert.Equal(HttpStatusCode.BadRequest, asked.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/node/access")).StatusCode);

        var file = await node.Client.PostAsJsonAsync("/api/workflows/download", Definition(Asks(Card(1), "Library")));
        var text = await file.Content.ReadAsStringAsync();
        Assert.Contains("\"Library\"", text);
        Assert.DoesNotContain("tutti-folders-", text);

        node.Agent.Script = (request, ct) =>
        {
            File.WriteAllText(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "list.txt"), $"{path}/a.txt");
            return Answers("TUTTI_OK\ndone")(request, ct);
        };
        var run = await node.RunAsync(Asks(Card(1), "Library"));
        await node.EventuallyAsync(async () => (await node.JobAsync(run, 1)).LastAttempt is not null);
        Assert.Contains("path", (await node.JobAsync(run, 1)).LastAttempt!.Summary);
    }

    [Theory]
    [InlineData("pause")]
    [InlineData("workflow")]
    public async Task Only_jobs_ask_for_folders(string kind)
    {
        await using var node = await StartAsync(accepting: false);
        var card = Asks(Card(1), "Library");
        card["kind"] = kind;
        if (kind == "workflow") (card["prompt"], card["workflow"]) = ("", Definition(Card(1)));
        var response = await node.Client.PostAsJsonAsync("/api/workflows", new { id = Guid.NewGuid(), definition = Definition(card) });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
