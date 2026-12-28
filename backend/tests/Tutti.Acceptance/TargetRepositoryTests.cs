// Traces to: L2-308
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tutti.Acceptance.Support;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;

namespace Tutti.Acceptance;

public sealed class TargetRepositoryTests(TestNode node) : IClassFixture<TestNode>, IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("tutti-target-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>A folder that looks like a git checkout with these remotes.</summary>
    private string Checkout(string name, params (string Remote, string Url)[] remotes)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.Combine(path, ".git"));
        File.WriteAllText(Path.Combine(path, ".git", "config"), "[core]\n\tbare = false\n" + string.Concat(
            remotes.Select(r => $"[remote \"{r.Remote}\"]\n\turl = {r.Url}\n\tfetch = +refs/heads/*:refs/remotes/{r.Remote}/*\n")));
        return path;
    }

    private static JsonObject Draft(string prompt, string? repository = null)
    {
        var draft = new JsonObject { ["title"] = "Refresh the README", ["prompt"] = $"{prompt}\n{Guid.NewGuid()}" };
        if (repository is not null) draft["repository"] = new JsonObject { ["url"] = repository };
        return draft;
    }

    private static async Task<JsonElement> ReadAsync(HttpClient http, JsonObject draft)
    {
        var posted = await (await http.PostAsJsonAsync("/api/jobs", draft)).Content.ReadFromJsonAsync<JsonElement>();
        return await http.GetFromJsonAsync<JsonElement>($"/api/jobs/{posted.GetProperty("jobId").GetGuid()}");
    }

    private async Task<string?> TargetAsync(string prompt, string? repository = null)
    {
        var job = await ReadAsync(await node.CreateSessionClientAsync(), Draft(prompt, repository));
        return job.TryGetProperty("targetRepository", out var target) ? target.GetString() : null;
    }

    // L2-309 AC1–2
    [Fact]
    public async Task Board_shows_the_target_without_classifying_jobs()
    {
        var http = await node.CreateSessionClientAsync();
        var draft = new { title = Guid.NewGuid().ToString(), prompt = "Read https://github.com/acme/ledger" };
        var response = await http.PostAsJsonAsync("/api/jobs", draft);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, response.StatusCode);
        var page = await http.GetFromJsonAsync<JsonElement>($"/api/jobs?q={draft.title}");
        var row = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.False(row.TryGetProperty("kind", out _));
        Assert.Equal("acme/ledger", row.GetProperty("targetRepository").GetString());
    }

    // AC1
    [Theory]
    [InlineData("https://github.com/acme/ledger.git")]
    [InlineData("https://github.com/acme/ledger/")]
    [InlineData("ssh://git@github.com/acme/ledger.git")]
    [InlineData("git@github.com:acme/ledger.git")]
    public async Task The_repository_field_names_the_target_whatever_the_prompt_says(string url) =>
        Assert.Equal("acme/ledger", await TargetAsync("Compare with https://github.com/other/thing.", url));

    // AC2
    [Theory]
    [InlineData("https://gitlab.com/acme/ledger.git")]
    [InlineData("git@github.example.com:acme/ledger.git")]
    public async Task A_repository_field_on_another_host_has_no_target(string url) =>
        Assert.Null(await TargetAsync("Compare with https://github.com/other/thing.", url));

    // AC3
    [Theory]
    [InlineData("Edit only Markdown in the existing local checkout {0} on M5.")]
    [InlineData("Work in `{0}`.")]
    [InlineData("Fix \"{0}/docs/readme.md\", then stop.")]
    [InlineData("Read {0}/src/app.ts:12 first.")]
    [InlineData("Checkout: {0}; follow AGENTS.md")]
    public async Task A_local_checkout_in_the_prompt_names_its_origin(string prompt)
    {
        var path = Checkout("tutti-bot", ("upstream", "https://github.com/someone/else"), ("origin", "https://github.com/acme/tutti-bot"));
        Assert.Equal("acme/tutti-bot", await TargetAsync(string.Format(prompt, path)));
    }

    // AC3: a path with a space, and a checkout whose only remote has another name.
    [Fact]
    public async Task A_quoted_path_with_a_space_and_a_single_remote_resolve()
    {
        var path = Checkout("my ledger", ("fork", "git@github.com:acme/ledger.git"));
        Assert.Equal("acme/ledger", await TargetAsync($"Work in \"{path}\"."));
    }

    // AC3
    [Fact]
    public async Task A_worktree_names_the_repository_it_belongs_to()
    {
        var main = Checkout("main", ("origin", "https://github.com/acme/ledger.git"));
        var admin = Path.Combine(main, ".git", "worktrees", "wt");
        Directory.CreateDirectory(admin);
        File.WriteAllText(Path.Combine(admin, "commondir"), "../..\n");
        var worktree = Path.Combine(_root, "wt");
        Directory.CreateDirectory(worktree);
        File.WriteAllText(Path.Combine(worktree, ".git"), $"gitdir: {admin}\n");
        Assert.Equal("acme/ledger", await TargetAsync($"Work in {worktree}"));
    }

    // AC3
    [Theory]
    [InlineData("Fix https://github.com/acme/ledger/issues/4.", "acme/ledger")]
    [InlineData("Clone git@github.com:acme/ledger.git, then test.", "acme/ledger")]
    [InlineData("See (github.com/acme/ledger.api).", "acme/ledger.api")]
    public async Task A_GitHub_address_in_the_prompt_names_the_target(string prompt, string expected) =>
        Assert.Equal(expected, await TargetAsync(prompt));

    // AC4
    [Fact]
    public async Task Mentions_of_one_repository_count_once()
    {
        var path = Checkout("ledger", ("origin", "https://github.com/Acme/Ledger.git"));
        Assert.Equal("acme/ledger", await TargetAsync($"Push https://github.com/acme/ledger from {path}."),
            ignoreCase: true);
    }

    // AC5
    [Theory]
    [InlineData("Copy https://github.com/acme/one into https://github.com/acme/two.")]
    [InlineData("Add a login page.")]
    [InlineData("Read https://tutti.local/jobs/1, https://github.com/features/actions and /api/jobs.")]
    [InlineData("See https://gist.github.com/acme/abc123.")]
    [InlineData(@"Read \\fileserver\share\repo and //fileserver/share/repo.")]
    public async Task No_single_repository_means_no_target(string prompt) => Assert.Null(await TargetAsync(prompt));

    // AC5
    [Theory]
    [InlineData("https://gitlab.com/acme/other.git")]
    [InlineData("")]
    public async Task A_checkout_that_is_not_on_GitHub_makes_the_prompt_ambiguous(string url)
    {
        var path = url.Length == 0 ? Checkout("local-only") : Checkout("elsewhere", ("origin", url));
        Assert.Null(await TargetAsync($"Port https://github.com/acme/ledger into {path}"));
    }

    // AC6: a path on the computer that ran the job says nothing about this one.
    [Fact]
    public void A_path_is_not_read_for_a_job_that_ran_elsewhere()
    {
        var path = Checkout("elsewhere-ran", ("origin", "https://github.com/acme/ledger"));
        var (here, there) = (Guid.NewGuid(), Guid.NewGuid());
        var job = new JobState { Draft = new JobDraft { Prompt = $"Work in {path}" }, CreatedBy = here };

        Assert.Equal("acme/ledger", TargetRepository.Of(job, here, _root));
        Assert.Equal("acme/ledger", TargetRepository.Of(job with { Node = here, CreatedBy = there }, here, _root));
        Assert.Null(TargetRepository.Of(job with { Node = there }, here, _root));
        Assert.Null(TargetRepository.Of(job with { CreatedBy = there }, here, _root));
    }

    // AC3: ~ is the user's folder, which is never itself taken as the checkout.
    [Fact]
    public void A_path_under_the_home_folder_resolves_but_the_home_folder_does_not()
    {
        Checkout("", ("origin", "https://github.com/acme/dotfiles"));
        Checkout("ledger", ("origin", "https://github.com/acme/ledger"));
        var here = Guid.NewGuid();
        JobState Job(string prompt) => new() { Draft = new JobDraft { Prompt = prompt }, CreatedBy = here };

        Assert.Equal("acme/ledger", TargetRepository.Of(Job("Work in ~/ledger/src."), here, _root));
        Assert.Null(TargetRepository.Of(Job("Read ~/notes.txt and ~/"), here, _root));
    }

    // AC7
    [Fact]
    public async Task Credentials_never_leave_with_the_target()
    {
        var path = Checkout("secret", ("origin", "https://x-access-token:ghp_remoteSecret@github.com/acme/ledger.git"));
        Assert.Equal("acme/ledger", await TargetAsync($"Work in {path}"));
        Assert.Equal("acme/ledger", await TargetAsync("Clone https://user:ghp_promptSecret@github.com/acme/ledger"));
        Assert.Equal("acme/ledger", await TargetAsync("Fix it", "https://user:ghp_fieldSecret@github.com/acme/ledger.git"));
    }

    // AC8
    [Fact]
    public async Task A_client_is_not_told_the_target()
    {
        var owner = await node.CreateSessionClientAsync();
        var created = await (await owner.PostAsJsonAsync("/api/client-tokens", new { name = "Bot" })).Content.ReadFromJsonAsync<JsonElement>();
        var client = node.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", created.GetProperty("token").GetString());

        var job = await ReadAsync(client, Draft("Fix it", "https://github.com/acme/ledger.git"));
        Assert.False(job.TryGetProperty("targetRepository", out _));
        // L2-309 AC3. The owner can resolve this target, but the client cannot.
        var page = await client.GetFromJsonAsync<JsonElement>("/api/jobs");
        var row = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.False(row.TryGetProperty("targetRepository", out _));
    }
}
