// Traces to: L2-030, L2-010, L2-028, L2-054
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Agents;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class JobWorkerTests
{
    private static JsonObject Draft(string title = "Fix the bug", string priority = "normal") => new()
    {
        ["title"] = title,
        ["prompt"] = $"Fix the bug {Guid.NewGuid()}",
        ["priority"] = priority,
        ["maxAttempts"] = 1, // these tests look at one attempt; AutomaticRetryTests covers the next ones (L2-270)
    };

    private static async Task<Guid> Submit(TestNode node, JsonObject draft)
    {
        var client = await node.CreateSessionClientAsync();
        var response = await client.PostAsJsonAsync("/api/jobs", draft);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jobId").GetGuid();
    }

    private static JobState Job(TestNode node, Guid id) => node.Services.GetRequiredService<LedgerStore>().GetJob(id)!;

    private static async Task<JobState> Finished(TestNode node, Guid id)
    {
        await TestNode.Eventually(() => Job(node, id).Status.IsTerminal());
        return Job(node, id);
    }

    private static async Task<AgentRegistry> ProbeCodex(TestNode node, bool withClaude, bool probeFails = false)
    {
        var bin = Directory.CreateDirectory(Path.Combine(node.DataDirectory, "bin"));
        string PathTo(string name) => Path.Combine(bin.FullName, OperatingSystem.IsWindows() ? name + ".exe" : name);
        File.WriteAllText(PathTo("codex"), "");
        if (withClaude) File.WriteAllText(PathTo("claude"), "");
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = bin.FullName;
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            Task.FromResult(FakeProcessRunner.Exit(probeFails && spec.FileName == PathTo("codex") ? 1 : 0, "1.0"));
        var registry = node.Services.GetRequiredService<AgentRegistry>();
        await registry.ProbeAllAsync(CancellationToken.None);
        return registry;
    }

    // L2-028 AC8, AC9: either CLI alone, then explicitly selected alongside existing providers.
    [Theory]
    [InlineData("agy", null)]
    [InlineData("copilot", null)]
    [InlineData("agy", "claude")]
    [InlineData("copilot", "codex")]
    public async Task Antigravity_and_Copilot_run_in_the_job_workspace(string name, string? preferred)
    {
        await using var node = new TestNode();
        var bin = Directory.CreateDirectory(Path.Combine(node.DataDirectory, "bin")).FullName;
        string Exe(string agent) => Path.Combine(bin, OperatingSystem.IsWindows() ? agent + ".exe" : agent);
        File.WriteAllText(Exe(name), "");
        if (preferred != null)
            foreach (var agent in new[] { preferred, "agy", "copilot" }) File.WriteAllText(Exe(agent), "");

        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = bin;
        await node.Services.GetRequiredService<AgentRegistry>().ProbeAllAsync(CancellationToken.None);
        var client = await node.CreateSessionClientAsync();
        var info = await client.GetFromJsonAsync<JsonElement>("/api/node");
        Assert.Contains("agent:" + name, info.GetProperty("capabilities").EnumerateArray().Select(c => c.GetString()));
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var draft = Draft();
        draft["prompt"] = "Inspect {model} and {workspace}; echo $HOME";
        List<string> expected = name == "agy"
            ? ["--dangerously-skip-permissions", "--mode", "auto"]
            : ["--yolo", "--no-ask-user", "--silent"];
        if (preferred != null)
        {
            Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, Draft()))).Status);
            Assert.True(runner.Runs.TryDequeue(out var first));
            Assert.Equal(Exe(preferred), first.Executable);
            var response = await client.PutAsJsonAsync("/api/node/settings", new
            {
                agents = new[] { new { name, defaultModel = "test model", timeoutSeconds = 120 } },
            });
            response.EnsureSuccessStatusCode();
            draft["requiredCapabilities"] = new JsonArray("agent:" + name);
            expected.Add("--model=test model");
        }
        expected.Add(name == "agy" ? "--print" : "--prompt");
        var job = await Finished(node, await Submit(node, draft));
        Assert.Equal(JobStatus.Succeeded, job.Status);
        var run = Assert.Single(runner.Runs);
        Assert.Equal(Exe(name), run.Executable);
        Assert.EndsWith(job.JobId.ToString("N"), run.WorkingDirectory);
        Assert.Equal(preferred == null ? null : TimeSpan.FromSeconds(120), run.Timeout);
        Assert.Equal(expected, run.Arguments.SkipLast(1));
        Assert.DoesNotContain("--sandbox", run.Arguments);
        Assert.EndsWith(job.Draft.Prompt, run.Arguments[^1]);
    }

    // L2-028 AC5
    [Fact]
    public async Task Codex_alone_runs_an_untargeted_job_with_its_own_model()
    {
        await using var node = new TestNode();
        var agents = await ProbeCodex(node, withClaude: false);
        Assert.Contains("agent:codex", agents.Capabilities);
        var job = await Finished(node, await Submit(node, Draft()));
        Assert.Equal(JobStatus.Succeeded, job.Status);
        var run = Assert.Single(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
        Assert.Equal(agents.StatusOf("codex")!.Path, run.Executable);
        Assert.EndsWith(job.JobId.ToString("N"), run.WorkingDirectory);
        Assert.Null(run.Timeout);
        Assert.Equal(["exec", "--json", "--yolo", "--skip-git-repo-check", "--"], run.Arguments.SkipLast(1));
        Assert.DoesNotContain("--sandbox", run.Arguments);
        Assert.EndsWith(job.Draft.Prompt, run.Arguments[^1]);
    }

    [Fact]
    public void Large_Codex_budget_counts_quotes_and_multibyte_input_and_preserves_custom_templates()
    {
        Assert.False(CodexInput.OverBudget(new string('a', CodexInput.ArgumentBudget)));
        Assert.True(CodexInput.OverBudget(new string('"', CodexInput.ArgumentBudget / 2 + 1)));
        Assert.True(CodexInput.OverBudget(new string('語', CodexInput.ArgumentBudget / 3 + 1)));
        Assert.True(CodexInput.OverBudget(new string('a', CodexInput.ArgumentBudget - 1), reserve: 2));
        Assert.False(CodexInput.Supported(AgentProfile.Claude));
        Assert.False(CodexInput.Supported(AgentProfile.Codex with { ArgumentTemplate = ["--prompt", "{prompt}"] }));
        Assert.True(CodexInput.Supported(AgentProfile.Codex with { DefaultModel = "test" }));
    }

    // L2-028 AC12–13
    [Fact]
    public async Task Large_Codex_input_uses_the_pipe_only_for_a_ready_builtin_profile()
    {
        await using var node = new TestNode();
        await ProbeCodex(node, withClaude: false);
        var draft = Draft();
        var text = string.Concat(Enumerable.Repeat("é \"quoted\" {prompt}\\ $\r\n", 1550)) + "last 🏀";
        draft["prompt"] = text;
        var complete = await Finished(node, await Submit(node, draft));
        Assert.Equal(JobStatus.Succeeded, complete.Status);
        var run = Assert.Single(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
        Assert.Equal("-", run.Arguments[^1]);
        Assert.EndsWith(text, run.StandardInput);
        Assert.StartsWith("You are running as Tutti job", run.StandardInput);
        Assert.DoesNotContain(run.Arguments, a => a.Contains("quoted"));
        Assert.Contains("input:codex-stdin", node.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All);
    }


    // L2-030 AC6. Keep the task and unrestricted Codex flags intact on both input paths.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Only_builtin_Windows_Codex_gets_browser_failure_guidance(bool custom, bool pipe)
    {
        await using var node = new TestNode();
        if (custom) node.WithSetting("Tutti:Agents:codex:Arguments:0", "{prompt}");
        await ProbeCodex(node, withClaude: false);
        var draft = Draft("Build HTML mocks");
        var task = "Check the layout. " + new string('x', pipe ? CodexInput.ArgumentBudget : 10);
        draft["prompt"] = task;
        Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, draft))).Status);
        var run = Assert.Single(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
        Assert.Equal(pipe, run.StandardInput != null);
        var input = run.StandardInput ?? run.Arguments[^1];
        Assert.EndsWith("Task:\n\n" + task, input);
        if (!custom)
        {
            Assert.Contains("--yolo", run.Arguments);
            Assert.DoesNotContain("--sandbox", run.Arguments);
        }
        if (OperatingSystem.IsWindows() && !custom)
        {
            Assert.Contains("chrome-headless-shell", input);
            Assert.Contains("do not retry", input);
            Assert.Contains("static checks", input);
            Assert.Contains("If access denial prevents a required browser check, report the task as blocked.", input);
        }
        else Assert.DoesNotContain("chrome-headless-shell", input);
    }

    // L2-028 AC6
    [Fact]
    public async Task Codex_can_be_requested_alongside_Claude_with_independent_settings()
    {
        await using var node = new TestNode();
        var agents = await ProbeCodex(node, withClaude: true);
        var client = await node.CreateSessionClientAsync();
        var response = await client.PutAsJsonAsync("/api/node/settings", new
        {
            agents = new[] { new { name = "codex", defaultModel = "test-model", timeoutSeconds = 240 } },
        });
        response.EnsureSuccessStatusCode();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, Draft()))).Status);
        Assert.True(runner.Runs.TryDequeue(out var first));
        Assert.Equal(agents.StatusOf("codex")!.Path, first.Executable);
        Assert.Contains("--model=test-model", first.Arguments);

        // L2-028 AC10: skip an unavailable first choice, then respect a required agent.
        (await client.PutAsJsonAsync("/api/node/settings", new
        {
            agentPriority = new[] { "agy", "claude", "codex", "copilot" },
        })).EnsureSuccessStatusCode();
        Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, Draft()))).Status);
        Assert.True(runner.Runs.TryDequeue(out var next));
        Assert.Equal(agents.StatusOf("claude")!.Path, next.Executable);
        Assert.Contains("sonnet", next.Arguments);
        Assert.Contains("--dangerously-skip-permissions", next.Arguments);
        Assert.DoesNotContain("--permission-mode", next.Arguments);

        var draft = Draft();
        draft["requiredCapabilities"] = new JsonArray("agent:codex");
        draft["prompt"] = "Check {model}; echo $HOME";
        var job = await Finished(node, await Submit(node, draft));
        Assert.Equal(JobStatus.Succeeded, job.Status);
        var run = Assert.Single(runner.Runs);
        Assert.Equal(agents.StatusOf("codex")!.Path, run.Executable);
        Assert.Equal(TimeSpan.FromSeconds(240), run.Timeout);
        Assert.Equal(["exec", "--json", "--yolo", "--skip-git-repo-check", "--model=test-model", "--"], run.Arguments.SkipLast(1));
        Assert.DoesNotContain("--sandbox", run.Arguments);
        Assert.EndsWith(job.Draft.Prompt, run.Arguments[^1]);
    }

    // L2-028 AC14, L2-030 AC7. Exercise both Codex transports on a real worker with a scripted git.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Publication_checks_git_before_launch_and_grants_the_worker_access(bool pipe)
    {
        await using var node = new TestNode();
        await ProbeCodex(node, withClaude: false);
        InstallGit(node);
        var draft = PublicationDraft();
        if (pipe) draft["prompt"] = new string('x', CodexInput.ArgumentBudget);
        var capabilities = node.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All;
        Assert.Contains("git:publish", capabilities);
        Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, draft))).Status);
        var run = Assert.Single(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
        Assert.Contains("--yolo", run.Arguments);
        Assert.DoesNotContain("--sandbox", run.Arguments);
        Assert.DoesNotContain("workspace-write", run.Arguments);
        Assert.DoesNotContain("danger-full-access", run.Arguments);
        Assert.Equal(pipe, run.StandardInput != null);
        var prompt = run.StandardInput ?? run.Arguments[^1];
        Assert.Contains("git push --dry-run origin refs/remotes/origin/<branch>:refs/heads/<branch>", prompt);
        Assert.Contains("non-fast-forward", prompt);
        Assert.Contains("git merge --ff-only", prompt);
        Assert.Equal("1", run.Environment!["TUTTI_NO_DEPLOY"]);
        Assert.Equal("0", run.Environment["GIT_TERMINAL_PROMPT"]);
        if (OperatingSystem.IsWindows()) Assert.False(run.Environment.ContainsKey("GCM_INTERACTIVE"));
        else Assert.Equal("never", run.Environment["GCM_INTERACTIVE"]);
        var commands = node.Services.GetRequiredService<FakeProcessRunner>().Runs
            .Where(r => r.FileName == "git").Select(r => string.Join(" ", r.Arguments)).ToList();
        Assert.Contains("var GIT_AUTHOR_IDENT", commands);
        Assert.Contains("var GIT_COMMITTER_IDENT", commands);
        Assert.Contains(commands, cmd => cmd.StartsWith("fetch "));
        Assert.Contains("push --dry-run origin refs/remotes/origin/main:refs/heads/main", commands);
        Assert.StartsWith("merge-base --is-ancestor ", commands.Last());
        Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, Draft()))).Status);
        var ordinaryRun = node.Services.GetRequiredService<FakeAgentRunner>().Runs.Last();
        Assert.Contains("--yolo", ordinaryRun.Arguments);
        Assert.DoesNotContain("--sandbox", ordinaryRun.Arguments);
        Assert.False(ordinaryRun.Environment!.ContainsKey("TUTTI_NO_DEPLOY"));
        Assert.False(ordinaryRun.Environment.ContainsKey("GIT_TERMINAL_PROMPT"));
    }

    // L2-029 AC4, L2-030 AC7, L2-031 AC6. Simulate the desktop helper without touching host settings.
    [Theory]
    [InlineData(null)]
    [InlineData("never")]
    public async Task Windows_publication_inherits_helper_policy(string? preference)
    {
        await using var node = new TestNode();
        node.Services.GetRequiredService<FakeEnvironment>().IsWindows = true;
        await ProbeCodex(node, withClaude: false);
        InstallGit(node);
        var git = node.Services.GetRequiredService<FakeProcessRunner>();
        git.Script = (spec, _) =>
        {
            var interactive = spec.Environment?.GetValueOrDefault("GCM_INTERACTIVE", preference);
            return Task.FromResult(spec.Arguments.Contains("--dry-run") && interactive == "never"
                ? FakeProcessRunner.Exit(128, "fatal: private helper details")
                : FakeProcessRunner.Exit(0, spec.Arguments[0] == "symbolic-ref" ? "main" :
                    new string(node.Services.GetRequiredService<FakeAgentRunner>().Runs.IsEmpty ? 'a' : 'b', 40)));
        };
        var job = await Finished(node, await Submit(node, PublicationDraft()));
        var runs = node.Services.GetRequiredService<FakeAgentRunner>().Runs;
        Assert.Equal(preference is null ? JobStatus.Succeeded : JobStatus.Failed, job.Status);
        var commands = git.Runs.Where(r => r.FileName == "git").ToList();
        Assert.Contains(commands, r => r.Arguments.Contains("clone"));
        Assert.Contains(commands, r => r.Arguments.Contains("--dry-run"));
        Assert.All(commands, r =>
        {
            Assert.Equal("0", r.Environment!["GIT_TERMINAL_PROMPT"]);
            Assert.False(r.Environment.ContainsKey("GCM_INTERACTIVE"));
        });
        if (preference is null)
        {
            var environment = Assert.Single(runs).Environment!;
            Assert.Equal("0", environment["GIT_TERMINAL_PROMPT"]);
            Assert.False(environment.ContainsKey("GCM_INTERACTIVE"));

            var ordinary = PublicationDraft();
            ordinary.Remove("requiredCapabilities");
            Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, ordinary))).Status);
            var clone = git.Runs.Last(r => r.Arguments.Contains("clone"));
            Assert.Equal("never", clone.Environment!["GCM_INTERACTIVE"]);
            Assert.False(runs.Last().Environment!.ContainsKey("GIT_TERMINAL_PROMPT"));
        }
        else
        {
            Assert.Empty(runs);
            Assert.DoesNotContain("private helper details", job.Result!.Summary);
        }
    }

    [Fact]
    public async Task Publication_only_uses_an_installed_builtin_and_never_prompt_text()
    {
        await using var node = new TestNode();
        await ProbeCodex(node, withClaude: false);
        Assert.DoesNotContain("git:publish", node.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All);
        InstallGit(node);
        var draft = PublicationDraft();
        draft.Remove("requiredCapabilities");
        draft["prompt"] = "@github-checkpoints\nPush changes.\n@task\nRun tests.";
        Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, draft))).Status);
        var promptOnlyRun = Assert.Single(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
        Assert.Contains("--yolo", promptOnlyRun.Arguments);
        Assert.DoesNotContain("--sandbox", promptOnlyRun.Arguments);
        Assert.False(promptOnlyRun.Environment!.ContainsKey("TUTTI_NO_DEPLOY"));
        Assert.False(promptOnlyRun.Environment.ContainsKey("GIT_TERMINAL_PROMPT"));
        await using var custom = new TestNode();
        custom.WithSetting("Tutti:Agents:codex:Arguments:0", "{prompt}");
        await ProbeCodex(custom, withClaude: false);
        InstallGit(custom);
        Assert.DoesNotContain("git:publish", custom.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All);
    }

    // L2-028 AC16, L2-030 AC7, AC9. Built-in Antigravity and Copilot always skip permissions without --sandbox and support git:publish.
    [Fact]
    public async Task Antigravity_and_Copilot_always_skip_permissions_and_support_publication()
    {
        await using var node = new TestNode();
        var bin = Directory.CreateDirectory(Path.Combine(node.DataDirectory, "bin")).FullName;
        string Exe(string agent) => Path.Combine(bin, OperatingSystem.IsWindows() ? agent + ".exe" : agent);
        File.WriteAllText(Exe("agy"), "");
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = bin;
        await node.Services.GetRequiredService<AgentRegistry>().ProbeAllAsync(CancellationToken.None);
        Assert.DoesNotContain("git:publish", node.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All);
        InstallGit(node);
        Assert.Contains("git:publish", node.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All);

        var client = await node.CreateSessionClientAsync();
        (await client.PutAsJsonAsync("/api/node/settings", new
        {
            agents = new[] { new { name = "agy", defaultModel = "pro", timeoutSeconds = 600 } },
        })).EnsureSuccessStatusCode();

        var draft = PublicationDraft();
        draft["requiredCapabilities"] = new JsonArray("agent:agy", "git:publish");
        var published = await Finished(node, await Submit(node, draft));
        Assert.Equal(JobStatus.Succeeded, published.Status);
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var run = Assert.Single(runner.Runs);
        Assert.Equal(Exe("agy"), run.Executable);
        Assert.Equal(["--dangerously-skip-permissions", "--mode", "auto", "--model=pro", "--print"], run.Arguments.SkipLast(1));
        Assert.DoesNotContain("--sandbox", run.Arguments);
        Assert.Equal(TimeSpan.FromSeconds(600), run.Timeout);
        Assert.Equal("1", run.Environment!["TUTTI_NO_DEPLOY"]);
        Assert.Equal("0", run.Environment["GIT_TERMINAL_PROMPT"]);
        if (OperatingSystem.IsWindows()) Assert.False(run.Environment.ContainsKey("GCM_INTERACTIVE"));
        else Assert.Equal("never", run.Environment["GCM_INTERACTIVE"]);

        // Ordinary agy job also uses --dangerously-skip-permissions and never --sandbox, without publication env.
        Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, Draft()))).Status);
        var ordinaryRun = runner.Runs.Last();
        Assert.Equal(["--dangerously-skip-permissions", "--mode", "auto", "--model=pro", "--print"], ordinaryRun.Arguments.SkipLast(1));
        Assert.DoesNotContain("--sandbox", ordinaryRun.Arguments);
        Assert.False(ordinaryRun.Environment!.ContainsKey("TUTTI_NO_DEPLOY"));
        Assert.False(ordinaryRun.Environment.ContainsKey("GIT_TERMINAL_PROMPT"));

        // With agy ranked ahead of codex, an untargeted git:publish job selects agy.
        File.WriteAllText(Exe("codex"), "");
        await node.Services.GetRequiredService<AgentRegistry>().ProbeAllAsync(CancellationToken.None);
        (await client.PutAsJsonAsync("/api/node/settings", new
        {
            agentPriority = new[] { "agy", "codex", "claude", "copilot" },
        })).EnsureSuccessStatusCode();
        runner.Runs.Clear();
        var untargeted = PublicationDraft();
        untargeted["requiredCapabilities"] = new JsonArray("git:publish");
        Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, untargeted))).Status);
        var prioritizedRun = Assert.Single(runner.Runs);
        Assert.Equal(Exe("agy"), prioritizedRun.Executable);
        Assert.Contains("--dangerously-skip-permissions", prioritizedRun.Arguments);
        Assert.DoesNotContain("--sandbox", prioritizedRun.Arguments);

        // Built-in Copilot also advertises git:publish and launches with --yolo (never --sandbox or --assisted-approval).
        await using var copilotNode = new TestNode();
        var copilotBin = Directory.CreateDirectory(Path.Combine(copilotNode.DataDirectory, "bin")).FullName;
        File.WriteAllText(Path.Combine(copilotBin, OperatingSystem.IsWindows() ? "copilot.exe" : "copilot"), "");
        copilotNode.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = copilotBin;
        await copilotNode.Services.GetRequiredService<AgentRegistry>().ProbeAllAsync(CancellationToken.None);
        InstallGit(copilotNode);
        Assert.Contains("git:publish", copilotNode.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All);
        var copilotPub = PublicationDraft();
        copilotPub["requiredCapabilities"] = new JsonArray("agent:copilot", "git:publish");
        Assert.Equal(JobStatus.Succeeded, (await Finished(copilotNode, await Submit(copilotNode, copilotPub))).Status);
        var copilotRun = Assert.Single(copilotNode.Services.GetRequiredService<FakeAgentRunner>().Runs);
        Assert.Equal(["--yolo", "--no-ask-user", "--silent", "--prompt"], copilotRun.Arguments.SkipLast(1));
        Assert.DoesNotContain("--sandbox", copilotRun.Arguments);
        Assert.DoesNotContain("--assisted-approval", copilotRun.Arguments);

        // Custom agy argument templates never advertise git:publish and are never rewritten.
        await using var custom = new TestNode().WithSetting("Tutti:Agents:agy:Arguments:0", "{prompt}");
        var customBin = Directory.CreateDirectory(Path.Combine(custom.DataDirectory, "bin")).FullName;
        File.WriteAllText(Path.Combine(customBin, OperatingSystem.IsWindows() ? "agy.exe" : "agy"), "");
        custom.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = customBin;
        await custom.Services.GetRequiredService<AgentRegistry>().ProbeAllAsync(CancellationToken.None);
        InstallGit(custom);
        Assert.DoesNotContain("git:publish", custom.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All);
    }

    // L2-030 AC9. A successful process and a successful dry run are insufficient.
    [Theory]
    [InlineData("unchanged")]
    [InlineData("fetch")]
    [InlineData("unpublished")]
    [InlineData("wrong-base")]
    [InlineData("verified")]
    public async Task Implementation_requires_a_new_commit_on_the_selected_remote(string scenario)
    {
        await using var node = new TestNode();
        await ProbeCodex(node, withClaude: false);
        InstallGit(node);
        var git = node.Services.GetRequiredService<FakeProcessRunner>();
        var agent = node.Services.GetRequiredService<FakeAgentRunner>();
        var before = git.Script;
        var head = new string('b', 40);
        git.Script = (spec, token) =>
        {
            if (agent.Runs.IsEmpty || spec.FileName != "git") return before(spec, token);
            var args = spec.Arguments;
            if (args[0] == "rev-parse") return Task.FromResult(FakeProcessRunner.Exit(0,
                scenario == "unchanged" ? new string('a', 40) : head));
            if (args[0] == "fetch" && scenario == "fetch" || args[0] == "merge-base" &&
                (args.Last() == "FETCH_HEAD" ? scenario == "unpublished" : scenario == "wrong-base"))
                return Task.FromResult(FakeProcessRunner.Exit(1, "private helper details"));
            return before(spec, token);
        };
        var job = await Finished(node, await Submit(node, PublicationDraft()));
        if (scenario == "verified")
        {
            Assert.Equal(JobStatus.Succeeded, job.Status);
            Assert.Equal(head, job.Result!.HeadCommit);
            Assert.Equal("main", job.Result.Branch);
            Assert.Contains(git.Runs, r => r.Arguments[0] == "fetch" &&
                r.Arguments.Contains("https://github.com/example/project.git") && r.Arguments.Contains("refs/heads/main"));
            Assert.Contains(git.Runs, r => r.Arguments.SequenceEqual(new[] { "merge-base", "--is-ancestor", head, "FETCH_HEAD" }));
        }
        else
        {
            Assert.Equal(JobStatus.Failed, job.Status);
            Assert.DoesNotContain("private helper details", job.Result!.Summary);
        }
    }

    // L2-278 AC5. The push happened, whatever became of the answer.
    [Fact]
    public async Task A_failed_job_says_which_commit_it_already_put_on_the_branch()
    {
        await using var node = new TestNode();
        await ProbeCodex(node, withClaude: false);
        InstallGit(node);
        var draft = PublicationDraft();
        draft["maxAttempts"] = 1;
        draft["output"] = new JsonObject { ["format"] = "json" };
        var job = await Finished(node, await Submit(node, draft));
        Assert.Equal((JobStatus.Failed, "output-rejected"), (job.Status, Tutti.Node.Ledger.FailureCauses.Of(job)));
        Assert.Equal(("main", new string('b', 40)), (job.Result.Branch, job.Result.HeadCommit));
    }

    private static JsonObject PublicationDraft()
    {
        var draft = Draft();
        draft["repository"] = new JsonObject { ["url"] = "https://github.com/example/project.git", ["ref"] = "main" };
        draft["requiredCapabilities"] = new JsonArray("agent:codex", "git:publish");
        return draft;
    }

    private static void InstallGit(TestNode node, string? failure = null)
    {
        File.WriteAllText(Path.Combine(node.DataDirectory, "bin", OperatingSystem.IsWindows() ? "git.exe" : "git"), "");
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            Task.FromResult(spec.FileName == "git" && spec.Arguments.Contains(failure)
                ? FakeProcessRunner.Exit(128, "fatal: private helper details")
                : FakeProcessRunner.Exit(0, spec.Arguments[0] == "symbolic-ref" ? "main" :
                    new string(node.Services.GetRequiredService<FakeAgentRunner>().Runs.IsEmpty ? 'a' : 'b', 40)));
    }

    // L2-029 AC5, L2-030 AC8, L2-031 AC7. Git may report another fatal line after GCM fails.
    [Theory]
    [InlineData("clone", "clone", "fatal: could not read Username for 'https://private.example': terminal prompts disabled")]
    [InlineData("fetch", "fetch", "fatal: Cannot prompt because user interactivity has been disabled.")]
    [InlineData("push", "push dry run", "fatal: could not read Password for 'https://private.example': terminal prompts disabled")]
    public async Task Publication_reports_blocked_credentials_and_retries_after_sign_in(string command, string operation, string diagnostic)
    {
        await using var node = new TestNode();
        await ProbeCodex(node, withClaude: false);
        InstallGit(node);
        var git = node.Services.GetRequiredService<FakeProcessRunner>();
        var signedIn = git.Script;
        git.Script = (spec, ct) => spec.FileName == "git" && spec.Arguments.Contains(command)
            ? Task.FromResult(FakeProcessRunner.Exit(128, diagnostic, "fatal: private helper details"))
            : signedIn(spec, ct);

        var failed = await Finished(node, await Submit(node, PublicationDraft()));
        Assert.Equal(JobStatus.Failed, failed.Status);
        Assert.Null(failed.StartedAt);
        Assert.Contains(operation, failed.Result!.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Sign in to Git on this worker and retry.", failed.Result.Summary);
        Assert.DoesNotContain("private", failed.Result.Summary);
        Assert.Empty(node.Services.GetRequiredService<FakeAgentRunner>().Runs);

        git.Script = signedIn;
        Assert.Equal(JobStatus.Succeeded, (await Finished(node, await Submit(node, PublicationDraft()))).Status);
        Assert.All(git.Runs.Where(r => r.FileName == "git"), r =>
        {
            Assert.Equal("0", r.Environment!["GIT_TERMINAL_PROMPT"]);
            if (OperatingSystem.IsWindows()) Assert.False(r.Environment.ContainsKey("GCM_INTERACTIVE"));
            else Assert.Equal("never", r.Environment["GCM_INTERACTIVE"]);
        });
    }

    [Theory]
    [InlineData("clone", "checkout")]
    [InlineData("GIT_AUTHOR_IDENT", "author")]
    [InlineData("GIT_COMMITTER_IDENT", "committer")]
    [InlineData("fetch", "fetch")]
    [InlineData("push", "push")]
    public async Task Publication_reports_git_failure_before_implementation(string failure, string operation)
    {
        await using var node = new TestNode();
        await ProbeCodex(node, withClaude: false);
        InstallGit(node, failure);
        Assert.Contains("git:publish", node.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All);
        var job = await Finished(node, await Submit(node, PublicationDraft()));
        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Null(job.StartedAt);
        Assert.Contains(operation, job.Result!.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private helper details", job.Result.Summary);
        Assert.DoesNotContain("Sign in", job.Result.Summary);
        Assert.Empty(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
    }

    // L2-028 AC7, L2-054 AC4
    [Fact]
    public async Task A_failed_Codex_probe_leaves_Claude_available()
    {
        await using var node = new TestNode();
        var agents = await ProbeCodex(node, withClaude: true, probeFails: true);
        Assert.Equal("probe-failed", agents.StatusOf("codex")?.Reason);
        Assert.Equal(["agent:claude"], agents.Capabilities);
        Assert.DoesNotContain("input:codex-stdin", node.Services.GetRequiredService<Tutti.Node.Settings.NodeCapabilities>().All);
        var health = await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/health");
        Assert.Equal("degraded", health.GetProperty("agents").GetProperty("status").GetString());
    }

    // L2-030 AC1 and L2-010 AC3: with no mesh, a submitted job runs on this node and succeeds.
    [Fact]
    public async Task Successful_run()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();

        var id = await Submit(node, Draft());
        var job = await Finished(node, id);

        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.Equal("done", job.Result?.Summary);
        Assert.Equal(0, job.Result?.ExitCode);
        Assert.NotNull(job.StartedAt);
        Assert.NotNull(job.CompletedAt);
        Assert.Equal(node.Services.GetRequiredService<Tutti.Node.Ledger.LocalLedger>().NodeId, job.Node);

        var run = Assert.Single(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
        Assert.EndsWith(id.ToString("N"), run.WorkingDirectory);
        Assert.Contains("--dangerously-skip-permissions", run.Arguments);
        Assert.DoesNotContain("--sandbox", run.Arguments);
        Assert.DoesNotContain("--permission-mode", run.Arguments);
        var prompt = run.Arguments[run.Arguments.ToList().IndexOf("-p") + 1];
        Assert.Contains(id.ToString(), prompt);
        Assert.Contains(run.WorkingDirectory, prompt);
        Assert.Contains("summary", prompt, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(Job(node, id).Draft.Prompt, prompt);
    }

    // L2-030 AC2: a non-zero exit fails the job with the exit code and the last 4000 characters of output.
    [Fact]
    public async Task Failing_run_keeps_exit_code_and_tail_of_output()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var output = Enumerable.Range(0, 500).Select(i => $"line {i:000}").ToArray();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
            Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((output, new AgentRunResult(2, false)));

        var job = await Finished(node, await Submit(node, Draft()));

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal(2, job.Result?.ExitCode);
        Assert.Equal(4000, job.Result!.Summary!.Length);
        Assert.EndsWith("line 499", job.Result.Summary);
        var log = await node.CreateClient().GetStringAsync($"/api/jobs/{job.JobId}/output");
        Assert.StartsWith("line 000", log);
    }

    // L2-030 AC3, L2-263: a timed-out run with a configured agent timeout fails with "Timed out after <N> s".
    [Fact]
    public async Task Timed_out_run()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var put = await (await node.CreateSessionClientAsync()).PutAsJsonAsync("/api/node/settings", new
        {
            agents = new[] { new { name = "claude", timeoutSeconds = 1800 } },
        });
        put.EnsureSuccessStatusCode();
        node.Services.GetRequiredService<FakeAgentRunner>().Script = (_, _) =>
            Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["working"], new AgentRunResult(-1, true)));

        var job = await Finished(node, await Submit(node, Draft()));

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal("Timed out after 1800 s", job.Result?.Summary);
        Assert.Equal(TimeSpan.FromSeconds(1800), node.Services.GetRequiredService<FakeAgentRunner>().Runs.Single().Timeout);
    }

    // L2-030 AC4: an exception fails the job, is logged, and the worker keeps running jobs.
    [Fact]
    public async Task Runner_exception_does_not_stop_the_worker()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var calls = 0;
        runner.Script = (_, _) => Interlocked.Increment(ref calls) == 1
            ? throw new InvalidOperationException("boom")
            : Task.FromResult<(IReadOnlyList<string>, AgentRunResult)>((["done"], new AgentRunResult(0, false)));

        var first = await Finished(node, await Submit(node, Draft("first")));
        var second = await Finished(node, await Submit(node, Draft("second")));

        Assert.Equal(JobStatus.Failed, first.Status);
        Assert.Contains("boom", first.Result?.Summary);
        Assert.Contains(node.Logs.Messages, m => m.StartsWith("Error:") && m.Contains(first.JobId.ToString()));
        Assert.Equal(JobStatus.Succeeded, second.Status);
    }

    // L2-029 AC2: a failed checkout fails the job and the agent is never started.
    [Fact]
    public async Task Failed_checkout_never_starts_the_agent()
    {
        await using var node = new TestNode();
        await node.InstallFakeAgentAsync();
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) =>
            Task.FromResult(spec.FileName == "git" ? FakeProcessRunner.Exit(128, "fatal: repository not found") : FakeProcessRunner.Exit(0, "1.0"));
        var draft = Draft();
        draft["repository"] = new JsonObject { ["url"] = "https://github.com/example/missing.git" };

        var job = await Finished(node, await Submit(node, draft));

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal("Repository checkout failed: git clone failed (exit 128): fatal: repository not found", job.Result?.Summary);
        Assert.Null(job.StartedAt);
        Assert.Empty(node.Services.GetRequiredService<FakeAgentRunner>().Runs);
    }

    [Fact]
    public async Task One_slot_runs_highest_priority_then_oldest()
    {
        await using var node = new TestNode();
        var runner = node.Services.GetRequiredService<FakeAgentRunner>();
        var release = new TaskCompletionSource();
        var order = new List<string>();
        runner.Script = async (request, _) =>
        {
            lock (order) order.Add(request.Arguments[1][^36..]);
            await release.Task;
            return (["done"], new AgentRunResult(0, false));
        };
        var low = await Submit(node, Draft("low", "low"));
        var normal = await Submit(node, Draft("normal"));
        var high = await Submit(node, Draft("high", "high"));
        await node.InstallFakeAgentAsync(); // jobs are all queued before the worker can run any

        await TestNode.Eventually(() => order.Count == 1);
        Assert.Equal(1, new[] { low, normal, high }.Count(id => Job(node, id).Status == JobStatus.Running));
        release.SetResult();
        await Finished(node, low);

        Assert.Equal(3, order.Count);
        Assert.Equal(new[] { high, normal, low }.Select(id => Job(node, id).Draft.Prompt[^36..]), order);
    }

    [Fact]
    public async Task No_installed_agent_leaves_jobs_queued()
    {
        await using var node = new TestNode();

        var id = await Submit(node, Draft());
        await Task.Delay(200);

        Assert.Equal(JobStatus.Queued, Job(node, id).Status);
    }
}
