// Traces to: L2-284
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Factory;
using Tutti.Node.Ledger;
using Tutti.Node.Presence;
using Tutti.Node.Seams;
using Tutti.Testing;
using Xunit.Abstractions;

namespace Tutti.Acceptance;

/// <summary>
/// A night of work on two computers with ten faults, and an owner who does only what the run can't go on without (L2-284).
/// The file also compiles at the commit before issue 293, where it measures how often the owner was needed then
/// (docs/detailed-designs/workflows/run-workflow). So it uses nothing that came later, and asks the node what it offers.
/// </summary>
[Collection(nameof(Soak))]
public sealed class UnattendedSoakTests(ITestOutputHelper log) : IAsyncDisposable
{
    private const int Lanes = 4, Length = 7, Issues = 36;
    private const string Repository = "https://github.com/acme/app";
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(1);
    /// <summary>Set where the old code is measured: then nothing is asserted about the owner.</summary>
    private static readonly bool Baseline = Environment.GetEnvironmentVariable("TUTTI_SOAK_BASELINE") == "1";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 5, 20, 0, 0, TimeSpan.Zero));
    private readonly FakeTimeProvider _desk = new(new DateTimeOffset(2026, 1, 5, 20, 0, 0, TimeSpan.Zero)); // stands still while that computer sleeps
    private readonly FactoryMembership _studio = new(Guid.NewGuid(), "Studio", RandomNumberGenerator.GetBytes(32));
    private readonly Dictionary<string, (string Data, FakeSecretStore Secrets)> _disks = [];
    private readonly ConcurrentDictionary<string, TestNode> _nodes = new();
    private SimulatedNetwork _network = null!;
    private HttpClient _owner = null!;
    private readonly List<string> _actions = [];

    // What the faults do. The account's limit is the same on both computers; each has its own sign-in.
    private DateTimeOffset _limitedUntil;
    private volatile string? _signedOut;
    private volatile bool _asleep;
    private readonly ConcurrentDictionary<string, int> _seen = new();
    private readonly ConcurrentQueue<string> _due = new();
    private readonly ConcurrentDictionary<string, byte> _injected = new();

    // The repository on GitHub, and what each checkout is at.
    private readonly Lock _git = new();
    private readonly List<string> _main = ["0123456789abcdef0123456789abcdef01234567"];
    private readonly List<string> _merged = [];
    private readonly Dictionary<string, string> _heads = [];
    private readonly Dictionary<string, string> _marks = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes.Values) await node.DisposeAsync();
    }

    [Fact]
    public async Task A_night_of_faults_needs_the_owner_only_to_sign_in()
    {
        _network = new SimulatedNetwork(_time, seed: 307);
        await StartAsync("mac");
        await StartAsync("desk");
        await PassAsync(TimeSpan.FromSeconds(30));
        Assert.Contains(Service<PeerTable>("mac").Snapshot(), p => p.Status == PeerStatus.Online);

        var started = _time.GetUtcNow();
        var real = Stopwatch.StartNew();
        var runs = new List<Guid> { await RunAsync(Night(_ => true, planner: true)) };
        var looked = started;
        while (!Finished())
        {
            await PassAsync(Step);
            while (_due.TryDequeue(out var fault)) await StrikeAsync(fault);
            if (_time.GetUtcNow() - looked < TimeSpan.FromMinutes(10)) continue;
            looked = _time.GetUtcNow();
            await LookAsync(runs);
            Assert.True(looked - started < TimeSpan.FromHours(72), "Not finished after three days:\n" + Describe());
        }

        var jobs = Jobs();
        var done = Units(jobs).ToList();
        var different = done.Distinct().Count();
        var figure = _actions.Count == 0 ? "no intervention" : $"{(double)different / _actions.Count:0.0} per intervention";
        Say($"{different} jobs, {jobs.Count(j => j.Status == JobStatus.Succeeded)} succeeded with merges and repeats, " +
            $"{_actions.Count} interventions, {figure}, {(_time.GetUtcNow() - started).TotalHours:0.0} h simulated in {real.Elapsed.TotalSeconds:0} s.");

        string[] faults = ["conflict", "crash", "drop", "hang", "limit", "reject", "restart", "sign-in", "sleep", "upgrade"];
        Assert.Equal(Baseline ? faults[1..] : faults, _injected.Keys.Order()); // nothing was merged then, so nothing conflicted
        var needed = Enumerable.Range(1, Lanes * Length).Select(n => $"Step {n}.")
            .Concat(Enumerable.Range(1, Issues).Select(n => $"Build {n}.")).Concat(Enumerable.Range(1, Issues).Select(n => $"Review {n}."))
            .Append("Read issues.").Append("Verify.").ToList();
        Assert.True(needed.Count >= 100);
        Assert.Empty(needed.Except(done));
        if (Baseline) return;

        // No accepted work was lost or done again: one result each, and one merge. Only what a review rejected
        // or what conflicted was made again. A review can be repeated, when the network dropped during it.
        var made = jobs.Where(j => j.Status == JobStatus.Succeeded).Select(j => Task(j.Draft.Prompt)).Where(t => t.What is "step" or "work")
            .GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (what, times) in made.Where(m => m.Value > 1)) Say($"Made {times} times: {what}");
        var rejected = jobs.Where(j => j.Status == JobStatus.Succeeded && Task(j.Draft.Prompt).What == "review" &&
            j.Result!.Output!.Value.GetProperty("decision").GetString() == "redo").CountBy(j => Task(j.Draft.Prompt).Unit).ToDictionary();
        Assert.Equal(["5"], rejected.Keys);
        Assert.All(made, m => Assert.InRange(m.Value, 1, m.Key switch { ("work", "8") => 2, ("work", var issue) => 1 + rejected.GetValueOrDefault(issue), _ => 1 }));
        Assert.Equal(Enumerable.Range(1, Issues).Select(i => $"Issue {i}").Order(StringComparer.Ordinal), _merged.Order(StringComparer.Ordinal));
        Assert.Equal(["signed in"], _actions.Select(a => a[(a.IndexOf(' ') + 1)..]));
        var score = (await _owner.GetFromJsonAsync<JsonObject>($"/api/workflows/{runs[0]}/score"))!;
        Assert.Equal(_actions.Count, score["interventions"]!.GetValue<int>());
    }

    /// <summary>Also written to a file while the run goes on, if one is named.</summary>
    private void Say(string line)
    {
        log.WriteLine(line);
        if (Environment.GetEnvironmentVariable("TUTTI_SOAK_REPORT") is { Length: > 0 } file) File.AppendAllText(file, line + "\n");
    }

    // ---- The workflow: four lanes of steps, and a list of issues that are built, reviewed and merged.

    private static JsonObject Night(Func<int, bool> include, bool planner)
    {
        var cards = new JsonArray();
        for (var n = 1; n <= Lanes * Length; n++)
        {
            if (!include(n)) continue;
            var after = n > Lanes && include(n - Lanes) ? new JsonArray(n - Lanes) : [];
            cards.Add(Card(n, "review", $"Step {n}.", after));
        }
        if (planner)
        {
            var card = Card(Lanes * Length + 1, "design",
                "@issue-graph\n@quality-gate\nRead issues.\n@review-issue\nCheck behavior.\n@verify-integration\nRun clean tests.\n@each-issue\nShip one change.", []);
            card["generation"] = "auto";
            card["repository"] = new JsonObject { ["url"] = Repository, ["ref"] = "main" };
            cards.Add(card);
        }
        return new JsonObject { ["title"] = "Night", ["requiredAgent"] = "codex", ["cards"] = cards };
    }

    private static JsonObject Card(int id, string kind, string prompt, JsonArray after) => new()
    {
        ["id"] = id, ["title"] = $"Job {id}", ["kind"] = kind, ["prompt"] = prompt, ["x"] = id * 20, ["y"] = 44, ["after"] = after,
    };

    private async Task<Guid> RunAsync(JsonObject definition)
    {
        var id = Guid.NewGuid();
        var full = definition.DeepClone();
        full["unattended"] = new JsonObject { ["integrate"] = true, ["release"] = new JsonObject { ["first"] = true, ["rounds"] = 2, ["final"] = true } };
        if (full["cards"]!.AsArray().All(c => c!["generation"] is null)) full.AsObject().Remove("unattended");
        var response = await _owner.PostAsJsonAsync("/api/workflows", new JsonObject { ["id"] = id, ["definition"] = full });
        if (response.StatusCode == HttpStatusCode.BadRequest && Baseline) // nothing is released or merged without the owner yet
            response = await _owner.PostAsJsonAsync("/api/workflows", new JsonObject { ["id"] = id, ["definition"] = definition });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return id;
    }

    // ---- The owner

    private void Act(string what)
    {
        _actions.Add($"{_time.GetUtcNow():HH:mm} {what}");
        Say(_actions[^1]);
    }

    /// <summary>
    /// The owner looks every ten minutes, day and night, which no real owner does, and does the least that helps. Several
    /// failures are repaired with one action, once nothing else of the runs can go on.
    /// </summary>
    private async Task LookAsync(List<Guid> runs)
    {
        if (_signedOut is not null)
        {
            _signedOut = null;
            Act("signed in");
        }
        var now = _time.GetUtcNow();
        var jobs = Jobs();
        foreach (var job in jobs.Where(j => j is { Status: JobStatus.Running, StartedAt: { } since } && now - since > TimeSpan.FromHours(2)))
            if (job.Node == Service<LocalLedger>("mac").NodeId || !_asleep)
            {
                (await _owner.PostAsync($"/api/jobs/{job.JobId}/cancel", null)).EnsureSuccessStatusCode();
                Act($"cancelled {job.Draft.Title}, which hung");
            }
        if (_limitedUntil > now) return; // whatever is released or started now fails at once
        foreach (var run in runs)
        {
            var detail = (await _owner.GetFromJsonAsync<JsonObject>($"/api/workflows/{run}"))!;
            foreach (var list in detail["taskLists"]?.AsArray() ?? [])
                if (list!["state"]!.ToString() == "Review" || list["held"] is JsonArray { Count: > 0 })
                {
                    (await _owner.PostAsync($"/api/workflows/{run}/tasks/{list["cardId"]}/approve", null)).EnsureSuccessStatusCode();
                    Act("released held tasks");
                }
        }
        if (jobs.Any(j => j.Status.IsActive())) return;
        var done = Units(jobs).ToHashSet();
        var left = Enumerable.Range(1, Lanes * Length).Where(n => !done.Contains($"Step {n}.")).ToHashSet();
        var planner = !done.Contains("Read issues.");
        if (left.Count == 0 && !planner) return;
        if (!Baseline)
        {
            (await _owner.PostAsJsonAsync($"/api/workflows/{runs[0]}/resume", new { })).EnsureSuccessStatusCode();
            Act("resumed the run");
            return;
        }
        runs.Add(await RunAsync(Night(left.Contains, planner)));
        Act($"started a new run with the {left.Count} steps that were left");
    }

    private List<JobState> Jobs()
    {
        var store = Service<LedgerStore>("mac");
        using var connection = Service<Tutti.Node.Storage.NodeDatabase>("mac").Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT job_id FROM ledger_events;";
        using var reader = cmd.ExecuteReader();
        var ids = new List<Guid>();
        while (reader.Read()) ids.Add(Guid.Parse(reader.GetString(0)));
        return [.. ids.Select(store.GetJob).OfType<JobState>()];
    }

    private bool Finished() => _time.GetUtcNow().Second == 0 && Jobs() is var jobs && !jobs.Any(j => j.Status.IsActive()) &&
        Units(jobs).ToHashSet() is var done && done.Contains("Verify.") && Enumerable.Range(1, Lanes * Length).All(n => done.Contains($"Step {n}."));

    /// <summary>The work that was finished and accepted. Merges are left out, because the old code has none.</summary>
    private static IEnumerable<string> Units(IEnumerable<JobState> jobs)
    {
        foreach (var job in jobs.Where(j => j.Status == JobStatus.Succeeded))
        {
            var (what, issue) = Task(job.Draft.Prompt);
            if (what == "review")
            {
                if (job.Result!.Output!.Value.GetProperty("decision").GetString() != "accept") continue;
                yield return $"Review {issue}.";
                yield return $"Build {issue}.";
            }
            else if (what is "step" or "plan" or "verify") yield return issue;
        }
    }

    private string Describe() => string.Join('\n', _actions.Concat(Jobs().Where(j => j.Status.IsActive()).Select(j => $"{j.Status} {j.Draft.Title} {j.Node} {j.Reason}")));

    // ---- The faults, each once. They are bound to a piece of work, so that both versions meet all of them.

    private async Task StrikeAsync(string fault)
    {
        Say($"{_time.GetUtcNow():HH:mm} fault: {fault}");
        switch (fault)
        {
            case "restart":
                await _nodes["mac"].KillAsync();
                await PassAsync(TimeSpan.FromMinutes(2));
                await StartAsync("mac");
                break;
            case "upgrade":
                var folder = Path.Combine(_nodes["mac"].DataDirectory, "update");
                for (var i = 0; i < 6 * 60 && Directory.Exists(folder); i++)
                {
                    var request = Path.Combine(folder, "request");
                    await File.WriteAllTextAsync(request, "drain 9.9.9\n");
                    File.SetLastWriteTimeUtc(request, _time.GetUtcNow().UtcDateTime);
                    await PassAsync(TimeSpan.FromSeconds(10));
                    if (File.Exists(Path.Combine(folder, "status")) && (await File.ReadAllTextAsync(Path.Combine(folder, "status"))).Trim() == "9.9.9 0") break;
                }
                if (Directory.Exists(folder)) File.Delete(Path.Combine(folder, "request"));
                await _nodes["mac"].DisposeAsync();
                await PassAsync(TimeSpan.FromMinutes(1));
                await StartAsync("mac");
                break;
            case "drop":
                _network.Partition(["mac"], ["desk"]);
                await PassAsync(TimeSpan.FromMinutes(12));
                _network.Heal();
                break;
            case "sleep":
                (_asleep, var until) = (true, _time.GetUtcNow() + TimeSpan.FromMinutes(40));
                _network.Sleep("desk");
                while (_time.GetUtcNow() < until) await PassAsync(Step);
                _desk.SetUtcNow(_time.GetUtcNow());
                _network.Wake("desk");
                _nodes["desk"].Services.GetRequiredService<FakeNetworkEvents>().Raise(NetworkEventKind.Resumed);
                _asleep = false;
                break;
        }
    }

    /// <summary>The fault that this start of a piece of work meets, if any.</summary>
    private string? Meets(string unit, int times) => (unit, times) switch
    {
        ("Step 5.", 1) => "crash",
        ("Step 10.", 1) => "hang",
        ("Step 11.", 1) => "limit",
        ("Step 16.", 1) => "sign-in",
        ("Step 17.", 1) => "restart",
        ("Step 22.", 1) => "upgrade",
        ("Step 23.", 1) => "drop",
        ("Step 24.", 1) => "sleep",
        ("Review 5.", <= 3) => "reject",
        ("Merge 8.", 1) => "conflict",
        _ => null,
    };

    // ---- The agents

    private static (string What, string Unit) Task(string prompt) =>
        prompt.Contains("@issue-graph") ? ("plan", "Read issues.") :
        prompt.Contains("Merge one accepted change") ? ("merge", Number(prompt, "Issue: Issue ")) :
        prompt.Contains("Original assignment:") ? ("review", Number(prompt, "Build ")) :
        prompt.Contains("Run clean tests.") ? ("verify", "Verify.") :
        prompt.Contains("Ship one change.") ? ("work", Number(prompt, "Build ")) : ("step", $"Step {Number(prompt, "Step ")}.");

    private static string Number(string text, string before)
    {
        var at = text.LastIndexOf(before, StringComparison.Ordinal) + before.Length;
        return new string([.. text[at..].TakeWhile(char.IsDigit)]);
    }

    private async Task<AgentRunResult> WorkAsync(string computer, AgentRunRequest request, Func<string, ValueTask> say, CancellationToken ct)
    {
        var (what, unit) = Task(request.StandardInput ?? request.Arguments.MaxBy(a => a.Length)!);
        if (_signedOut == computer) return await Refuse("Not logged in. Run codex login.");
        if (_limitedUntil > _time.GetUtcNow()) return await Refuse(Limited());
        var name = what switch { "review" => $"Review {unit}.", "work" => $"Build {unit}.", "merge" => $"Merge {unit}.", _ => unit };
        var fault = Meets(name, _seen.AddOrUpdate(name, 1, (_, n) => n + 1));
        if (fault is not null) _injected.TryAdd(fault, 0);
        await WaitAsync(TimeSpan.FromMinutes(1));
        switch (fault)
        {
            case "crash": return await Refuse("panic: the agent stopped");
            case "hang": await System.Threading.Tasks.Task.Delay(Timeout.Infinite, ct); break;
            case "limit":
                _limitedUntil = _time.GetUtcNow() + TimeSpan.FromHours(3);
                return await Refuse(Limited());
            case "sign-in":
                _signedOut = computer;
                return await Refuse("Not logged in. Run codex login.");
            case "restart" or "upgrade" or "drop" or "sleep": _due.Enqueue(fault); break;
        }
        await WaitAsync(TimeSpan.FromMinutes(what switch { "work" => 9, "review" or "merge" => 4, "verify" => 9, _ => 3 }));
        string head;
        lock (_git) head = _heads.GetValueOrDefault(request.WorkingDirectory, _main[^1]);
        object answer = what switch
        {
            "plan" => new
            {
                tasks = Enumerable.Range(1, Issues).Select(i => new
                {
                    id = i, after = i > 4 ? new[] { i - 4 } : [], title = $"Issue {i}", kind = "implement", prompt = $"Build {i}.",
                }),
            },
            "work" => new { commit = head, summary = "Did what the issue says.", checks = "npm test passed 12 cases", change = Publish() },
            "review" => new
            {
                commit = head, checks = "npm test passed 12 cases", decision = fault == "reject" ? "redo" : "accept",
                reason = fault != "reject" ? "Everything the issue asks for is there." : new[]
                {
                    "Handle negative numbers before adding.", "Missing documentation for exported function.", "Tests never exercise overflow boundary.",
                }[_seen[name] - 1],
            },
            "verify" => new { commit = head, checks = "npm test passed 512 cases", decision = "accept", reason = "The branch builds and passes." },
            "merge" => fault == "conflict" ? new { failure = "Conflict in src/export8.ts. The branch is unchanged." } : Merge(),
            _ => "TUTTI_OK\ndone",
        };
        await File.WriteAllTextAsync(request.Environment!["TUTTI_OUTPUT_FILE"]!, answer as string ?? JsonSerializer.Serialize(answer), ct);
        await say("done");
        return new AgentRunResult(0, false);

        string Limited() => $"You've hit your usage limit. Try again in {Math.Ceiling((_limitedUntil - _time.GetUtcNow()).TotalMinutes)} minutes.";

        async Task<AgentRunResult> Refuse(string line)
        {
            await say(line);
            return new AgentRunResult(1, false);
        }

        Task WaitAsync(TimeSpan time) => System.Threading.Tasks.Task.Delay(time, ClockOf(computer), ct);

        static string Mark(string prompt) => prompt.Split('\n').Last(l => l.StartsWith("Mark: ", StringComparison.Ordinal))["Mark: ".Length..];

        string Publish()
        {
            var change = $"export const issue{unit} = {_seen[name]};\n";
            File.WriteAllBytes(Path.Combine(request.Environment!["TUTTI_ARTIFACTS_DIR"]!, "work.patch"), Encoding.UTF8.GetBytes(change));
            return change;
        }

        object Merge()
        {
            lock (_git)
            {
                // The instructions say to look for the mark first. Two tries at one moment can't both push: git refuses the second.
                var before = _merged.IndexOf($"Issue {unit}");
                var action = before < 0 ? "pushed" : "unchanged";
                var commit = before >= 0 ? _main[before + 1] : Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes($"{unit} {_main.Count}")));
                if (before < 0)
                {
                    _main.Add(commit);
                    _merged.Add($"Issue {unit}");
                    _marks[Mark(request.StandardInput ?? request.Arguments.MaxBy(a => a.Length)!)] = commit;
                    _heads[request.WorkingDirectory] = commit;
                }
                return new
                {
                    checkpoints = new[]
                    {
                        new { repository = Repository, branch = "main", commit, action, checks = "npm test passed 12 cases", verification = "tip", summary = "Merged the change." },
                    },
                };
            }
        }
    }

    /// <summary>As much of git as the node uses.</summary>
    private Task<(IReadOnlyList<string>, ProcessResult)> Git(ProcessSpec spec, CancellationToken _)
    {
        lock (_git)
        {
            var (args, path) = (spec.Arguments, spec.WorkingDirectory ?? "");
            string At(string name) => name == "HEAD" ? _heads.GetValueOrDefault(path, _main[^1]) : name == "FETCH_HEAD" ? _main[^1] : name;
            switch (args[0])
            {
                case "clone": _heads[args[^1]] = _main[^1]; break;
                case "fetch" when _main.Contains(args[^1]): _heads[path] = args[^1]; break; // one commit, to check out
                case "rev-parse": return Say(At("HEAD"));
                case "log" when args.FirstOrDefault(a => a.StartsWith("--grep=", StringComparison.Ordinal)) is { } find:
                    return _marks.TryGetValue(find["--grep=".Length..], out var marked) ? Say(marked) : Say();
                case "symbolic-ref": return Say("main");
                case "merge-base": return System.Threading.Tasks.Task.FromResult(FakeProcessRunner.Exit(_main.IndexOf(At(args[2])) <= _main.IndexOf(At(args[3])) ? 0 : 1));
            }
            return Say();
        }

        static Task<(IReadOnlyList<string>, ProcessResult)> Say(params string[] lines) => System.Threading.Tasks.Task.FromResult(FakeProcessRunner.Exit(0, lines));
    }

    // ---- The computers

    private FakeTimeProvider ClockOf(string computer) => computer == "desk" ? _desk : _time;
    private T Service<T>(string computer) where T : notnull => _nodes[computer].Services.GetRequiredService<T>();

    private async Task StartAsync(string computer)
    {
        if (!_disks.TryGetValue(computer, out var disk)) _disks[computer] = disk = (TestNode.NewDataDirectory(), new FakeSecretStore());
        var node = TestNode.WithData(disk.Data).OnNetwork(_network, ClockOf(computer), computer).WithSecrets(disk.Secrets).JoinFactory(_studio);
        _nodes[computer] = node;
        node.Services.GetRequiredService<FakeProcessRunner>().Script = Git;
        node.Services.GetRequiredService<FakeAgentRunner>().Streaming = (request, say, ct) => WorkAsync(computer, request, say, ct);
        var bin = Directory.CreateTempSubdirectory("tutti-bin-").FullName;
        foreach (var name in new[] { "codex", "git" }) File.WriteAllText(Path.Combine(bin, OperatingSystem.IsWindows() ? name + ".exe" : name), "");
        node.Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = bin;
        await Service<Tutti.Node.Agents.AgentRegistry>(computer).ProbeAllAsync(CancellationToken.None);
        var client = await node.CreateSessionClientAsync();
        (await client.PutAsJsonAsync("/api/node/settings", new { accepting = true, slots = 2, name = computer })).EnsureSuccessStatusCode();
        if (computer == "mac") _owner = client;
    }

    /// <summary>Lets time pass, giving the computers real time to keep up with it.</summary>
    private async Task PassAsync(TimeSpan time)
    {
        for (var until = _time.GetUtcNow() + time; _time.GetUtcNow() < until;)
        {
            await System.Threading.Tasks.Task.Delay(1);
            for (var i = 0; i < 50 && !_network.InboxesEmpty; i++) await System.Threading.Tasks.Task.Delay(1);
            _time.Advance(Step);
            if (!_asleep) _desk.Advance(Step);
        }
    }
}
