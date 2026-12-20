using Tutti.Node.Seams;

namespace Tutti.Node.Agents;

/// <summary>The probe result for one profile (L2-028). <see cref="Reason"/>: not-found, probe-timeout, probe-failed.</summary>
public sealed record AgentStatus(string Name, bool Installed, string? Path, string? Version, string? Reason, DateTimeOffset? CheckedAt);

/// <summary>Holds the node's agent profiles and their latest probe results.</summary>
public sealed class AgentRegistry(IConfiguration configuration, AgentResolver resolver, IProcessRunner processes, TimeProvider time, ILogger<AgentRegistry> logger)
{
    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan ProbeInterval = TimeSpan.FromMinutes(10);

    private readonly IReadOnlyList<AgentProfile> _profiles = AgentProfile.FromConfiguration(configuration);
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

    public bool AnyInstalled => Statuses.Any(s => s.Installed);

    public async Task<IReadOnlyList<AgentStatus>> ProbeAllAsync(CancellationToken cancellationToken)
    {
        var results = new Dictionary<string, AgentStatus>();
        foreach (var profile in _profiles) results[profile.Name] = await ProbeAsync(profile, cancellationToken);
        _status = results;
        return Statuses;
    }

    private async Task<AgentStatus> ProbeAsync(AgentProfile profile, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var path = resolver.Resolve(profile);
        if (path is null)
        {
            logger.LogInformation("Agent {Agent} is not installed (no executable found)", profile.Name);
            return new AgentStatus(profile.Name, false, null, null, "not-found", now);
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
