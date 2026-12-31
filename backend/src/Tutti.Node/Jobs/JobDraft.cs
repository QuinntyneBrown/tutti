namespace Tutti.Node.Jobs;

public sealed record ComputerTarget(Guid NodeId, string Name)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Capability => $"computer:{NodeId:N}";

    public bool Valid() => NodeId != Guid.Empty && !string.IsNullOrWhiteSpace(Name) && Name.Length <= 256;
}

public enum DependencyTrigger { Success, Failure, Either }

public enum JobPriority { Low, Normal, High }

/// <summary>What the agent's answer is (L2-065): text, the default, or one JSON value.</summary>
public enum OutputFormat { Text, Json }

/// <summary>The draft's <c>output</c>: the format the agent writes to <c>TUTTI_OUTPUT_FILE</c> (L2-065).</summary>
public sealed record JobOutputSpec
{
    public OutputFormat Format { get; init; } = OutputFormat.Text;

    /// <summary>A JSON Schema (draft 2020-12) the json output must match (L2-066).</summary>
    public System.Text.Json.JsonElement? Schema { get; init; }
}

/// <summary>A verification command configured on an owner workflow step (L2-339).</summary>
public sealed record JobCheck(string Name, string Command, int TimeoutSeconds)
{
    public const int MaxCount = 5;
    public const int MaxName = 100;
    public const int MaxCommand = 2000;
    public const int MinTimeoutSeconds = 5;
    public const int MaxTimeoutSeconds = 3600;
}

/// <summary>A git repository and ref for the job's workspace (L2-020, L2-029).</summary>
public sealed record JobRepository(string Url, string? Ref = null);

/// <summary>What the user asked for: the body of <c>JobCreated</c> (L2-020).</summary>
public sealed record JobDraft
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Evaluation { get; init; }
    public string Title { get; init; } = "";
    public string Prompt { get; init; } = "";
    public JobRepository? Repository { get; init; }
    public IReadOnlyList<string> RequiredCapabilities { get; init; } = [];
    public JobPriority Priority { get; init; } = JobPriority.Normal;
    public IReadOnlyList<Guid> DependsOn { get; init; } = [];
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Guid>? DependsOnWorkflows { get; init; }
    public DependencyTrigger? DependencyTrigger { get; init; }
    public string? DedupKey { get; init; }
    public int MaxAttempts { get; init; } = 3;
    public bool PushBranch { get; init; }

    // @remove-when tutti-peers drops nodes that reject unknown fields on JobDraft JSON.
    // Keep ordinary drafts byte-compatible with peers that reject unknown fields.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool LocalOnly { get; init; }

    /// <summary>Exclude the originating computer so any other eligible factory computer runs the job (L2-346).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ExternalOnly { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ComputerTarget? TargetComputer { get; init; }

    /// <summary>How long the agent may run, in seconds (60-14,400), when shorter than the profile's timeout (L2-064).</summary>
    public int? TimeLimitSeconds { get; init; }

    /// <summary>The output the agent writes, or none for text (L2-065).</summary>
    public JobOutputSpec? Output { get; init; }

    /// <summary>The earlier jobs whose published files the agent gets (L2-287). Only a workflow sets it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Guid>? InputsFrom { get; init; }

    /// <summary>Optional model tier slug (<c>frontier</c>, <c>deep-work</c>, <c>balanced</c>, <c>fast</c>) (L2-312).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ModelTier { get; init; }

    /// <summary>Fail with <c>review-modified</c> if the agent edits, commits or pushes code (L2-338).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ReviewOnly { get; init; }

    /// <summary>Owner-configured verification commands run after the agent exits 0 and before pushing (L2-339).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<JobCheck>? Checks { get; init; }
}
