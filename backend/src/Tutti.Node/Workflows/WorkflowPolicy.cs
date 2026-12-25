using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Tutti.Node.Workspaces;

namespace Tutti.Node.Workflows;

/// <summary>What a run may do by itself while nobody watches (L1-032). Everything is off unless the owner chose it.</summary>
public sealed partial record WorkflowPolicy(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Integrate = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ReleasePolicy? Release = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EmailPolicy? Email = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LimitPolicy? Limits = null)
{
    /// <summary>
    /// The policy of a nested run: its own, else what the outer run allows for reviewed lists. The outer run's emails
    /// and limits are for all of it.
    /// </summary>
    internal static WorkflowPolicy? ForNested(WorkflowPolicy? own, WorkflowPolicy? outer) =>
        (own ?? outer) is { } policy && policy with { Email = null, Limits = null } is var kept && kept != new WorkflowPolicy() ? kept : null;

    internal void Validate(WorkflowDefinition definition)
    {
        Limits?.Validate();
        if (Email is { Stalled: < 0 or > EmailPolicy.MaxStalled or (> 0 and < EmailPolicy.MinStalled) })
            throw new WorkflowException($"Enter {EmailPolicy.MinStalled} to {EmailPolicy.MaxStalled} minutes without progress.");
        if (Release is { Rounds: < 0 or > ReleasePolicy.MaxRounds })
            throw new WorkflowException($"Allow between 0 and {ReleasePolicy.MaxRounds} extra correction rounds.");
        if (Release?.Final == true && !Integrate)
            throw new WorkflowException("Turn on merging accepted changes to release the final verification automatically.");
        if (Integrate && !Lists(definition).Any())
            throw new WorkflowException("Merging accepted changes needs a job that creates a reviewed task list.");
        if (!Integrate) return;
        foreach (var card in Lists(definition))
        {
            if (card.Repository is null || !JobWorkspaces.IsGitHub(card.Repository.Url))
                throw new WorkflowException($"Choose a GitHub repository for job {card.Id} to merge accepted changes.");
            if (card.Repository.Ref is { } name && Revision().IsMatch(name))
                throw new WorkflowException($"Choose a branch instead of a revision for job {card.Id} to merge accepted changes.");
        }
    }

    private static IEnumerable<WorkflowCard> Lists(WorkflowDefinition definition) => definition.Cards.SelectMany(card =>
        card.Workflow is { Unattended: null } nested ? Lists(nested)
        : card.Generation is not null && IssueReview.Enabled(card.Prompt) ? [card] : []);

    [GeneratedRegex("^[0-9a-fA-F]{40}$")]
    private static partial Regex Revision();
}

/// <summary>What the owner gets an email about (L2-281). <see cref="Stalled"/> is in minutes without progress; 0 is off.</summary>
public sealed record EmailPolicy(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Finished = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Failed = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Review = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Stalled = 0)
{
    public const int MinStalled = 5, MaxStalled = 1440;

    [JsonIgnore] internal bool Any => Finished || Failed || Review || Stalled > 0;
}

/// <summary>The most that a run, its nested runs included, may use (L2-282). A limit that is left out doesn't exist.</summary>
public sealed record LimitPolicy(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? ElapsedHours = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? AgentHours = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Attempts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? UsageUsd = null)
{
    internal void Validate()
    {
        foreach (var limit in new[] { ElapsedHours, AgentHours, Attempts, UsageUsd })
            if (limit is <= 0 or > 1_000_000) throw new WorkflowException("Enter limits above 0 and up to 1,000,000, or leave them out.");
    }
}

/// <summary>What may start without the owner's approval (L2-277): the first task list, more rounds of corrections, and the final check.</summary>
public sealed record ReleasePolicy(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool First = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Rounds = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Final = false)
{
    public const int MaxRounds = 5;
}

/// <summary>Who let held work start: <c>owner</c> or <c>policy</c>. <see cref="What"/> is <c>first</c>, <c>round</c> or <c>final</c>.</summary>
public sealed record WorkflowRelease(string What, string By, DateTimeOffset At,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Task = null);

/// <summary>Why a task waits for the owner although others don't.</summary>
public static partial class HoldReasons
{
    public const string First = "first", Final = "final", Rounds = "rounds", Repeated = "repeated", Cancelled = "cancelled", Rejected = "rejected";

    /// <summary>Whether two rejections say substantially the same: most of the words of the shorter one are in the other.</summary>
    public static bool Same(string? before, string now)
    {
        HashSet<string> a = Words(before ?? ""), b = Words(now);
        var shared = a.Count(b.Contains);
        return shared > 0 && shared >= 0.7 * Math.Min(a.Count, b.Count) && shared >= 0.4 * a.Union(b).Count();
    }

    // Short words, numbers and revisions differ between tries without changing what is said.
    private static HashSet<string> Words(string text) => [.. Word().Matches(text.ToLowerInvariant()).Select(m => m.Value)];

    [GeneratedRegex(@"(?<![\w])\p{L}{4,}(?![\d])")]
    private static partial Regex Word();
}
