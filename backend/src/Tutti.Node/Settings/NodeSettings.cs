using System.Text.Json;
using System.Text.RegularExpressions;
using Tutti.Node.Agents;
using Tutti.Node.Jobs;
using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Node.Settings;

/// <summary>An owner's overrides for one agent profile (L2-040); null keeps the profile's own value.</summary>
public sealed record AgentSettings(string Name, string? DefaultModel = null, int? TimeoutSeconds = null)
{
    /// <summary>Minutes without activity before a run is stopped and tried again (L2-273); 0 is off.</summary>
    public int StallMinutes { get; init; } = DefaultStallMinutes;
    /// <summary>The same while a command or tool runs, such as a build or a test run.</summary>
    public int ToolStallMinutes { get; init; } = DefaultToolStallMinutes;
    /// <summary>Effective model name per tier for this provider (L2-311).</summary>
    public IReadOnlyDictionary<ModelTier, string> Tiers { get; init; } = ModelTiers.Empty;
    public const int DefaultStallMinutes = 15;
    public const int DefaultToolStallMinutes = 60;
    public const int MaxStallMinutes = 1440;
}

/// <summary>What the owner controls on this computer (L2-024, L2-040).</summary>
public sealed record NodeSettings(
    string Name,
    bool Accepting,
    int Slots,
    IReadOnlyList<string> Labels,
    IReadOnlyList<AgentSettings> Agents,
    DateTimeOffset? ConsentedAt = null,
    int RetentionDays = NodeSettings.DefaultRetentionDays)
{
    /// <summary>Whether idle sleep is held while work remains, and on battery only above this charge (L2-280).</summary>
    public bool StayAwake { get; init; } = true;
    public int StayAwakeAbove { get; init; } = DefaultStayAwakeAbove;
    public const int DefaultStayAwakeAbove = 30;
    public const int MinStayAwakeAbove = 5;
    public const int MaxStayAwakeAbove = 100;

    /// <summary>How long finished jobs keep their full history before compaction (L2-019).</summary>
    public const int DefaultRetentionDays = 30;
    public const int MinRetentionDays = 1;
    public const int MaxRetentionDays = 365;
    public const int MinSlots = 1;
    public const int MaxSlots = 8;
    public const int MaxName = 64;
    public const int MaxLabels = 16;
    public const int MaxModel = 128;


    public AgentSettings? AgentOf(string name) => Agents.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Settings under <c>Tutti:Worker</c>: the slot count a new node starts with.</summary>
public sealed class WorkerOptions
{
    public const string Section = "Tutti:Worker";

    public int Slots { get; set; } = 1;
}

/// <summary>
/// Strict validation of <c>PUT /api/node/settings</c> (L2-024 AC4, L2-040): every field is optional and
/// replaces the current value; every invalid field is listed, keyed by JSON path; unknown properties are errors.
/// </summary>
public static partial class NodeSettingsParser
{
    /// <summary>A label becomes the capability <c>label:&lt;label&gt;</c>, so it keeps to the capability pattern.</summary>
    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{0,57}$")]
    public static partial Regex LabelPattern();

    private static readonly HashSet<string> Known = ["name", "accepting", "slots", "labels", "agents", "agentPriority", "retentionDays", "stayAwake", "stayAwakeAbove"];

    public static (NodeSettings? Settings, Dictionary<string, string[]> Errors) Parse(JsonElement root, NodeSettings current, IReadOnlyList<string> agentNames)
    {
        var errors = new Dictionary<string, string[]>();
        void Error(string field, string message) => errors[field] = [.. errors.GetValueOrDefault(field, []), message];

        if (root.ValueKind != JsonValueKind.Object) return (null, new() { [""] = ["The body must be a JSON object."] });
        foreach (var p in root.EnumerateObject())
            if (!Known.Contains(p.Name)) Error(p.Name, "Unknown property.");

        var name = current.Name;
        if (Present(root, "name", out var n))
        {
            var text = n.ValueKind == JsonValueKind.String ? n.GetString()!.Trim() : null;
            if (string.IsNullOrEmpty(text) || text.Length > NodeSettings.MaxName) Error("name", $"Must be 1 to {NodeSettings.MaxName} characters.");
            else name = text;
        }

        var accepting = current.Accepting;
        if (Present(root, "accepting", out var a))
        {
            if (a.ValueKind is JsonValueKind.True or JsonValueKind.False) accepting = a.GetBoolean();
            else Error("accepting", "Must be true or false.");
        }

        var slots = current.Slots;
        if (Present(root, "slots", out var s))
        {
            if (s.ValueKind != JsonValueKind.Number || !s.TryGetInt32(out var value) || value is < NodeSettings.MinSlots or > NodeSettings.MaxSlots)
                Error("slots", $"Must be a whole number from {NodeSettings.MinSlots} to {NodeSettings.MaxSlots}.");
            else slots = value;
        }

        var retention = current.RetentionDays;
        if (Present(root, "retentionDays", out var r))
        {
            if (r.ValueKind != JsonValueKind.Number || !r.TryGetInt32(out var value) || value is < NodeSettings.MinRetentionDays or > NodeSettings.MaxRetentionDays)
                Error("retentionDays", $"Must be a whole number from {NodeSettings.MinRetentionDays} to {NodeSettings.MaxRetentionDays}.");
            else retention = value;
        }

        var (stayAwake, stayAwakeAbove) = (current.StayAwake, current.StayAwakeAbove);
        if (Present(root, "stayAwake", out var awake))
        {
            if (awake.ValueKind is JsonValueKind.True or JsonValueKind.False) stayAwake = awake.GetBoolean();
            else Error("stayAwake", "Must be true or false.");
        }
        if (Present(root, "stayAwakeAbove", out var above))
        {
            if (above.ValueKind != JsonValueKind.Number || !above.TryGetInt32(out stayAwakeAbove)
                || stayAwakeAbove is < NodeSettings.MinStayAwakeAbove or > NodeSettings.MaxStayAwakeAbove)
                Error("stayAwakeAbove", $"Must be a whole number from {NodeSettings.MinStayAwakeAbove} to {NodeSettings.MaxStayAwakeAbove}.");
        }


        var labels = current.Labels;
        if (Present(root, "labels", out var l))
        {
            var parsed = Items(l, "labels", NodeSettings.MaxLabels, Error, (e, field) =>
            {
                if (e.ValueKind == JsonValueKind.String && LabelPattern().IsMatch(e.GetString()!)) return e.GetString();
                Error(field, "Use lower-case letters, digits and . _ - (at most 58 characters).");
                return null;
            });
            if (parsed is not null) labels = parsed.Select(x => x!).Distinct().ToList();
        }

        var priority = current.Agents.Select(a => a.Name).ToList();
        if (Present(root, "agentPriority", out var order))
        {
            if (order.ValueKind != JsonValueKind.Array || order.GetArrayLength() != agentNames.Count
                || order.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.String)
                || !agentNames.ToHashSet().SetEquals(order.EnumerateArray().Select(e => e.GetString()!)))
                Error("agentPriority", "List each configured agent exactly once.");
            else
                priority = order.EnumerateArray().Select(e => e.GetString()!).ToList();
        }

        var agents = current.Agents.ToDictionary(a => a.Name);
        if (Present(root, "agents", out var ag))
        {
            var parsed = Items(ag, "agents", agentNames.Count + 8, Error, (e, field) => ParseAgent(e, field, current, agentNames, Error));
            if (parsed is not null)
                foreach (var agent in parsed)
                    agents[agent!.Name] = agent;
        }

        if (errors.Count > 0) return (null, errors);
        return (new NodeSettings(name, accepting, slots, labels, priority.Select(n => agents[n]).ToList(), current.ConsentedAt, retention)
        {
            StayAwake = stayAwake, StayAwakeAbove = stayAwakeAbove,
        }, errors);
    }

    private static AgentSettings? ParseAgent(JsonElement e, string field, NodeSettings current, IReadOnlyList<string> agentNames, Action<string, string> error)
    {
        if (e.ValueKind != JsonValueKind.Object) { error(field, "Must be an object with name, defaultModel and timeoutSeconds."); return null; }
        var ok = true;
        foreach (var p in e.EnumerateObject())
            if (p.Name is not ("name" or "defaultModel" or "timeoutSeconds" or "stallMinutes" or "toolStallMinutes" or "tiers")) { error($"{field}.{p.Name}", "Unknown property."); ok = false; }

        string? name = null;
        if (e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
            name = agentNames.FirstOrDefault(x => x.Equals(n.GetString(), StringComparison.OrdinalIgnoreCase));
        if (name is null) { error($"{field}.name", "Unknown agent profile."); ok = false; }

        string? model = null;
        if (Present(e, "defaultModel", out var m))
        {
            var text = m.ValueKind == JsonValueKind.String ? m.GetString()!.Trim() : null;
            if (text is null || text.Length > NodeSettings.MaxModel) { error($"{field}.defaultModel", $"Must be text of at most {NodeSettings.MaxModel} characters."); ok = false; }
            else model = text.Length == 0 ? null : text;
        }

        int? timeout = null;
        if (Present(e, "timeoutSeconds", out var t))
        {
            if (t.ValueKind != JsonValueKind.Number || !t.TryGetInt32(out var value) || value is < AgentProfile.MinTimeoutSeconds or > AgentProfile.MaxTimeoutSeconds)
            {
                error($"{field}.timeoutSeconds", $"Must be a whole number of seconds from {AgentProfile.MinTimeoutSeconds} to {AgentProfile.MaxTimeoutSeconds:N0}.");
                ok = false;
            }
            else timeout = value;
        }
        int Minutes(string key, int kept, int least)
        {
            if (!Present(e, key, out var m)) return kept;
            if (m.ValueKind == JsonValueKind.Number && m.TryGetInt32(out var value) && value >= least && value <= AgentSettings.MaxStallMinutes) return value;
            error($"{field}.{key}", $"Must be a whole number of minutes from {least} to {AgentSettings.MaxStallMinutes:N0}.");
            ok = false;
            return kept;
        }
        var kept = (name is null ? null : current.AgentOf(name)) ?? new AgentSettings("");
        var stall = Minutes("stallMinutes", kept.StallMinutes, 0);
        var tool = Minutes("toolStallMinutes", kept.ToolStallMinutes, 1);

        var tiers = new Dictionary<ModelTier, string>(kept.Tiers);
        if (Present(e, "tiers", out var tiersEl))
        {
            if (tiersEl.ValueKind != JsonValueKind.Object)
            {
                error($"{field}.tiers", "Must be an object mapping model tiers to model names.");
                ok = false;
            }
            else
            {
                foreach (var p in tiersEl.EnumerateObject())
                {
                    if (!ModelTiers.TryParse(p.Name, out var tier))
                    {
                        error($"{field}.tiers.{p.Name}", "Unknown model tier.");
                        ok = false;
                        continue;
                    }
                    if (p.Value.ValueKind == JsonValueKind.Null) { tiers.Remove(tier); continue; }
                    if (p.Value.ValueKind != JsonValueKind.String)
                    {
                        error($"{field}.tiers.{p.Name}", $"Must be text of at most {NodeSettings.MaxModel} characters.");
                        ok = false;
                        continue;
                    }
                    var text = p.Value.GetString()!.Trim();
                    if (text.Length > NodeSettings.MaxModel)
                    {
                        error($"{field}.tiers.{p.Name}", $"Must be text of at most {NodeSettings.MaxModel} characters.");
                        ok = false;
                    }
                    else if (text.Length == 0) tiers.Remove(tier);
                    else tiers[tier] = text;
                }
            }
        }
        return ok ? new AgentSettings(name!, model, timeout) { StallMinutes = stall, ToolStallMinutes = tool, Tiers = tiers } : null;
    }

    private static bool Present(JsonElement obj, string name, out JsonElement value) =>
        obj.TryGetProperty(name, out value) && value.ValueKind != JsonValueKind.Null;

    private static List<T?>? Items<T>(JsonElement array, string name, int max, Action<string, string> error, Func<JsonElement, string, T?> item)
    {
        if (array.ValueKind != JsonValueKind.Array) { error(name, "Must be a list."); return null; }
        if (array.GetArrayLength() > max) { error(name, $"Must have at most {max} items."); return null; }
        var items = new List<T?>();
        var ok = true;
        var i = 0;
        foreach (var e in array.EnumerateArray())
        {
            var value = item(e, $"{name}[{i++}]");
            if (value is null) ok = false;
            items.Add(value);
        }
        return ok ? items : null;
    }
}

/// <summary>
/// This node's settings (L2-024, L2-040), kept in the node database; the name is the node identity's name.
/// A node starts with <c>Tutti:Worker:Slots</c> slots (default 1), no labels and no agent overrides.
/// Until the owner chooses, accepting is on only while the node is on its own, running its own jobs (L2-010 AC3):
/// a member of a factory takes no work until the owner turns accepting on (L2-049 AC1). The first time they
/// do, the time of their consent is recorded.
/// </summary>
public sealed class NodeSettingsStore(
    NodeDatabase database,
    CurrentNode current,
    Factory.CurrentFactory factory,
    AgentRegistry agents,
    IConfiguration configuration,
    IRealtimeNotifier realtime,
    TimeProvider time)
{
    private static readonly JsonSerializerOptions Json = Ledger.LedgerJson.Options;
    private readonly Lock _gate = new();
    private Stored? _stored;

    /// <summary>Raised after the settings change.</summary>
    public event Action<NodeSettings>? Changed;

    public NodeSettings Current
    {
        get
        {
            var stored = Load();
            var names = agents.Profiles.Select(p => p.Name).ToList();
            // Ignore removed profiles and append new ones in default order.
            var priority = stored.AgentPriority?.Intersect(names).Union(names) ?? names;
            return new NodeSettings(current.Identity?.Name ?? Environment.MachineName, stored.Accepting ?? factory.Membership is null,
                stored.Slots, stored.Labels,
                priority.Select(name => EffectiveAgent(name, stored.Agents.FirstOrDefault(a => a.Name == name))).ToList(),
                stored.ConsentedAt, stored.RetentionDays ?? NodeSettings.DefaultRetentionDays)
            {
                StayAwake = stored.StayAwake ?? true,
                StayAwakeAbove = stored.StayAwakeAbove ?? NodeSettings.DefaultStayAwakeAbove,
            };
        }
    }

    private AgentSettings EffectiveAgent(string name, StoredAgent? saved)
    {
        var profile = agents.Find(name);
        var configured = profile?.Timeout is { } t ? (int)Math.Round(t.TotalSeconds) : (int?)null;
        var timeout = saved?.TimeoutSeconds ?? (saved?.TimeoutOff == true ? null : configured);
        var tiers = ModelTiers.Merge(profile?.ModelTiers ?? ModelTiers.Empty, saved?.Tiers);
        return new AgentSettings(name, saved?.DefaultModel, timeout)
        {
            StallMinutes = saved?.StallMinutes ?? AgentSettings.DefaultStallMinutes,
            ToolStallMinutes = saved?.ToolStallMinutes ?? AgentSettings.DefaultToolStallMinutes,
            Tiers = tiers,
        };
    }

    /// <summary>The profile with the owner's default model, model tiers, and effective timeout applied (L2-040, L2-263, L2-311).</summary>
    public AgentProfile Apply(AgentProfile profile) =>
        Current.AgentOf(profile.Name) is { } o
            ? profile with
            {
                DefaultModel = o.DefaultModel ?? profile.DefaultModel,
                ModelTiers = o.Tiers,
                Timeout = o.TimeoutSeconds is { } t ? TimeSpan.FromSeconds(t) : null,
            }
            : profile;

    /// <summary>
    /// Saves the settings, renames the node when the name changed, and tells the UI and the worker.
    /// <paramref name="acceptingChosen"/> is false when the owner did not set accepting, so the default stays in force.
    /// </summary>
    public NodeSettings Save(NodeSettings settings, bool acceptingChosen = true)
    {
        lock (_gate)
        {
            var before = Load();
            var accepting = acceptingChosen ? settings.Accepting : before.Accepting;
            var consentedAt = before.ConsentedAt ?? (accepting == true ? time.GetUtcNow() : null);
            var storedAgents = settings.Agents
                .Select(a =>
                {
                    var profile = agents.Find(a.Name);
                    var configured = profile?.Timeout is { } t ? (int)Math.Round(t.TotalSeconds) : (int?)null;
                    var timeoutOff = a.TimeoutSeconds is null && configured is not null;
                    var timeout = a.TimeoutSeconds is { } s && (s != configured || before.Agents.Any(b => b.Name == a.Name && (b.TimeoutSeconds is not null || b.TimeoutOff)))
                        ? s : (int?)null;
                    var baselineTiers = profile?.ModelTiers ?? ModelTiers.Empty;
                    var tierDiff = new Dictionary<string, string?>();
                    foreach (var tier in ModelTiers.All)
                    {
                        var effective = a.Tiers.GetValueOrDefault(tier);
                        var baseline = baselineTiers.GetValueOrDefault(tier);
                        if (!string.Equals(effective, baseline, StringComparison.Ordinal))
                            tierDiff[ModelTiers.Slug(tier)] = effective ?? "";
                    }
                    return new StoredAgent(a.Name, a.DefaultModel, timeout, timeoutOff,
                        a.StallMinutes == AgentSettings.DefaultStallMinutes ? null : a.StallMinutes,
                        a.ToolStallMinutes == AgentSettings.DefaultToolStallMinutes ? null : a.ToolStallMinutes,
                        tierDiff.Count > 0 ? tierDiff : null);
                })
                .Where(a => a.DefaultModel is not null || a.TimeoutSeconds is not null || a.TimeoutOff || a.StallMinutes is not null || a.ToolStallMinutes is not null || a.Tiers is { Count: > 0 })
                .ToList();
            var stored = new Stored(accepting, settings.Slots, settings.Labels,
                storedAgents, consentedAt,
                settings.RetentionDays == NodeSettings.DefaultRetentionDays ? null : settings.RetentionDays,
                settings.Agents.Select(a => a.Name).ToList(), settings.StayAwake ? null : false,
                settings.StayAwakeAbove == NodeSettings.DefaultStayAwakeAbove ? null : settings.StayAwakeAbove);
            using var connection = database.Open();
            using var tx = connection.BeginTransaction();
            using (var write = connection.CreateCommand())
            {
                write.Transaction = tx;
                write.CommandText = "INSERT INTO node_settings (singleton, body) VALUES (1, $body) ON CONFLICT (singleton) DO UPDATE SET body = excluded.body;";
                write.Parameters.AddWithValue("$body", JsonSerializer.Serialize(stored, Json));
                write.ExecuteNonQuery();
            }
            if (current.Identity is { } identity && identity.Name != settings.Name)
            {
                using var rename = connection.CreateCommand();
                rename.Transaction = tx;
                rename.CommandText = "UPDATE node_identity SET name = $name WHERE singleton = 1;";
                rename.Parameters.AddWithValue("$name", settings.Name);
                rename.ExecuteNonQuery();
            }
            tx.Commit();
            _stored = stored;
            if (current.Identity is { } id && id.Name != settings.Name) current.Identity = id with { Name = settings.Name };
        }
        var saved = Current;
        realtime.Publish(["node"]);
        Changed?.Invoke(saved);
        return saved;
    }

    private Stored Load()
    {
        lock (_gate)
        {
            if (_stored is not null) return _stored;
            var defaults = new Stored(null, Math.Clamp(configuration.GetSection(WorkerOptions.Section).Get<WorkerOptions>()?.Slots ?? 1, NodeSettings.MinSlots, NodeSettings.MaxSlots),
                [], [], null);
            if (current.Identity is null) return defaults; // storage is not ready (or unavailable): defaults, not cached
            using var connection = database.Open();
            var body = NodeDatabase.Scalar(connection, "SELECT body FROM node_settings WHERE singleton = 1;") as string;
            _stored = body is null ? defaults : JsonSerializer.Deserialize<Stored>(body, Json) ?? defaults;
            return _stored;
        }
    }

    private sealed record StoredAgent(string Name, string? DefaultModel = null, int? TimeoutSeconds = null, bool TimeoutOff = false,
        int? StallMinutes = null, int? ToolStallMinutes = null, IReadOnlyDictionary<string, string?>? Tiers = null);

    /// <summary>What is saved. <see cref="Accepting"/> is null until the owner chooses.</summary>
    private sealed record Stored(bool? Accepting, int Slots, IReadOnlyList<string> Labels,
        IReadOnlyList<StoredAgent> Agents, DateTimeOffset? ConsentedAt = null, int? RetentionDays = null,
        IReadOnlyList<string>? AgentPriority = null, bool? StayAwake = null, int? StayAwakeAbove = null);
}

/// <summary>
/// The capabilities this node advertises (L2-022): <c>os:windows|macos|linux</c>, <c>agent:&lt;profile&gt;</c> for each
/// installed agent, <c>tool:git</c>, <c>tool:dotnet</c> and <c>tool:node</c> when found on <c>PATH</c>, and
/// <c>label:&lt;label&gt;</c> for each label the owner added.
/// </summary>
public sealed class NodeCapabilities(AgentRegistry agents, NodeSettingsStore settings, IProcessEnvironment env, CurrentNode node, JobFolders folders, SignIns signIns, ToolServers toolServers)
{
    public static readonly string[] Tools = ["git", "dotnet", "node"];

    public static string OperatingSystemCapability =>
        OperatingSystem.IsWindows() ? "os:windows" : OperatingSystem.IsMacOS() ? "os:macos" : "os:linux";

    public IReadOnlyList<string> All =>
    [
        OperatingSystemCapability,
        Worker.JobInputs.Capability,
        .. agents.Capabilities,
        .. TierCapabilities(),
        .. agents.Profiles.Any(p => p.SupportsPublication && agents.StatusOf(p.Name)?.Installed == true) && OnPath("git")
            ? new[] { Scheduling.Eligibility.Publish } : Array.Empty<string>(),
        .. agents.StatusOf("codex") is { Installed: true } && CodexInput.Supported(agents.Find("codex"))
            ? new[] { CodexInput.Capability } : Array.Empty<string>(),
        .. node.Identity is { } self ? new[] { $"verify:{self.NodeId:N}", $"computer:{self.NodeId:N}" } : Array.Empty<string>(),
        .. Tools.Where(OnPath).Select(t => $"tool:{t}"),
        .. settings.Current.Labels.Select(l => $"label:{l}"),
        .. folders.All.Select(f => JobAccess.Folder + f.Key),
        .. signIns.Capabilities,
        // Also while the agent is at its limit, so that a waiting job gives that as the reason.
        .. agents.Profiles.Any(p => p.SupportsToolServers && agents.StatusOf(p.Name) is { } s && (s.Installed || s.Reason is "usage-limit" or "signed-out"))
            ? toolServers.Capabilities : [],
    ];

    private IEnumerable<string> TierCapabilities()
    {
        var installed = settings.Current.Agents
            .Where(a => agents.StatusOf(a.Name)?.Installed == true)
            .ToList();
        var any = new HashSet<ModelTier>();
        var perAgent = new List<string>();
        foreach (var agent in installed)
        {
            foreach (var tier in ModelTiers.All)
            {
                if (!agent.Tiers.ContainsKey(tier)) continue;
                any.Add(tier);
                perAgent.Add($"agent:{agent.Name}:tier:{ModelTiers.Slug(tier)}");
            }
        }
        foreach (var tier in ModelTiers.All)
            if (any.Contains(tier)) yield return $"tier:{ModelTiers.Slug(tier)}";
        foreach (var cap in perAgent) yield return cap;
    }

    private bool OnPath(string tool)
    {
        var names = OperatingSystem.IsWindows() ? new[] { tool + ".exe", tool + ".cmd" } : [tool];
        return (env.Get("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(dir => names.Any(n => File.Exists(Path.Combine(dir, n))));
    }
}
