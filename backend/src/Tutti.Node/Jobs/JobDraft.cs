namespace Tutti.Node.Jobs;

/// <summary>The kinds of agent work a job can be (L2-020).</summary>
public enum JobKind { Spec, Design, Implement, Test, Review, Custom }

public enum JobPriority { Low, Normal, High }

/// <summary>A git repository and ref for the job's workspace (L2-020, L2-029).</summary>
public sealed record JobRepository(string Url, string? Ref);

/// <summary>What the user asked for: the body of <c>JobCreated</c> (L2-020).</summary>
public sealed record JobDraft
{
    public JobKind Kind { get; init; }
    public string Title { get; init; } = "";
    public string Prompt { get; init; } = "";
    public JobRepository? Repository { get; init; }
    public IReadOnlyList<string> RequiredCapabilities { get; init; } = [];
    public JobPriority Priority { get; init; } = JobPriority.Normal;
    public IReadOnlyList<Guid> DependsOn { get; init; } = [];
    public string? DedupKey { get; init; }
    public int MaxAttempts { get; init; } = 3;
    public bool PushBranch { get; init; }

    /// <summary>How long the agent may run, in seconds (60-14,400), when shorter than the profile's timeout (L2-064).</summary>
    public int? TimeLimitSeconds { get; init; }
}
