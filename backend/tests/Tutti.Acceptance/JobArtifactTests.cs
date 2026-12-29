// Traces to: L2-096, L2-097. Use a running node and make the agent publish files.
using System.Net;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Storage;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed class JobArtifactTests
{
    private const string DirectoryKey = "TUTTI_ARTIFACTS_DIR";
    // Exercise real file types without launching a child process (L2-057).
    [DllImport("libc", EntryPoint = "link")]
    private static extern int Link(string source, string target);
    [DllImport("libc", EntryPoint = "mkfifo")]
    private static extern int MakePipe(string name, uint mode);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool CreateHardLinkW(string target, string source, nint security);

    private static string ListUrl(Guid id) => $"/api/jobs/{id}/artifacts";
    private static async Task<JobState> Submit(TestNode node, HttpClient client, int timeoutMs = 5000)
    {
        var response = await client.PostAsJsonAsync("/api/jobs", JobOutputTests.Draft());
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        var store = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(id)!.Status.IsTerminal(), timeoutMs);
        return store.GetJob(id)!;
    }

    [Fact]
    public async Task Published_files_survive_workspace_cleanup_and_the_result_stays_separate()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var bytes = new byte[] { 0, 255, 13, 10, 77, 128 };
        string? dir = null;
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (request, ct) =>
        {
            dir = request.Environment?.GetValueOrDefault(DirectoryKey);
            File.WriteAllText(Path.Combine(request.WorkingDirectory, "private.txt"), "Unpublished");
            if (dir is not null)
            {
                File.WriteAllBytes(Path.Combine(dir, "résumé.bin"), bytes);
                File.WriteAllText(Path.Combine(dir, "empty.txt"), "");
            }
            return JobOutputTests.Writes("done")(request, ct);
        };
        var job = await Submit(node, owner);
        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.NotNull(dir);
        Assert.Equal("done", job.Result!.Output!.Value.GetString());
        await node.Services.GetRequiredService<IWorkspaceProvider>().DeleteAsync(job.JobId, CancellationToken.None);
        var groups = await owner.GetFromJsonAsync<JsonElement>(ListUrl(job.JobId));
        var group = Assert.Single(groups.EnumerateArray());
        Assert.Equal(job.JobId, group.GetProperty("jobId").GetGuid());
        var files = group.GetProperty("files").EnumerateArray().ToArray();
        Assert.Equal(["empty.txt", "résumé.bin"], files.Select(f => f.GetProperty("name").GetString()!).ToArray());
        Assert.Equal(0, files[0].GetProperty("size").GetInt32());
        Assert.Empty(await owner.GetByteArrayAsync($"{ListUrl(job.JobId)}/{files[0].GetProperty("id").GetGuid()}"));
        Assert.Equal(bytes.Length, files[1].GetProperty("size").GetInt32());
        var response = await owner.GetAsync($"{ListUrl(job.JobId)}/{files[1].GetProperty("id").GetGuid()}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("résumé.bin", response.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(bytes, await response.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("{\"rows\":[1, 2]}")]
    [InlineData("[3,4]")]
    [InlineData("This is a log, with {} in it.")]
    public async Task Existing_JSON_answers_can_be_downloaded_without_scraping_text(string output)
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = JobOutputTests.Writes(output);
        var job = await Submit(node, owner);
        var url = ListUrl(job.JobId);
        var groups = await owner.GetFromJsonAsync<JsonElement>(url);
        if (output.StartsWith("This")) { Assert.Empty(groups.EnumerateArray()); return; }
        var file = groups[0].GetProperty("files")[0];
        Assert.Equal("result.json", file.GetProperty("name").GetString());
        Assert.Equal(Encoding.UTF8.GetBytes(output), await owner.GetByteArrayAsync($"{url}/{file.GetProperty("id").GetGuid()}"));
    }

    [Fact]
    public async Task A_JSON_log_line_is_not_a_published_result()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        const string log = "{\"level\":\"info\"}";
        node.Services.GetRequiredService<FakeAgentRunner>().Script = JobOutputTests.Writes(null, log);
        var job = await Submit(node, owner);
        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.Equal(log, job.Result!.Output!.Value.GetString());
        Assert.Empty((await owner.GetFromJsonAsync<JsonElement>(ListUrl(job.JobId))).EnumerateArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancelled_and_interrupted_runs_never_publish_partial_files(bool timeout)
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        node.Services.GetRequiredService<FakeAgentRunner>().Script = async (request, ct) =>
        {
            File.WriteAllText(Path.Combine(request.Environment![DirectoryKey]!, "draft.csv"), "unfinished");
            started.TrySetResult();
            if (!timeout) await Task.Delay(Timeout.Infinite, ct);
            return (["stopped"], new AgentRunResult(1, timeout));
        };
        var response = await owner.PostAsJsonAsync("/api/jobs", JobOutputTests.Draft());
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (!timeout) (await owner.PostAsync($"/api/jobs/{id}/cancel", null)).EnsureSuccessStatusCode();
        var store = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => store.GetJob(id)!.Status.IsTerminal());
        Assert.Equal(timeout ? JobStatus.Failed : JobStatus.Cancelled, store.GetJob(id)!.Status);
        Assert.Empty((await owner.GetFromJsonAsync<JsonElement>(ListUrl(id))).EnumerateArray());
        using var db = node.Services.GetRequiredService<NodeDatabase>().Open();
        Assert.Equal(0L, NodeDatabase.Scalar(db, "SELECT COUNT(*) FROM job_artifacts"));
    }

    private static void Publish(TestNode node, Action<string> write, int exit = 0)
    {
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (request, _) =>
        {
            write(request.Environment![DirectoryKey]!);
            File.WriteAllText(request.Environment!["TUTTI_OUTPUT_FILE"]!, "done");
            return Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["agent finished"], new AgentRunResult(exit, false)));
        };
    }

    [Fact]
    public async Task Cancellation_after_collection_drops_files_even_if_the_last_process_returns_success()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var checking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = 0;
        node.Services.GetRequiredService<FakeProcessRunner>().Script = async (spec, ct) =>
        {
            if (string.Join(' ', spec.Arguments) != "rev-parse HEAD") return FakeProcessRunner.Exit(0);
            if (++reads == 2)
            {
                checking.SetResult();
                try { await Task.Delay(Timeout.Infinite, ct); }
                catch (OperationCanceledException) { } // The process finished just as the request arrived.
            }
            return FakeProcessRunner.Exit(0, new string('1', 40));
        };
        Publish(node, dir => File.WriteAllText(Path.Combine(dir, "report.csv"), "a,b"));
        var draft = JobOutputTests.Draft();
        draft["pushBranch"] = true;
        draft["repository"] = JsonSerializer.SerializeToNode(new { url = "https://example.org/project.git", @ref = "main" });
        var response = await owner.PostAsJsonAsync("/api/jobs", draft);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
        await checking.Task.WaitAsync(TimeSpan.FromSeconds(5));
        (await owner.PostAsync($"/api/jobs/{id}/cancel", null)).EnsureSuccessStatusCode();
        var ledger = node.Services.GetRequiredService<LedgerStore>();
        await TestNode.Eventually(() => ledger.GetJob(id)!.Status.IsTerminal());
        Assert.Equal(JobStatus.Cancelled, ledger.GetJob(id)!.Status);
        using var db = node.Services.GetRequiredService<NodeDatabase>().Open();
        Assert.Equal(0L, NodeDatabase.Scalar(db, "SELECT COUNT(*) FROM job_artifacts"));
    }

    [Theory]
    [InlineData("nested")]
    [InlineData("too many")]
    [InlineData("too large")]
    [InlineData("total")]
    [InlineData("unsafe")]
    [InlineData("device")]
    [InlineData("secret name")]
    [InlineData("fifo")]
    [InlineData("credential")]
    [InlineData("duplicate")]
    [InlineData("symlink")]
    [InlineData("hard link")]
    public async Task Rejects_the_whole_set_on_invalid_publication(string reason)
    {
        if (OperatingSystem.IsWindows() && reason is "symlink" or "unsafe" or "device" or "fifo") return;
        await using var node = new TestNode()
            .WithSetting("Tutti:Artifacts:MaxBytes", "16777216")
            .WithSetting("Tutti:Artifacts:MaxTotalBytes", "33554432");
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        const string secret = "test-credential-on-node";
        node.Services.GetRequiredService<FakeEnvironment>().Variables["TEST_SECRET"] = secret;
        Publish(node, dir =>
        {
            var first = Path.Combine(dir, "a.txt");
            var second = Path.Combine(dir, "second");
            File.WriteAllText(first, "Hello");
            switch (reason)
            {
                case "nested": Directory.CreateDirectory(second); break;
                case "too many":
                    for (var i = 0; i < 32; i++) File.WriteAllText(second + i, "");
                    break;
                case "too large": using (var f = File.Create(second)) f.SetLength(16 * 1024 * 1024 + 1); break;
                case "total":
                    using (var f = File.Create(second)) f.SetLength(16 * 1024 * 1024);
                    using (var f = File.Create(second + "2")) f.SetLength(16 * 1024 * 1024);
                    break;
                case "unsafe": File.WriteAllText(Path.Combine(dir, "bad\nname"), ""); break;
                case "credential": File.WriteAllText(second, secret); break;
                case "secret name": File.WriteAllText(Path.Combine(dir, secret + ".txt"), ""); break;
                case "device": File.WriteAllText(Path.Combine(dir, "LPT1.txt"), ""); break;
                case "fifo": Assert.Equal(0, MakePipe(second, 384)); break;
                case "duplicate": File.WriteAllText(Path.Combine(dir, "A.txt"), "other"); break;
                case "symlink": File.CreateSymbolicLink(second, first); break;
                case "hard link":
                    if (OperatingSystem.IsWindows()) Assert.True(CreateHardLinkW(second, first, 0));
                    else Assert.Equal(0, Link(first, second));
                    break;
            }
        });
        var job = await Submit(node, owner);
        if (reason == "duplicate" && job.Status == JobStatus.Succeeded)
        {
            // A case-insensitive filesystem overwrites a.txt rather than creating an ambiguous second name.
            var root = node.Services.GetRequiredService<FakeAgentRunner>().Runs.Single().Environment![DirectoryKey]!;
            Assert.Single(Directory.GetFiles(root));
            return;
        }
        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Contains("artifact", job.Result?.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(secret, job.Result!.Summary);
        Assert.Empty((await owner.GetFromJsonAsync<JsonElement>(ListUrl(job.JobId))).EnumerateArray());
    }

    [Fact]
    public async Task Large_job_files_have_a_library_identity_and_stay_pinned_after_replacement()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        const int size = 17 * 1024 * 1024;
        Publish(node, dir => { using var stream = File.Create(Path.Combine(dir, "data.bin")); stream.SetLength(size); });
        var job = await Submit(node, owner, 30000);
        Assert.Equal(JobStatus.Succeeded, job.Status);
        var file = Assert.Single(job.Result!.Artifacts!);
        var api = "/api/artifacts/" + file.Id;
        Assert.Equal(job.JobId, (await owner.GetFromJsonAsync<JsonElement>(api)).GetProperty("jobId").GetGuid());
        (await owner.PutAsync(api + "/content", new StringContent("replacement"))).EnsureSuccessStatusCode();
        var original = ListUrl(job.JobId) + "/" + file.Id;
        Assert.Equal(size, (await owner.GetByteArrayAsync(original)).Length);
        (await owner.DeleteAsync(api)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(original)).StatusCode);
    }

    [Fact]
    public async Task A_full_size_publication_keeps_file_bytes_out_of_the_index_and_ledger()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        const int size = 16 * 1024 * 1024;
        var payload = new byte[size];
        new Random(179).NextBytes(payload);
        Publish(node, dir =>
        {
            File.WriteAllBytes(Path.Combine(dir, "large.bin"), payload);
            using var second = File.Create(Path.Combine(dir, "other.bin"));
            second.SetLength(size);
        });
        // This fixture persists 32 MiB before reaching the terminal state. Allow for slower disks.
        var job = await Submit(node, owner, timeoutMs: 30000);
        Assert.Equal(JobStatus.Succeeded, job.Status);
        var root = ListUrl(job.JobId);
        var index = await owner.GetByteArrayAsync(root);
        Assert.True(index.Length < 1024);
        Assert.True((await owner.GetByteArrayAsync($"/api/jobs/{job.JobId}/events")).Length < 16 * 1024);
        var files = JsonSerializer.Deserialize<JsonElement>(index)[0].GetProperty("files");
        Assert.Equal(2, files.GetArrayLength());
        Assert.All(files.EnumerateArray(), file => Assert.Equal(size, file.GetProperty("size").GetInt32()));
        var first = files[0];
        Assert.Equal(payload, await owner.GetByteArrayAsync($"{root}/{first.GetProperty("id").GetGuid()}"));
    }

    [Fact]
    public async Task Failed_storage_rolls_back_all_files_and_records_a_safe_job_failure()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var database = node.Services.GetRequiredService<NodeDatabase>();
        using var db = database.Open();
        NodeDatabase.Execute(db, """
            CREATE TRIGGER fail_second BEFORE INSERT ON job_artifacts WHEN (SELECT COUNT(*) FROM job_artifacts) > 0
            BEGIN SELECT RAISE(ABORT, 'internal details'); END;
            """);
        Publish(node, dir =>
        {
            File.WriteAllText(Path.Combine(dir, "a.csv"), "a");
            File.WriteAllText(Path.Combine(dir, "b.csv"), "b");
        });
        var job = await Submit(node, owner);
        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal("Could not save the published artifacts.", job.Result!.Summary);
        Assert.Empty((await owner.GetFromJsonAsync<JsonElement>(ListUrl(job.JobId))).EnumerateArray());
        using var count = db.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM job_artifacts";
        Assert.Equal(0L, count.ExecuteScalar());
    }

    [Fact]
    public async Task A_failed_job_keeps_its_report_across_restart_and_compaction_then_leaving_erases_it()
    {
        var data = TestNode.NewDataDirectory();
        Guid id;
        await using (var node = TestNode.WithData(data))
        {
            await node.InstallFakeAgentAsync();
            Publish(node, dir => File.WriteAllText(Path.Combine(dir, "diagnostics.txt"), "recorded details"), 1);
            var job = await Submit(node, await node.CreateSessionClientAsync());
            id = job.JobId;
            Assert.Equal(JobStatus.Failed, job.Status);
            Assert.Contains(DirectoryKey, string.Join(" ", node.Services.GetRequiredService<FakeAgentRunner>().Runs.Single().Arguments));
            Assert.True(node.Services.GetRequiredService<LedgerStore>().Compact(id));
            node.Services.GetRequiredService<LedgerStore>().RebuildReadModel();
        }
        await using var restarted = TestNode.WithData(data);
        var owner = await restarted.CreateSessionClientAsync();
        var root = ListUrl(id);
        var groups = await owner.GetFromJsonAsync<JsonElement>(root);
        var file = groups[0].GetProperty("files")[0];
        var url = $"{root}/{file.GetProperty("id").GetGuid()}";
        Assert.Equal("recorded details", await owner.GetStringAsync(url));
        restarted.Services.GetRequiredService<LedgerStore>().ClearAll();
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(url)).StatusCode);
        using var db = restarted.Services.GetRequiredService<NodeDatabase>().Open();
        Assert.Equal(0L, NodeDatabase.Scalar(db, "SELECT COUNT(*) FROM job_artifacts"));
    }

    internal static async Task<HttpClient> Client(TestNode node, HttpClient owner, string name)
    {
        var token = await (await owner.PostAsJsonAsync("/api/client-tokens", new { name })).Content.ReadFromJsonAsync<JsonElement>();
        var client = node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token.GetProperty("token").GetString());
        return client;
    }

    [Fact]
    public async Task Ordinary_job_responses_history_streams_and_callbacks_do_not_publish_the_file_index()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var anonymous = node.CreateClient();
        Publish(node, d => File.WriteAllText(Path.Combine(d, "restricted-name.csv"), "a,b"));
        var job = await Submit(node, owner);
        var file = Assert.Single(job.Result!.Artifacts!);
        var jobUrl = $"/api/jobs/{job.JobId}";
        var history = jobUrl + "/events";
        void CheckOrdinaryOutput(string body)
        {
            Assert.Contains("done", body);
            Assert.DoesNotContain(file.Name, body);
            Assert.DoesNotContain(file.Id.ToString(), body);
            Assert.DoesNotContain(file.Sha256, body);
            Assert.DoesNotContain("outputFromSummary", body);
        }

        CheckOrdinaryOutput(await anonymous.GetStringAsync(jobUrl));
        CheckOrdinaryOutput(await anonymous.GetStringAsync(history));
        using var events = new HttpRequestMessage(HttpMethod.Get, history + "?include=status");
        events.Headers.Accept.ParseAdd("text/event-stream");
        using var response = await anonymous.SendAsync(events);
        CheckOrdinaryOutput(await response.Content.ReadAsStringAsync());
        CheckOrdinaryOutput(Encoding.UTF8.GetString(Tutti.Node.Callbacks.CallbackDispatcher.Body(job)));
        Assert.True(node.Services.GetRequiredService<LedgerStore>().Compact(job.JobId));
        CheckOrdinaryOutput(await anonymous.GetStringAsync(history));
        Assert.Contains(file.Name, await owner.GetStringAsync(ListUrl(job.JobId)));
    }

    [Fact]
    public async Task Owner_and_originating_client_only_can_list_and_download()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var owner = await node.CreateSessionClientAsync();
        var sender = await Client(node, owner, "Exporter");
        var other = await Client(node, owner, "Someone else");
        other.DefaultRequestHeaders.Add("Cookie", owner.DefaultRequestHeaders.GetValues("Cookie"));
        Publish(node, d => File.WriteAllText(Path.Combine(d, "list.csv"), "a,b"));
        var job = await Submit(node, sender);
        var url = ListUrl(job.JobId);
        var groups = await owner.GetFromJsonAsync<JsonElement>(url);
        var id = groups[0].GetProperty("files")[0].GetProperty("id").GetGuid();
        foreach (var path in new[] { url, $"{url}/{id}" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await node.CreateClient().GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await sender.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        }
        var different = await Submit(node, owner);
        Assert.Equal(HttpStatusCode.NotFound, (await sender.GetAsync(ListUrl(different.JobId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{ListUrl(different.JobId)}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{url}/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"{url}/draft.txt")).StatusCode);
        Assert.Equal("a,b", await sender.GetStringAsync($"{url}/{id}"));
        (await owner.DeleteAsync($"/api/client-tokens/{job.Client!.Id}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await sender.GetAsync($"{url}/{id}")).StatusCode);
        Assert.Equal("a,b", await owner.GetStringAsync($"{url}/{id}"));
    }
}
