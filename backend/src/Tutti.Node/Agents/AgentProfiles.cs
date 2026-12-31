using Tutti.Node.Seams;

namespace Tutti.Node.Agents;

/// <summary>Settings for one agent profile under <c>Tutti:Agents:&lt;name&gt;</c> (L2-028).</summary>
public sealed class AgentProfileOptions
{
    public string? Path { get; set; }
    public string[]? Arguments { get; set; }
    public string? DefaultModel { get; set; }
    public int? TimeoutSeconds { get; set; }
    public Dictionary<string, string?>? Tiers { get; set; }
}

/// <summary>An agent CLI the node can run: argument template with <c>{prompt}</c>, <c>{model}</c>, <c>{workspace}</c>.</summary>
public sealed record AgentProfile(string Name, IReadOnlyList<string> ArgumentTemplate, string? DefaultModel, TimeSpan? Timeout, string? ConfiguredPath = null)
{
    public const int MinTimeoutSeconds = 60;
    public const int MaxTimeoutSeconds = 14_400;
    /// <summary>Suggested 30-minute timeout when an owner turns the timer on in Settings (L2-263); off by default.</summary>
    public const int DefaultTimeoutSeconds = 1800;

    // Only built-in templates may drop the model option to defer to the CLI's own settings.
    internal bool OptionalModel { get; init; }

    /// <summary>Model name configured for each supported tier on this provider (L2-311).</summary>
    public IReadOnlyDictionary<ModelTier, string> ModelTiers { get; init; } = Agents.ModelTiers.Empty;

    /// <summary>Resolves the model to pass for <paramref name="tier"/>, or <see cref="DefaultModel"/> when null (L2-311).</summary>
    public string? ResolveModel(ModelTier? tier) =>
        tier is null ? DefaultModel : ModelTiers.GetValueOrDefault(tier.Value);

    // Claude and Codex report events as JSON lines, which AgentEvents reads (L2-272).
    /// <summary>The built-in profile for Claude Code, run non-interactively in the job's workspace.</summary>
    public static AgentProfile Claude { get; } = new(
        "claude",
        ["-p", "{prompt}", "--model", "{model}", "--dangerously-skip-permissions", "--output-format", "stream-json", "--verbose"],
        "sonnet",
        null)
    {
        ModelTiers = Agents.ModelTiers.Map("claude-fable-5-2", "Opus", "Sonnet", "Haiku"),
    };

    /// <summary>Codex can work in a scratch directory as well as a cloned repository.</summary>
    public static AgentProfile Codex { get; } = new(
        "codex",
        ["exec", "--json", "--yolo", "--skip-git-repo-check", "--model={model}", "--", "{prompt}"],
        null,
        null)
    {
        OptionalModel = true,
        ModelTiers = Agents.ModelTiers.Map("gpt-6.3-astra", "gpt-6.2-sol", "gpt-6.1-terra", "gpt-6-luna"),
    };

    // L2-028 AC15–AC16: every built-in profile launches with unrestricted permissions; never rewrite or advertise git:publish for a custom template.
    internal bool SupportsPublication => CodexInput.Supported(this)
        || ArgumentTemplate == Claude.ArgumentTemplate
        || ArgumentTemplate == Antigravity.ArgumentTemplate
        || ArgumentTemplate == Copilot.ArgumentTemplate;

    /// <summary>Tutti can only name a job's tool servers in arguments of its own (L2-290 AC6).</summary>
    public bool SupportsToolServers => HasBuiltInArguments;

    internal bool HasBuiltInArguments => ArgumentTemplate == Claude.ArgumentTemplate || ArgumentTemplate == Codex.ArgumentTemplate
        || ArgumentTemplate == Antigravity.ArgumentTemplate || ArgumentTemplate == Copilot.ArgumentTemplate;

    public static AgentProfile Antigravity { get; } = new(
        "agy",
        ["--dangerously-skip-permissions", "--mode", "auto", "--model={model}", "--print", "{prompt}"],
        null,
        null)
    {
        OptionalModel = true,
        ModelTiers = Agents.ModelTiers.Map("gemini-4-carbon", "gemini-4-neon", "gemini-helium", "gemini-4-hydrogen"),
    };

    public static AgentProfile Copilot { get; } = new(
        "copilot",
        ["--yolo", "--no-ask-user", "--silent", "--model={model}", "--prompt", "{prompt}"],
        null,
        null)
    { OptionalModel = true };

    public static IReadOnlyList<AgentProfile> FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("Tutti:Agents");
        var profiles = new Dictionary<string, AgentProfile>(StringComparer.OrdinalIgnoreCase)
        {
            [Claude.Name] = Claude,
            [Codex.Name] = Codex,
            [Antigravity.Name] = Antigravity,
            [Copilot.Name] = Copilot,
        };
        foreach (var child in section.GetChildren())
        {
            var o = child.Get<AgentProfileOptions>() ?? new AgentProfileOptions();
            var name = child.Key.ToLowerInvariant();
            var baseline = profiles.GetValueOrDefault(name) ?? new AgentProfile(name, ["{prompt}"], null, null);
            profiles[name] = baseline with
            {
                ArgumentTemplate = o.Arguments is { Length: > 0 } a ? a : baseline.ArgumentTemplate,
                OptionalModel = baseline.OptionalModel && o.Arguments is not { Length: > 0 },
                DefaultModel = o.DefaultModel ?? baseline.DefaultModel,
                ModelTiers = Agents.ModelTiers.Merge(baseline.ModelTiers, o.Tiers),
                Timeout = o.TimeoutSeconds switch
                {
                    <= 0 => null,
                    { } t => TimeSpan.FromSeconds(Math.Clamp(t, MinTimeoutSeconds, MaxTimeoutSeconds)),
                    null => baseline.Timeout,
                },
                ConfiguredPath = string.IsNullOrWhiteSpace(o.Path) ? null : o.Path,
            };
        }
        // Default priority before the owner ranks the profiles.
        var allow = configuration["Tutti:AllowedAgents"]?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return profiles.Values.Where(p => allow is null || allow.Contains(p.Name, StringComparer.OrdinalIgnoreCase)).OrderByDescending(p => p.Name == Codex.Name)
            .ThenBy(p => p.Name is "agy" or "copilot")
            .ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
    }
}

/// <summary>Builds an agent's argument list from its template (L2-028 AC4).</summary>
public static class AgentArguments
{
    /// <summary>
    /// The arguments that go on with an earlier session (L2-274). Only for the built-in profiles whose events name one:
    /// an owner's own arguments are never rewritten.
    /// </summary>
    public static IReadOnlyList<string> Resume(AgentProfile profile, string prompt, string session, string workspace, string? model = null)
    {
        var args = Build(profile, prompt, model, workspace).ToList();
        if (profile.ArgumentTemplate == AgentProfile.Claude.ArgumentTemplate) args.AddRange(["--resume", session]);
        else if (profile.ArgumentTemplate == AgentProfile.Codex.ArgumentTemplate)
        {
            args.Insert(args.Count - 2, "resume"); // before "--" and the prompt
            args.Insert(args.Count - 1, session);
        }
        else throw new ArgumentException($"{profile.Name} has no sessions to resume.", nameof(profile));
        return args;
    }

    /// <summary>Whether the output of a failed run says that the session is gone, in the words of Claude Code or Codex.</summary>
    public static bool SessionLost(string output) =>
        output.Contains("No conversation found with session ID", StringComparison.OrdinalIgnoreCase)
        || output.Contains("no rollout found for", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Each template entry becomes exactly one argument, with placeholders substituted as literal text,
    /// so a prompt like <c>; rm -rf ~</c> reaches the agent unchanged and never meets a shell.
    /// </summary>
    public static IReadOnlyList<string> Build(AgentProfile profile, string prompt, string? model, string workspace)
    {
        model ??= profile.DefaultModel;
        var omitModel = profile.OptionalModel && string.IsNullOrWhiteSpace(model);
        return profile.ArgumentTemplate
            .Where(entry => !omitModel || entry != "--model={model}")
            .Select(entry => entry
                .Replace("{prompt}", "\u0000P\u0000", StringComparison.Ordinal)
                .Replace("{model}", model ?? "", StringComparison.Ordinal)
                .Replace("{workspace}", workspace, StringComparison.Ordinal)
                .Replace("\u0000P\u0000", prompt, StringComparison.Ordinal))
            .ToList();
    }
}

/// <summary>
/// Finds an agent's executable (L2-028): configuration, then <c>TUTTI_AGENT_&lt;NAME&gt;_BIN</c>, then
/// well-known install folders, then <c>PATH</c>. On Windows only <c>.exe</c> and <c>.com</c> files are used:
/// batch wrappers would run through <c>cmd.exe</c>, which parses arguments.
/// </summary>
public sealed class AgentResolver(IProcessEnvironment env)
{
    public string? EnvironmentPath(string name) => env.Get($"TUTTI_AGENT_{name.ToUpperInvariant()}_BIN");

    public static bool DifferentWindowsAccount(string home, string path)
    {
        var owner = home.Replace('/', '\\').TrimEnd('\\');
        var parent = owner.LastIndexOf('\\');
        if (parent < 0 || !owner[..parent].EndsWith(@"\Users", StringComparison.OrdinalIgnoreCase)) return false;
        var candidate = path.Replace('/', '\\');
        return candidate.StartsWith(owner[..(parent + 1)], StringComparison.OrdinalIgnoreCase)
            && !candidate.StartsWith(owner + "\\", StringComparison.OrdinalIgnoreCase);
    }

    public bool AccountMismatch(string? path) => OperatingSystem.IsWindows() && path != null &&
        env.Get("USERPROFILE") is { } user && DifferentWindowsAccount(user, path);

    public string? Resolve(AgentProfile profile)
    {
        if (profile.ConfiguredPath is { } configured) return Existing(configured);
        if (EnvironmentPath(profile.Name) is { Length: > 0 } fromEnv) return Existing(fromEnv);
        foreach (var dir in WellKnownFolders(profile.Name).Concat(PathFolders()))
            foreach (var candidate in Candidates(dir, profile.Name))
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
        return null;
    }

    private static string? Existing(string path) =>
        File.Exists(path) && (!OperatingSystem.IsWindows() || Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".com")
            ? Path.GetFullPath(path) : null;

    public static IEnumerable<string> CodexFolders(string npm, bool arm)
    {
        var arch = arm ? "arm64" : "x64";
        var target = (arm ? "aarch64" : "x86_64") + "-pc-windows-msvc";
        var packages = Path.Combine(npm, "node_modules", "@openai");
        var cli = Path.Combine(packages, "codex");
        var native = "codex-win32-" + arch;
        foreach (var root in new[] { Path.Combine(cli, "node_modules", "@openai", native), Path.Combine(packages, native), cli })
            yield return Path.Combine(root, "vendor", target, "codex");
    }

    public string Source(string path)
    {
        if (path.Contains("node_modules", StringComparison.OrdinalIgnoreCase)) return "npm-native";
        return PathFolders().Contains(Path.GetDirectoryName(path), OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            ? "path" : "user-install";
    }

    private IEnumerable<string> PathFolders() =>
        (env.Get("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private IEnumerable<string> WellKnownFolders(string name)
    {
        var home = OperatingSystem.IsWindows() ? env.Get("USERPROFILE") ?? env.Get("HOME") : env.Get("HOME") ?? env.Get("USERPROFILE");
        if (string.IsNullOrEmpty(home)) yield break;
        yield return Path.Combine(home, ".local", "bin");
        yield return Path.Combine(home, $".{name}", "local");
        if (OperatingSystem.IsWindows())
        {
            if (name == "codex")
            {
                var arm = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture == System.Runtime.InteropServices.Architecture.Arm64;
                if (env.Get("APPDATA") is { Length: > 0 } roaming)
                    foreach (var dir in CodexFolders(Path.Combine(roaming, "npm"), arm)) yield return dir;
                foreach (var root in PathFolders().Where(Path.IsPathFullyQualified))
                    foreach (var dir in CodexFolders(root, arm)) yield return dir;
                yield return Path.Combine(home, ".codex", "bin");
            }
            if (env.Get("LOCALAPPDATA") is { Length: > 0 } local) yield return Path.Combine(local, "Programs", name);
        }
        else
        {
            yield return "/opt/homebrew/bin";
            yield return "/usr/local/bin";
        }
    }

    private static IEnumerable<string> Candidates(string dir, string name) =>
        OperatingSystem.IsWindows() ? [Path.Combine(dir, name + ".exe"), Path.Combine(dir, name + ".com")] : [Path.Combine(dir, name)];
}
