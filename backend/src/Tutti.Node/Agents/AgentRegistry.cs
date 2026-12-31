using Tutti.Node.Seams;

namespace Tutti.Node.Agents;

/// <summary>The probe result for one profile (L2-028). <see cref="Reason"/>: not-found, probe-timeout, probe-failed, or why it is
/// suspended: signed-out, usage-limit (L2-271). <see cref="ResumesAt"/> is when a suspended profile is tried again.</summary>
public sealed record AgentStatus(string Name, bool Installed, string? Path, string? Version, string? Reason, DateTimeOffset? CheckedAt, DateTimeOffset? ResumesAt = null)
{
    // L2-352. Installed is the historical scheduler flag, including suspensions.
    public bool ExecutableFound => Path is not null;
    public string? SetupProvider { get; init; }
    public string Readiness => Reason ?? (AuthTimedOut ? "probe-timeout" : Installed && Verified ? "ready" : "unknown");
    internal bool Verified { get; init; }
    internal bool AuthTimedOut { get; init; }

    /// <summary>Whether its runs report activity, so a hung one can be told from a quiet one (L2-273).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ReportsActivity { get; init; }

    /// <summary>When the agent's sign-in ends, only when the agent's own command reports it (L2-337).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? SignInExpiresAt { get; init; }
}

/// <summary>Holds the node's agent profiles and their latest probe results.</summary>
public sealed class AgentRegistry(IConfiguration configuration, Storage.IAppDataPaths paths, AgentResolver resolver, IProcessRunner processes, TimeProvider time, ILogger<AgentRegistry> logger) : IDisposable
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
        _profiles.Select(p =>
        {
            var status = _status.GetValueOrDefault(p.Name) ?? new AgentStatus(p.Name, false, null, null, "not-probed", null);
            return status with
            {
                ReportsActivity = AgentEvents.For(p, text => text) is not null,
                SetupProvider = p.HasBuiltInArguments ? p.Name : null,
                Verified = status.Verified && !(status.SignInExpiresAt <= time.GetUtcNow()),
            };
        }).ToList();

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
    private readonly AgentLimitStore _store = new(paths, logger);
    private readonly Dictionary<string, AgentLimit> _limits = [];
    private readonly Dictionary<string, DateTimeOffset> _nextCheck = [];
    private bool _restored;
    private bool _disposed;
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
            if (_limits.TryGetValue(name, out var active) && active.Until > now &&
                (resets is null || active.Until >= resets.Value + LimitMargin)) return active.Until;
            until = SetLimit(name, now, resets);
            Suspend(name, "usage-limit", until);
        }
        logger.LogWarning("Agent {Agent} is at its usage limit and takes no job until {Until}", name, until);
        Changed?.Invoke();
        return until;
    }

    private DateTimeOffset SetLimit(string name, DateTimeOffset now, DateTimeOffset? resets)
    {
        var step = _limits.GetValueOrDefault(name)?.Step ?? 0;
        var until = resets is { } at ? at + LimitMargin : now + LimitWaits[Math.Min(step, LimitWaits.Count - 1)];
        if (resets is null) step = Math.Min(step + 1, LimitWaits.Count);
        _limits[name] = new(until, step);
        _store.Save(_limits);
        Arm(name, now, until);
        return until;
    }

    private void Arm(string name, DateTimeOffset now, DateTimeOffset until)
    {
        _blocked[name] = (now, until);
        _nextCheck[name] = now + ProbeInterval;
        _resume.Remove(name, out var timer);
        timer?.Dispose();
        if (!_disposed && until > now)
            _resume[name] = time.CreateTimer(_ => _ = ResumeAsync(name), null, until - now, Timeout.InfiniteTimeSpan);
    }

    private void Restore()
    {
        if (_restored) return;
        _restored = true;
        var now = time.GetUtcNow();
        foreach (var (name, limit) in _store.Read())
        {
            if (limit is null || !_profiles.Any(p => p.Name == name) || limit.Step < 0 || limit.Step > LimitWaits.Count ||
                limit.Until > now + UsageLimit.Furthest + LimitMargin || _limits.ContainsKey(name)) continue;
            _limits[name] = limit;
            if (limit.Until != default) Arm(name, now, limit.Until);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            foreach (var timer in _resume.Values) timer.Dispose();
            _resume.Clear();
        }
    }

    private async Task ResumeAsync(string name)
    {
        try { await ProbeAllAsync(CancellationToken.None); }
        catch (Exception ex) { logger.LogWarning(ex, "Agent {Agent} could not be checked after its usage limit reset", name); }
    }

    /// <summary>The agent finished a run, so its next limit starts with the shortest wait again.</summary>
    public void Worked(string name)
    {
        lock (_gate)
            if (!_blocked.ContainsKey(name) && _limits.Remove(name)) _store.Save(_limits);
    }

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
    public const string SignInExpiryPrefix = "tutti:signin-exp:";

    /// <summary>Reported sign-in expiry timestamps for peers, sent beside the capabilities (L2-337).</summary>
    public IReadOnlyList<string> SignInExpiries => Statuses.Where(s => s.SignInExpiresAt is not null)
        .Select(s => $"{SignInExpiryPrefix}{s.Name}:{s.SignInExpiresAt!.Value.ToUnixTimeSeconds()}").ToList();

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
            if (_blocked.TryGetValue(name, out var active) && active.Until is not null) return;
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
        lock (_gate) Restore();
        var results = new Dictionary<string, AgentStatus>();
        var checks = new Dictionary<string, (AgentLimit? Limit, AgentQuota.Report Report)>();
        foreach (var profile in _profiles)
        {
            var name = profile.Name;
            var status = results[name] = await ProbeAsync(profile, cancellationToken);
            AgentLimit? limit = null;
            lock (_gate)
            {
                var now = time.GetUtcNow();
                if (_blocked.TryGetValue(name, out var block))
                {
                    if (block.Until is not { } until || (now < until && now < _nextCheck[name])) continue;
                    limit = _limits[name];
                }
                else if (!status.Installed || StatusOf(name)?.Installed == true) continue;
            }
            AgentQuota.Report report = default;
            try { report = await AgentQuota.CheckAsync(profile, status, processes, paths.DataDirectory, time, cancellationToken); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException)
            {
                logger.LogWarning("Cannot check quota for {Agent} ({Error})", name, ex.GetType().Name);
            }
            checks[name] = (limit, report);
        }
        lock (_gate)
        {
            if (_disposed) return Statuses;
            var now = time.GetUtcNow();
            foreach (var (name, (prior, report)) in checks)
                if (prior is null && report.State == AgentQuota.State.Exhausted && !_blocked.ContainsKey(name))
                    SetLimit(name, now, report.Reset);
            foreach (var (name, (since, until)) in _blocked.ToArray())
            {
                if (until is null)
                {
                    if (results[name].CheckedAt <= since || (name != "codex" && now - since < ProbeInterval))
                        results[name] = _status[name];
                    else _blocked.Remove(name);
                    continue;
                }
                // A concurrent failure can replace the deadline while the command is running.
                if (checks.TryGetValue(name, out var check) && check.Limit is not null && ReferenceEquals(check.Limit, _limits[name]))
                {
                    _nextCheck[name] = now + ProbeInterval;
                    if (check.Report.State == AgentQuota.State.Available || (now >= until && check.Report.State == AgentQuota.State.Unknown))
                    {
                        _blocked.Remove(name);
                        _nextCheck.Remove(name);
                        _resume.Remove(name, out var timer);
                        timer?.Dispose();
                        if (check.Report.State == AgentQuota.State.Available || check.Limit.Step == 0) _limits.Remove(name);
                        else _limits[name] = check.Limit with { Until = default };
                        _store.Save(_limits);
                        continue;
                    }
                    if (now >= until) SetLimit(name, now, check.Report.Reset);
                }
                results[name] = results[name] with { Installed = false, Reason = "usage-limit", ResumesAt = _blocked[name].Until };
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
            return new AgentStatus(profile.Name, true, path, version, null, now) { Verified = true };
        }
        if (profile.Name == "claude" && profile.ArgumentTemplate == AgentProfile.Claude.ArgumentTemplate)
        {
            var (loggedIn, expiresAt, timedOut) = await ProbeClaudeAuthAsync(path, cancellationToken);
            if (loggedIn == false) return new(profile.Name, false, path, version, "signed-out", now);
            return new AgentStatus(profile.Name, true, path, version, null, now) { SignInExpiresAt = expiresAt, Verified = loggedIn == true, AuthTimedOut = timedOut };
        }
        return new AgentStatus(profile.Name, true, path, version, null, now);
    }

    // L2-337: keep only loggedIn and loginExpiresAt from `claude auth status`; discard all account details.
    private async Task<(bool? LoggedIn, DateTimeOffset? ExpiresAt, bool TimedOut)> ProbeClaudeAuthAsync(string path, CancellationToken cancellationToken)
    {
        var output = new System.Text.StringBuilder();
        var auth = await processes.RunAsync(new ProcessSpec(path, ["auth", "status"], null, ProbeTimeout), line =>
        {
            lock (output)
            {
                if (output.Length <= 65_536) output.AppendLine(line);
            }
            return ValueTask.CompletedTask;
        }, cancellationToken);
        if (!auth.Started || auth.TimedOut || output.Length == 0 || output.Length > 65_536) return (null, null, auth.TimedOut);
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(output.ToString());
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object) return default;
            if (doc.RootElement.TryGetProperty("loggedIn", out var loggedIn) && loggedIn.ValueKind == System.Text.Json.JsonValueKind.False)
                return (false, null, false);
            bool? verified = auth.ExitCode == 0 && loggedIn.ValueKind == System.Text.Json.JsonValueKind.True ? true : null;
            if (!doc.RootElement.TryGetProperty("loginExpiresAt", out var expires) || expires.ValueKind == System.Text.Json.JsonValueKind.Null)
                return (verified, null, false);
            if (expires.ValueKind == System.Text.Json.JsonValueKind.String && expires.TryGetDateTimeOffset(out var at))
                return (verified, at, false);
        }
        catch (System.Text.Json.JsonException)
        {
            // Ignore non-JSON output: say nothing about expiry when the agent does not report it.
        }
        return default;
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
