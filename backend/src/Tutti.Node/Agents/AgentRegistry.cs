using Tutti.Node.Seams;

namespace Tutti.Node.Agents;

/// <summary>The probe result for one profile (L2-028). <see cref="Reason"/>: not-found, probe-timeout, probe-failed, or why it is
/// suspended: signed-out, usage-limit (L2-271). <see cref="ResumesAt"/> is when a suspended profile is tried again.</summary>
public sealed record AgentStatus(string Name, bool Installed, string? Path, string? Version, string? Reason, DateTimeOffset? CheckedAt, DateTimeOffset? ResumesAt = null)
{
    /// <summary>Whether its runs report activity, so a hung one can be told from a quiet one (L2-273).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ReportsActivity { get; init; }
}

/// <summary>Holds the node's agent profiles and their latest probe results.</summary>
public sealed class AgentRegistry(IConfiguration configuration, Storage.IAppDataPaths paths, AgentResolver resolver, IProcessRunner processes, TimeProvider time, ILogger<AgentRegistry> logger)
{
    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan ProbeInterval = TimeSpan.FromMinutes(10);

    private readonly IReadOnlyList<AgentProfile> _profiles = Load(configuration, paths);

    private static IReadOnlyList<AgentProfile> Load(IConfiguration config, Storage.IAppDataPaths paths)
    {
        var profiles = AgentProfile.FromConfiguration(config);
        var file = Path.Combine(paths.DataDirectory, "allowed-agents.txt");
        try
        {
            var allowed = File.ReadAllLines(file).Select(s => s.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return profiles.Where(p => allowed.Contains(p.Name)).ToArray();
        }
        catch (FileNotFoundException) { return profiles; }
        catch (DirectoryNotFoundException) { return profiles; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }
    private volatile IReadOnlyDictionary<string, AgentStatus> _status = new Dictionary<string, AgentStatus>();

    public IReadOnlyList<AgentProfile> Profiles => _profiles;

    public AgentProfile? Find(string name) => _profiles.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<AgentStatus> Statuses =>
        _profiles.Select(p => (_status.GetValueOrDefault(p.Name) ?? new AgentStatus(p.Name, false, null, null, "not-probed", null))
            with { ReportsActivity = AgentEvents.For(p, text => text) is not null }).ToList();

    public AgentStatus? StatusOf(string name) => _status.GetValueOrDefault(name);

    /// <summary><c>agent:&lt;name&gt;</c> for each installed profile only (L2-028 AC2).</summary>
    public IReadOnlyList<string> Capabilities => Statuses.Where(s => s.Installed).Select(s => $"agent:{s.Name}").ToList();

    /// <summary>Unconfigured built-ins are alternatives. An explicit configuration makes a profile expected.</summary>
    public bool IsConfigured(string name) =>
        configuration.GetSection($"Tutti:Agents:{name}").Exists() || !string.IsNullOrEmpty(resolver.EnvironmentPath(name));

    public string Source(AgentStatus status)
    {
        if (Find(status.Name)?.ConfiguredPath != null) return "configuration";
        if (!string.IsNullOrWhiteSpace(resolver.EnvironmentPath(status.Name))) return "environment";
        return status.Path is null ? "unknown" : resolver.Source(status.Path);
    }

    public bool AnyInstalled => Statuses.Any(s => s.Installed);

    private readonly SemaphoreSlim _probe = new(1);
    private readonly Lock _gate = new();
    /// <summary>Profiles the worker suspended, since when, and until when for a usage limit.</summary>
    private readonly Dictionary<string, (DateTimeOffset Since, DateTimeOffset? Until)> _blocked = [];

    /// <summary>The waits after a usage limit without a reset time, for each time it is met again (L2-271).</summary>
    public static readonly IReadOnlyList<TimeSpan> LimitWaits =
        [TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(30), TimeSpan.FromHours(1), TimeSpan.FromHours(2), TimeSpan.FromHours(4)];

    /// <summary>Added to a reported reset time, which vendors round down.</summary>
    public static readonly TimeSpan LimitMargin = TimeSpan.FromMinutes(1);
    private readonly Dictionary<string, int> _limits = [];
    private readonly Dictionary<string, ITimer> _resume = [];

    /// <summary>Raised when a profile is suspended or can work again.</summary>
    public event Action? Changed;

    /// <summary>
    /// The agent said its usage limit is reached: the profile takes no job until it resets (L2-271). Several runs can
    /// say so at once, so a profile that is already suspended only moves to a later reported reset.
    /// </summary>
    public DateTimeOffset UsageLimitReached(string name, DateTimeOffset? resets)
    {
        DateTimeOffset until;
        lock (_gate)
        {
            var now = time.GetUtcNow();
            var current = _blocked.TryGetValue(name, out var block) && block.Until > now ? block.Until : null;
            if (resets is { } at) until = at + LimitMargin;
            else if (current is { } set) return set;
            else
            {
                var met = _limits[name] = _limits.GetValueOrDefault(name) + 1;
                until = now + LimitWaits[Math.Min(met, LimitWaits.Count) - 1];
            }
            if (current >= until) return current.Value;
            _blocked[name] = (now, until);
            Suspend(name, "usage-limit", until);
            _resume.Remove(name, out var timer);
            timer?.Dispose();
            _resume[name] = time.CreateTimer(_ => _ = ResumeAsync(name), null, until - now, Timeout.InfiniteTimeSpan);
        }
        logger.LogWarning("Agent {Agent} is at its usage limit and takes no job until {Until}", name, until);
        Changed?.Invoke();
        return until;
    }

    private async Task ResumeAsync(string name)
    {
        try { await ProbeAllAsync(CancellationToken.None); }
        catch (Exception ex) { logger.LogWarning(ex, "Agent {Agent} could not be checked after its usage limit reset", name); }
    }

    /// <summary>The agent finished a run, so its next limit starts with the shortest wait again.</summary>
    public void Worked(string name) { lock (_gate) _limits.Remove(name); }

    private void Suspend(string name, string reason, DateTimeOffset? until)
    {
        if (StatusOf(name) is not { } status) return;
        _status = new Dictionary<string, AgentStatus>(_status)
        {
            [name] = status with { Installed = false, Reason = reason, CheckedAt = time.GetUtcNow(), ResumesAt = until },
        };
    }

    /// <summary>
    /// The suspended profiles for peers, sent beside the capabilities as <c>tutti:suspended:&lt;name&gt;:&lt;reason&gt;:&lt;Unix seconds or 0&gt;</c>,
    /// so every computer can say why a job waits. Older versions ignore <c>tutti:</c> entries after the first.
    /// </summary>
    public IReadOnlyList<string> Suspensions => Statuses.Where(s => s.Reason is "usage-limit" or "signed-out")
        .Select(s => $"{SuspendedPrefix}{s.Name}:{s.Reason}:{s.ResumesAt?.ToUnixTimeSeconds() ?? 0}").ToList();

    public const string SuspendedPrefix = "tutti:suspended:";

    private readonly Dictionary<string, (Guid Job, DateTimeOffset At)> _signedOut = [];

    /// <summary>
    /// The job whose run found this agent signed out, once, when a run that started at <paramref name="started"/> or later
    /// worked again (L2-269 AC2). A run from before can still finish while the sign-in is gone.
    /// </summary>
    public Guid? SignedInAgain(string name, DateTimeOffset started)
    {
        lock (_gate) return _signedOut.TryGetValue(name, out var found) && started > found.At && _signedOut.Remove(name) ? found.Job : null;
    }

    public void AuthenticationFailed(string name, Guid jobId)
    {
        lock (_gate)
        {
            if (StatusOf(name) is null) return;
            _signedOut[name] = (_signedOut.TryGetValue(name, out var known) ? known.Job : jobId, time.GetUtcNow());
            _blocked[name] = (time.GetUtcNow(), null);
            Suspend(name, "signed-out", null);
        }
        Changed?.Invoke();
    }

    public async Task<IReadOnlyList<AgentStatus>> ProbeAllAsync(CancellationToken cancellationToken)
    {
        await _probe.WaitAsync(cancellationToken);
        try { return await ProbeCore(cancellationToken); }
        finally { _probe.Release(); }
    }

    private async Task<IReadOnlyList<AgentStatus>> ProbeCore(CancellationToken cancellationToken)
    {
        var results = new Dictionary<string, AgentStatus>();
        foreach (var profile in _profiles) results[profile.Name] = await ProbeAsync(profile, cancellationToken);
        lock (_gate)
        {
            var now = time.GetUtcNow();
            foreach (var (name, (since, until)) in _blocked.ToArray())
            {
                // A limit is over at its reset, whatever the check says before that. A sign-in is, once a later check passes.
                if (until is { } reset ? now < reset : results[name].CheckedAt <= since || (name != "codex" && now - since < ProbeInterval))
                    results[name] = _status[name];
                else _blocked.Remove(name);
            }
            _status = results;
        }
        Changed?.Invoke();
        return Statuses;
    }

    private async Task<AgentStatus> ProbeAsync(AgentProfile profile, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var path = resolver.Resolve(profile);
        if (resolver.AccountMismatch(path ?? profile.ConfiguredPath ?? resolver.EnvironmentPath(profile.Name)))
            return new AgentStatus(profile.Name, false, null, null, "account-mismatch", now);
        if (path is null)
        {
            logger.LogInformation("Agent {Agent} is not installed (no executable found)", profile.Name);
            return new AgentStatus(profile.Name, false, null, null, profile.ConfiguredPath != null || resolver.EnvironmentPath(profile.Name) is { Length: > 0 } ? "invalid-override" : "not-found", now);
        }

        var lines = new List<string>();
        var result = await processes.RunAsync(new ProcessSpec(path, ["--version"], null, ProbeTimeout), line =>
        {
            lock (lines) lines.Add(line);
            return ValueTask.CompletedTask;
        }, cancellationToken);

        if (result.TimedOut) return new AgentStatus(profile.Name, false, path, null, "probe-timeout", now);
        // VS Code adds a launcher to PATH even on computers without GitHub Copilot CLI.
        if (profile.Name == "copilot" && result.ExitCode == 127 &&
            string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), "copilot-shim", StringComparison.OrdinalIgnoreCase))
            return new AgentStatus(profile.Name, false, null, null, "not-found", now);

        if (!result.Started || result.ExitCode != 0)
        {
            logger.LogWarning("Agent {Agent} at {Path} failed its probe (exit {ExitCode}): {Error}", profile.Name, path, result.ExitCode, result.StartError);
            return new AgentStatus(profile.Name, false, path, null, "probe-failed", now);
        }
        var version = lines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l))?.Trim();
        logger.LogInformation("Agent {Agent} {Version} at {Path}", profile.Name, version, path);
        if (profile.Name == "codex" && profile.ArgumentTemplate == AgentProfile.Codex.ArgumentTemplate)
        {
            // Only the exit code and classification leave the probe. Never log a login URL or identity.
            var signedOut = false;
            var login = await processes.RunAsync(new ProcessSpec(path, ["login", "status"], null, ProbeTimeout), line =>
            {
                if (line.Contains("not logged in", StringComparison.OrdinalIgnoreCase)) signedOut = true;
                return ValueTask.CompletedTask;
            }, cancellationToken);
            if (login.TimedOut || !login.Started || login.ExitCode != 0 || signedOut)
                return new(profile.Name, false, path, version, login.TimedOut ? "probe-timeout" : signedOut ? "signed-out" : "login-unknown", now);
        }
        return new AgentStatus(profile.Name, true, path, version, null, now);
    }
}

/// <summary>Probes every agent at start-up and every 10 minutes (L2-028).</summary>
public sealed class AgentProbeService(AgentRegistry registry, TimeProvider time, ILogger<AgentProbeService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await registry.ProbeAllAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex) { logger.LogError(ex, "Agent probe failed"); }
            try { await Task.Delay(AgentRegistry.ProbeInterval, time, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }
}
