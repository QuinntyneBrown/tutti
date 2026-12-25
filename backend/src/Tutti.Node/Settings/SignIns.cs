using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Tutti.Node.Ledger;
using Tutti.Node.Seams;
using Tutti.Node.Security;
using Tutti.Node.Storage;
using Tutti.Node.Workflows;

namespace Tutti.Node.Settings;

/// <summary>A workflow that may use a sign-in. The key stands for its saved template, on whichever computer that is.</summary>
public sealed record AllowedWorkflow(string Key, string Title);

/// <summary>An attempt that got a sign-in's values.</summary>
public sealed record SignInUse(Guid JobId, string Title, string Workflow, DateTimeOffset At, Guid? RunId);

/// <summary>A sign-in without its values, which only the credential store has (L2-289).</summary>
public sealed record SignIn(Guid Id, string Name, string[] Variables, AllowedWorkflow[] Workflows)
{
    public string Key => JobAccess.Key(Name);
    internal static string Secret(Guid id) => $"tutti-sign-in-{id:N}";
}

/// <summary>A sign-in that Tutti doesn't accept or can't use. The message never has a value.</summary>
public sealed class SignInException(string message, string about = "values") : Exception(message)
{
    public string Field => about;
}

/// <summary>The sign-ins this computer offers to jobs of chosen workflows (L2-289).</summary>
public sealed partial class SignIns(NodeDatabase database, ISecretStore secrets, Redactor redactor, AccessRoom room, WorkflowTemplates templates, TimeProvider time)
{
    public const int MaxVariables = 8;
    /// <summary>Together. The Windows credential store and the macOS Keychain command hold no more.</summary>
    public const int MaxBytes = 1700;
    /// <summary>Shorter ones would blank out ordinary words in every job's output.</summary>
    public const int MinValue = Redactor.MinSecretLength;
    private const int MaxUses = 20;

    [GeneratedRegex(@"\A[A-Z][A-Z0-9_]{0,63}\z")]
    private static partial Regex Variable();

    // These change how programs start, or belong to Tutti, Git or the agents.
    [GeneratedRegex(@"\A(?:TUTTI_|GIT_|LD_|DYLD_|SSH_|DOTNET_|COMPlus_|NODE_|NPM_|CLAUDE_|ANTHROPIC_|OPENAI_|CODEX_|COPILOT_|(?:PATH|PATHEXT|HOME|USERPROFILE|APPDATA|LOCALAPPDATA|COMSPEC|SHELL|SYSTEMROOT|WINDIR|TEMP|TMP|TMPDIR|PYTHONPATH|PYTHONSTARTUP|PERL5LIB|RUBYOPT|BASH_ENV|ENV|IFS|EDITOR|PAGER|BROWSER|HTTP_PROXY|HTTPS_PROXY|ALL_PROXY)\z)")]
    private static partial Regex Reserved();

    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IReadOnlyList<SignIn>? _signIns;

    /// <summary>Raised after a change, so that the worker looks for jobs again.</summary>
    public event Action? Changed;

    public IReadOnlyList<SignIn> All { get { lock (_lock) return _signIns ??= Load(); } }

    /// <summary>One per sign-in, and one per workflow that may use it. Peers see no more than these.</summary>
    public IEnumerable<string> Capabilities => All.SelectMany(CapabilitiesOf);

    private static IEnumerable<string> CapabilitiesOf(SignIn signIn) =>
        signIn.Workflows.Select(w => $"{JobAccess.SignIn}{signIn.Key}:{w.Key}").Prepend(JobAccess.SignIn + signIn.Key);

    private List<SignIn> Load()
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id, name, variables, workflows FROM sign_ins ORDER BY key;";
        using var reader = cmd.ExecuteReader();
        var found = new List<SignIn>();
        while (reader.Read())
            found.Add(new(Guid.Parse(reader.GetString(0)), reader.GetString(1),
                JsonSerializer.Deserialize<string[]>(reader.GetString(2))!, JsonSerializer.Deserialize<AllowedWorkflow[]>(reader.GetString(3))!));
        room.Use(JobAccess.SignIn, found.SelectMany(CapabilitiesOf));
        return found;
    }

    /// <summary>Creates or changes a sign-in. A null value keeps the saved one.</summary>
    public async Task<SignIn> SaveAsync(string name, string? replaces, IReadOnlyDictionary<string, string?> values, IReadOnlyCollection<string> workflows, CancellationToken ct)
    {
        if (!JobAccess.IsName(name)) throw new SignInException(JobAccess.NameRule, "name");
        await _gate.WaitAsync(ct);
        try
        {
            var key = JobAccess.Key(name);
            var old = All.FirstOrDefault(s => s.Key == JobAccess.Key(replaces ?? name));
            if (All.Any(s => s.Key == key && s.Id != old?.Id)) throw new SignInException("Another sign-in has this name.", "name");
            if (old is null && All.Count >= JobAccess.MaxNames) throw new SignInException($"Use at most {JobAccess.MaxNames} sign-ins.", "name");
            if (values.Count is 0 or > MaxVariables) throw new SignInException($"Add 1 to {MaxVariables} values.");
            var kept = old is null ? [] : await ReadAsync(old, ct) ?? [];
            var full = new Dictionary<string, string>();
            foreach (var (variable, given) in values)
            {
                if (!Variable().IsMatch(variable)) throw new SignInException("Name each variable with capital letters, digits and underscores, such as STUDIO_PASSWORD.");
                if (Reserved().IsMatch(variable)) throw new SignInException($"{variable} is used by Tutti, the agent or the system. Choose another name.");
                if ((given ?? kept.GetValueOrDefault(variable)) is not { } value) throw new SignInException($"Enter a value for {variable}.");
                if (value.Trim().Length < MinValue || value.Any(char.IsControl)) throw new SignInException($"The value of {variable} needs at least {MinValue} characters on one line.");
                full[variable] = value;
            }
            var options = Options(old?.Workflows ?? []).ToDictionary(o => o.Key);
            var allowed = workflows.Distinct().Select(w => options.TryGetValue(w, out var known) ? known
                : throw new SignInException("Choose workflows from the list.", "workflows")).ToArray();
            var saved = new SignIn(Guid.NewGuid(), name, [.. full.Keys], allowed);
            if (!room.Fits(JobAccess.SignIn, All.Where(s => s.Id != old?.Id).Append(saved).SelectMany(CapabilitiesOf)))
                throw new SignInException(AccessRoom.Full, "name");
            var bytes = JsonSerializer.SerializeToUtf8Bytes(full);
            if (bytes.Length > MaxBytes) throw new SignInException("The values are too long to keep together.");

            Cover(full);
            // The new values get their own place, so a failure on the way leaves the old ones as they were.
            await secrets.WriteAsync(SignIn.Secret(saved.Id), bytes, ct);
            using (var db = database.Open())
            using (var tx = db.BeginTransaction())
            using (var cmd = db.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = """
                    DELETE FROM sign_ins WHERE id = $old;
                    INSERT INTO sign_ins (id, key, name, variables, workflows) VALUES ($id, $key, $name, $variables, $workflows);
                    UPDATE sign_in_uses SET sign_in = $id WHERE sign_in = $old;
                    UPDATE tool_servers SET sign_in = $key WHERE sign_in = $oldKey;
                    """;
                cmd.Parameters.AddWithValue("$old", old?.Id.ToString() ?? "");
                cmd.Parameters.AddWithValue("$id", saved.Id.ToString());
                cmd.Parameters.AddWithValue("$key", key);
                cmd.Parameters.AddWithValue("$oldKey", old?.Key ?? key);
                cmd.Parameters.AddWithValue("$name", name);
                cmd.Parameters.AddWithValue("$variables", JsonSerializer.Serialize(saved.Variables));
                cmd.Parameters.AddWithValue("$workflows", JsonSerializer.Serialize(saved.Workflows));
                cmd.ExecuteNonQuery();
                tx.Commit();
            }
            lock (_lock) _signIns = Load();
            if (old is not null) await secrets.DeleteAsync(SignIn.Secret(old.Id), CancellationToken.None);
            Changed?.Invoke();
            return saved;
        }
        finally { _gate.Release(); }
    }

    public async Task<bool> RemoveAsync(string name, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (All.FirstOrDefault(s => s.Key == JobAccess.Key(name)) is not { } old) return false;
            await secrets.DeleteAsync(SignIn.Secret(old.Id), ct);
            using (var db = database.Open())
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM sign_ins WHERE id = $id; DELETE FROM sign_in_uses WHERE sign_in = $id;";
                cmd.Parameters.AddWithValue("$id", old.Id.ToString());
                cmd.ExecuteNonQuery();
            }
            lock (_lock) _signIns = Load();
        }
        finally { _gate.Release(); }
        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// The values for one attempt, if the job's workflow may use them now. <paramref name="asked"/> is what the job's
    /// capability names: the sign-in and the workflow.
    /// </summary>
    public async Task<(SignIn SignIn, IReadOnlyDictionary<string, string> Values)> OpenAsync(string asked, JobState job, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var (key, workflow) = asked.Split(':', 2) is [var a, var b] ? (a, b) : (asked, "");
            if (All.FirstOrDefault(s => s.Key == key) is not { } signIn) throw new SignInException($"This computer no longer has the sign-in {key}.");
            if (signIn.Workflows.FirstOrDefault(w => w.Key == workflow) is not { } allowed)
                throw new SignInException($"The sign-in {signIn.Name} is not allowed for this workflow.");
            var values = await ReadAsync(signIn, ct) ?? throw new SignInException($"This computer's credential store has no values for the sign-in {signIn.Name}. Save it again in Settings.");
            Cover(values);
            Used(signIn, allowed, job);
            return (signIn, values);
        }
        catch (SecretStoreException) { throw new SignInException($"This computer's credential store can't be read for the sign-in {asked.Split(':')[0]}."); }
        finally { _gate.Release(); }
    }

    /// <summary>The values for a tool server that the owner gave this sign-in (L2-290 AC8). A connection test has no job.</summary>
    public async Task<IReadOnlyDictionary<string, string>> OpenForServerAsync(string key, string server, JobState? job, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (All.FirstOrDefault(s => s.Key == key) is not { } signIn) throw new SignInException($"This computer has no sign-in {key}.");
            var values = await ReadAsync(signIn, ct) ?? throw new SignInException($"This computer's credential store has no values for the sign-in {signIn.Name}. Save it again in Settings.");
            Cover(values);
            if (job is not null) Used(signIn, new("", $"Tool server {server}"), job);
            return values;
        }
        catch (SecretStoreException) { throw new SignInException($"This computer's credential store can't be read for the sign-in {key}."); }
        finally { _gate.Release(); }
    }

    /// <summary>Hides the saved values from output from the start, also from jobs that did not ask for them.</summary>
    public async Task CoverAllAsync(CancellationToken ct)
    {
        foreach (var signIn in All)
            if (await ReadAsync(signIn, ct) is { } values) Cover(values);
    }

    // The old values stay covered after a change: a job that got them may still be running.
    private void Cover(IReadOnlyDictionary<string, string> values) => redactor.CoverValues(values.Values);

    private async Task<Dictionary<string, string>?> ReadAsync(SignIn signIn, CancellationToken ct) =>
        await secrets.ReadAsync(SignIn.Secret(signIn.Id), ct) is { } bytes ? JsonSerializer.Deserialize<Dictionary<string, string>>(bytes) : null;

    /// <summary>
    /// The workflows that can be allowed: those saved here, those allowed before, and those of jobs that wait for a
    /// sign-in, which another computer may have started.
    /// </summary>
    public IReadOnlyList<AllowedWorkflow> Options(IEnumerable<AllowedWorkflow> allowed)
    {
        var options = templates.List().Select(t => new AllowedWorkflow(JobAccess.WorkflowKey(t.Id), t.Title)).Concat(allowed);
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT DISTINCT c.value, json_extract(state, '$.draft.title') FROM jobs, json_each(state, '$.draft.requiredCapabilities') c
            WHERE status = 'Queued' AND c.value LIKE 'sign-in:%:%' ORDER BY 2 LIMIT 50;
            """;
        using var reader = cmd.ExecuteReader();
        var waiting = new List<AllowedWorkflow>();
        while (reader.Read())
            if (reader.GetString(0).Split(':')[^1] is { } key && key != JobAccess.Unsaved) waiting.Add(new(key, $"The workflow of the waiting job “{reader.GetString(1)}”"));
        return [.. options.Concat(waiting).DistinctBy(o => o.Key)];
    }

    private void Used(SignIn signIn, AllowedWorkflow workflow, JobState job)
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            INSERT INTO sign_in_uses (sign_in, job_id, title, workflow, at) VALUES ($id, $job, $title, $workflow, $at);
            DELETE FROM sign_in_uses WHERE sign_in = $id AND rowid NOT IN (SELECT rowid FROM sign_in_uses WHERE sign_in = $id ORDER BY rowid DESC LIMIT 200);
            """;
        cmd.Parameters.AddWithValue("$id", signIn.Id.ToString());
        cmd.Parameters.AddWithValue("$job", job.JobId.ToString());
        cmd.Parameters.AddWithValue("$title", job.Draft.Title);
        cmd.Parameters.AddWithValue("$workflow", workflow.Title);
        cmd.Parameters.AddWithValue("$at", time.GetUtcNow().ToUnixTimeMilliseconds());
        cmd.ExecuteNonQuery();
    }

    /// <summary>The latest attempts that got the values. The run is known only on the computer that started it.</summary>
    public IReadOnlyList<SignInUse> Uses(SignIn signIn)
    {
        using var db = database.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT u.job_id, u.title, u.workflow, u.at, COALESCE(
                (SELECT r.id FROM workflow_runs r, json_each(r.jobs) l WHERE json_extract(l.value, '$.jobId') = u.job_id LIMIT 1),
                (SELECT g.run_id FROM workflow_generators g, json_each(g.tasks) t WHERE json_extract(t.value, '$.jobId') = u.job_id LIMIT 1))
            FROM (SELECT rowid AS n, * FROM sign_in_uses WHERE sign_in = $id ORDER BY rowid DESC LIMIT $max) u ORDER BY u.n DESC;
            """;
        cmd.Parameters.AddWithValue("$id", signIn.Id.ToString());
        cmd.Parameters.AddWithValue("$max", MaxUses);
        using var reader = cmd.ExecuteReader();
        var uses = new List<SignInUse>();
        while (reader.Read())
            uses.Add(new(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetString(2),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3)), reader.IsDBNull(4) ? null : Guid.Parse(reader.GetString(4))));
        return uses;
    }
}

/// <summary>
/// The space for offered names in an announcement, which is one datagram of 1,200 bytes. One that doesn't fit isn't
/// sent, and the computer would leave the factory.
/// </summary>
public sealed class AccessRoom
{
    private const int Bytes = 400;
    public const string Full = "This computer offers too many names, or names that are too long. Shorten or remove some.";
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> _used = new();

    private static int Size(IEnumerable<string> capabilities) => capabilities.Sum(c => c.Length + 1);

    public void Use(string kind, IEnumerable<string> capabilities) => _used[kind] = Size(capabilities);

    public bool Fits(string kind, IEnumerable<string> capabilities) => _used.Where(u => u.Key != kind).Sum(u => u.Value) + Size(capabilities) <= Bytes;
}

/// <summary>Reads the sign-ins once at the start, so that their values are hidden from the first line of output.</summary>
public sealed class SignInStartup(SignIns signIns, ILogger<SignInStartup> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = Task.Run(async () =>
        {
            try { await signIns.CoverAllAsync(CancellationToken.None); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not read the saved sign-ins"); }
        }, CancellationToken.None);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
