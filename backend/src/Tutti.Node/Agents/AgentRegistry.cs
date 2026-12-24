using Tutti.Node.Seams;

namespace Tutti.Node.Agents;

/// <summary>The probe result for one profile (L2-028). <see cref="Reason"/>: not-found, probe-timeout, probe-failed.</summary>
public sealed record AgentStatus(string Name, bool Installed, string? Path, string? Version, string? Reason, DateTimeOffset? CheckedAt);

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
        _profiles.Select(p => _status.GetValueOrDefault(p.Name) ?? new AgentStatus(p.Name, false, null, null, "not-probed", null)).ToList();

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
    private readonly Dictionary<string, DateTimeOffset> _blocked = [];

    private readonly Dictionary<string, Guid> _signedOut = [];

    /// <summary>The job whose run found this agent signed out, once, when the agent works again (L2-269 AC2).</summary>
    public Guid? SignedInAgain(string name)
    {
        lock (_gate) return _signedOut.Remove(name, out var job) ? job : null;
    }

    public void AuthenticationFailed(string name, Guid jobId)
    {
        lock (_gate)
        {
            if (StatusOf(name) is not { } status) return;
            _signedOut.TryAdd(name, jobId);
            _blocked[name] = time.GetUtcNow();
            _status = new Dictionary<string, AgentStatus>(_status)
            {
                [name] = status with { Installed = false, Reason = "signed-out", CheckedAt = time.GetUtcNow() },
            };
        }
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
            foreach (var (name, at) in _blocked.ToArray())
            {
                if (results[name].CheckedAt <= at || (name != "codex" && time.GetUtcNow() - at < ProbeInterval))
                    results[name] = _status[name];
                else _blocked.Remove(name);
            }
            _status = results;
        }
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
