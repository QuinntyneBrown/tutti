using System.Text.Json;
using System.Text.Json.Serialization;
using Tutti.Node.Jobs;

namespace Tutti.Node.Workflows;

// Deliberately narrower than a job draft. The node owns IDs, dependencies and deduplication keys.
public sealed record WorkflowRequest(Guid Id, WorkflowDefinition Definition, WorkflowParameterValue[]? Values = null, Guid? TemplateId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid[]? DependsOn = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid[]? DependsOnWorkflows = null);
public sealed record WorkflowCard(int Id, int X, int Y, string Title, string Prompt, int[] After, string? Kind = null,
    JobRepository? Repository = null, bool PushBranch = false, WorkflowLoop? Loop = null, string? Generation = null,
    WorkflowParameter[]? Parameters = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? EmailWhenPaused = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowDefinition? Workflow = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? TemplateId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowParameterValue[]? WorkflowValues = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OnFailure = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowDecision? Decision = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[]? FilesFrom = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowAccess? Access = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ModelTier = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool ReviewOnly = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JobCheck[]? Checks = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TimeLimitSeconds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Evaluation = null)
{
    // @remove-when exported workflow JSON files without card.kind are no longer supported.
    // Only structural cards need a discriminator. Normalize old files on read.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Kind { get; init; } = Kind is "pause" or "workflow" ? Kind : null;

    // What follows a step that failed (L2-276). Without a choice, or with "stop", its branch ends.
    [JsonIgnore] public bool Continues => OnFailure == "continue";
    [JsonIgnore] public bool Repairs => OnFailure == "repair";
}

/// <summary>
/// What a step asks for by name (L2-288 to L2-290). Which computers have it is never part of a workflow.
/// <see cref="Workflow"/> is Tutti's own mark in a run: the saved workflow that it came from.
/// </summary>
public sealed record WorkflowAccess([property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Folders = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? SignIns = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? Workflow = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? ToolServers = null)
{
    public const int MaxNames = 4;

    internal IReadOnlyList<string> Capabilities(int card) => [.. Names(card, Folders, "folder", Settings.JobAccess.Folder),
        .. Names(card, SignIns, "sign-in", Settings.JobAccess.SignIn).Select(c => $"{c}:{(Workflow is { } from ? Settings.JobAccess.WorkflowKey(from) : Settings.JobAccess.Unsaved)}"),
        .. Names(card, ToolServers, "tool server", Settings.JobAccess.ToolServer)];

    private static IEnumerable<string> Names(int card, string[]? names, string kind, string prefix)
    {
        if (names is null) return [];
        if (prefix != Settings.JobAccess.Folder && names.Length > MaxNames) throw new WorkflowException($"Step {card} can use at most {MaxNames} {kind}s.");
        if (names.FirstOrDefault(n => !Settings.JobAccess.IsName(n)) is { } wrong) throw new WorkflowException($"Step {card}: check the {kind} name \"{wrong}\".");
        return names.Select(n => prefix + Settings.JobAccess.Key(n)).Distinct();
    }
}

public sealed record WorkflowStep(WorkflowCard Card, JobDraft? Draft);

public sealed record WorkflowLoop(string Interval, int Seconds, string Scope)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Interval) || Interval.Length > 160 || Seconds is < 60 or > 31_536_000)
            throw new WorkflowException("Enter a duration from 1 minute to 365 days.");
        if (Scope is not ("prompt" or "branch" or "workflow"))
            throw new WorkflowException("Choose which jobs to repeat.");
    }
}

public sealed record WorkflowDefinition(string Title, WorkflowCard[] Cards, WorkflowParameter[]? Parameters = null, string? RequiredAgent = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool LocalOnly = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowPolicy? Unattended = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ModelTier = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool ExternalOnly = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ComputerTarget? TargetComputer = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Evaluation = null)
{
    public const int MaxCards = 32;
    public const int MaxDepth = 4;
    public const int MaxTotalCards = 128;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict,
    };

    public WorkflowDefinition Effective(bool parentLocalOnly, string? parentRequiredAgent, WorkflowPolicy? parentPolicy = null, string? parentModelTier = null, bool parentExternalOnly = false, ComputerTarget? parentTarget = null) =>
        this with
        {
            LocalOnly = LocalOnly || parentLocalOnly,
            ExternalOnly = ExternalOnly || parentExternalOnly,
            TargetComputer = parentTarget ?? TargetComputer,
            RequiredAgent = parentRequiredAgent ?? RequiredAgent,
            Unattended = WorkflowPolicy.ForNested(Unattended, parentPolicy),
            ModelTier = ModelTier ?? parentModelTier,
        };

    /// <summary>Validate the entire graph before touching the ledger. The result is in dependency order.</summary>
    public IReadOnlyList<WorkflowStep> Plan()
    {
        var total = 0;
        return Plan(depth: 0, ref total);
    }

    internal IReadOnlyList<WorkflowStep> Plan(int depth, ref int total)
    {
        if (Evaluation?.Any(string.IsNullOrWhiteSpace) == true || Cards?.Any(c => c?.Evaluation?.Any(string.IsNullOrWhiteSpace) == true) == true)
            throw new WorkflowException("Supply non-empty evaluation criteria.");
        if (depth > MaxDepth) throw new WorkflowException($"Nest workflows at most {MaxDepth} levels deep.");
        if (TargetComputer is { } target && (!ExternalOnly || !target.Valid()))
            throw new WorkflowException("Choose an external computer with a name and ID.");
        if (LocalOnly && ExternalOnly) throw new WorkflowException("Choose either localOnly or externalOnly, not both.");
        if (RequiredAgent is not (null or "codex")) throw new WorkflowException("Choose Codex or any available agent.");
        if (ModelTier is not null && !Agents.ModelTiers.TryParse(ModelTier, out _))
            throw new WorkflowException($"Choose a model tier: {string.Join(", ", Agents.ModelTiers.Slugs)}.");
        if (string.IsNullOrWhiteSpace(Title) || Title.Length > JobDraftParser.MaxTitle)
            throw new WorkflowException("Enter a workflow title of up to 200 characters.");
        if (Cards is null || Cards.Length < 1 || Cards.Length > MaxCards + (Cards.LastOrDefault()?.Prompt == WorkflowEvaluation.Integration ? 1 : 0))
            throw new WorkflowException("Use between 1 and 32 cards.");
        total += Cards.Length - (Cards.LastOrDefault()?.Prompt == WorkflowEvaluation.Integration ? 1 : 0);
        if (total > MaxTotalCards)
            throw new WorkflowException($"Keep nested workflows within {MaxTotalCards} total steps.");
        if (Cards.Any(c => c is null || c.Id < 1) || Cards.DistinctBy(c => c.Id).Count() != Cards.Length)
            throw new WorkflowException("Each card needs its own positive ID.");

        if (depth > 0 && Cards.Any(c => c.Loop is not null))
            throw new WorkflowException("Remove loops from nested workflows.");
        if (Cards.Count(c => c.Loop is not null) > 1)
            throw new WorkflowException("Use one loop per workflow.");
        foreach (var card in Cards) card.Loop?.Validate();

        var byId = Cards.ToDictionary(c => c.Id);
        var plan = new List<WorkflowStep>();
        var seen = new HashSet<int>();
        var visiting = new HashSet<int>();
        var count = total;
        foreach (var card in Cards) Visit(card);
        total = count;
        Unattended?.Validate(this);
        return plan;

        void Visit(WorkflowCard card)
        {
            if (seen.Contains(card.Id)) return;
            if (!visiting.Add(card.Id)) throw new WorkflowException("The connections form a cycle.");
            if (card.X is < 0 or > 16000 || card.Y is < 0 or > 16000)
                throw new WorkflowException($"Move job {card.Id} inside the canvas.");
            if (card.After is null || card.After.Length >= Cards.Length || card.After.Distinct().Count() != card.After.Length)
                throw new WorkflowException($"Check the connections to job {card.Id}.");
            foreach (var id in card.After)
            {
                if (!byId.TryGetValue(id, out var previous)) throw new WorkflowException($"Job {id} is missing.");
                Visit(previous);
            }

            visiting.Remove(card.Id);
            seen.Add(card.Id);
            if (card.OnFailure is not (null or "stop" or "continue" or "repair") || card.Kind == "pause" && card.OnFailure is not null ||
                card.Kind == "workflow" && card.Repairs)
                throw new WorkflowException($"Choose what happens when step {card.Id} fails.");
            if (card.FilesFrom is { } from && (card.Kind == "pause" || from.Distinct().Count() != from.Length || from.Except(card.After).Any()))
                throw new WorkflowException($"Step {card.Id} can only get files from the steps it runs after.");
            if (card is { Access: not null, Kind: "pause" or "workflow" })
                throw new WorkflowException($"Only a job can use folders, sign-ins and tool servers. Change step {card.Id}.");
            if (card.Decision is not null && card.Kind != "pause") throw new WorkflowException("Only a pause can ask for a decision.");
            if (card.Kind == "workflow")
            {
                if (card.Loop is not null || card.Generation is not null || card.Repository is not null ||
                    card.PushBranch || card.ReviewOnly || card.Checks is not null || card.EmailWhenPaused is not null || card.ModelTier is not null || !string.IsNullOrEmpty(card.Prompt))
                    throw new WorkflowException($"Remove job settings from workflow {card.Id}.");
                if (string.IsNullOrWhiteSpace(card.Title) || card.Title.Length > JobDraftParser.MaxTitle)
                    throw new WorkflowException($"Enter a title for workflow {card.Id} (up to 200 characters).");
                if (card.Workflow is null)
                    throw new WorkflowException($"Choose a workflow for step {card.Id}.");
                if ((LocalOnly && card.Workflow.ExternalOnly) || (ExternalOnly && card.Workflow.LocalOnly))
                    throw new WorkflowException($"Step {card.Id} conflicts with this workflow's execution placement.");
                if (TargetComputer is { } parent && card.Workflow.TargetComputer is { } child && parent.NodeId != child.NodeId)
                    throw new WorkflowException("Nested workflows must use the selected computer.");
                card.Workflow.Effective(LocalOnly, RequiredAgent, parentModelTier: ModelTier, parentExternalOnly: ExternalOnly, parentTarget: TargetComputer).Plan(depth + 1, ref count);
                plan.Add(new(card, null));
                return;
            }
            if (card.Workflow is not null || card.TemplateId is not null || card.WorkflowValues is not null)
                throw new WorkflowException("Only a workflow step can embed a workflow.");
            if (card.Kind == "pause")
            {
                if (card.Loop is not null || card.Generation is not null || card.Repository is not null || card.PushBranch || card.ReviewOnly || card.Checks is not null || card.ModelTier is not null)
                    throw new WorkflowException($"Remove job settings from pause {card.Id}.");
                if (string.IsNullOrWhiteSpace(card.Prompt) || card.Prompt.Length > JobDraftParser.MaxPrompt)
                    throw new WorkflowException($"Enter instructions for pause {card.Id} (up to 65,536 characters).");
                if (string.IsNullOrWhiteSpace(card.Title) || card.Title.Length > JobDraftParser.MaxTitle)
                    throw new WorkflowException($"Enter a title for pause {card.Id} (up to 200 characters).");
                card.Decision?.Validate(card.Id, PauseDecisions.Before(this, card.Id).Where(id => byId[id].Kind is not ("pause" or "workflow")).ToHashSet());
                plan.Add(new(card, null));
                return;
            }
            if (card.EmailWhenPaused is not null)
                throw new WorkflowException("Only a pause can request an email.");
            var parsed = JobDraftParser.Parse(JsonSerializer.SerializeToElement(new
            {
                card.Prompt,
                card.Title,
                card.Repository,
                card.PushBranch,
                card.ReviewOnly,
            }, Json));
            if (!parsed.IsValid)
            {
                var error = parsed.Errors.First();
                throw new WorkflowException($"Job {card.Id} {error.Key} — {error.Value[0]}");
            }
            if (card.ReviewOnly && Unattended?.Integrate == true && card.Generation is not null && IssueReview.Enabled(card.Prompt))
                throw new WorkflowException($"Job {card.Id}: review only cannot be combined with merging.");
            if (card.Generation is not (null or "auto" or "review"))
                throw new WorkflowException($"Choose how job {card.Id} should queue tasks.");
            if (card.ModelTier is not null && !Agents.ModelTiers.TryParse(card.ModelTier, out _))
                throw new WorkflowException($"Job {card.Id} modelTier — Choose one of {string.Join(", ", Agents.ModelTiers.Slugs)}.");
            JobCheck[]? checks = null;
            if (card.Checks is { Length: > 0 } rawChecks)
            {
                if (card.Repository is null)
                    throw new WorkflowException($"Job {card.Id}: step checks require a repository.");
                if (rawChecks.Length > JobCheck.MaxCount)
                    throw new WorkflowException($"Job {card.Id}: use at most {JobCheck.MaxCount} checks.");
                checks = rawChecks.Select(c =>
                {
                    if (c is null || string.IsNullOrWhiteSpace(c.Name) || c.Name.Trim().Length > JobCheck.MaxName)
                        throw new WorkflowException($"Job {card.Id}: enter a check name up to {JobCheck.MaxName} characters.");
                    if (string.IsNullOrWhiteSpace(c.Command) || c.Command.Length > JobCheck.MaxCommand)
                        throw new WorkflowException($"Job {card.Id}: enter a check command up to {JobCheck.MaxCommand} characters.");
                    if (c.TimeoutSeconds is < JobCheck.MinTimeoutSeconds or > JobCheck.MaxTimeoutSeconds)
                        throw new WorkflowException($"Job {card.Id}: check timeout must be {JobCheck.MinTimeoutSeconds} to {JobCheck.MaxTimeoutSeconds} seconds.");
                    return new JobCheck(c.Name.Trim(), c.Command, c.TimeoutSeconds);
                }).ToArray();
            }
            if (card.TimeLimitSeconds is { } limit && limit is < JobDraftParser.MinTimeLimitSeconds or > JobDraftParser.MaxTimeLimitSeconds)
                throw new WorkflowException($"Job {card.Id}: time limit must be {JobDraftParser.MinTimeLimitSeconds} to {JobDraftParser.MaxTimeLimitSeconds:N0} seconds.");
            var draft = parsed.Draft! with { LocalOnly = LocalOnly, ExternalOnly = ExternalOnly, ModelTier = card.ModelTier ?? ModelTier, Evaluation = card.Evaluation, Checks = checks, TimeLimitSeconds = card.TimeLimitSeconds };
            if (RequiredAgent is not null) draft = draft with { RequiredCapabilities = ["agent:" + RequiredAgent] };
            if (TargetComputer is { } computer)
                draft = draft with { TargetComputer = computer, RequiredCapabilities = [.. draft.RequiredCapabilities, computer.Capability] };
            if (card.Generation is not null && IssueReview.Enabled(draft.Prompt))
                IssueReview.Validate(draft);
            var policy = GitHubCheckpoints.Prefix(draft.Prompt);
            var publish = policy is not null;
            if (policy?.StartsWith("@github-checkpoints\n@five-minute-limit\n", StringComparison.Ordinal) == true)
                draft = draft with { TimeLimitSeconds = 300, MaxAttempts = 1 };
            if (publish)
                draft = draft with { RequiredCapabilities = [.. draft.RequiredCapabilities, Scheduling.Eligibility.Git, Scheduling.Eligibility.Publish] };
            if (card.Access is not null)
                draft = draft with { RequiredCapabilities = [.. draft.RequiredCapabilities, .. card.Access.Capabilities(card.Id)] };
            var output = card.Generation is not null ? WorkflowTasks.OutputFor(draft.Prompt) :
                publish ? GitHubCheckpoints.Evidence : null;
            plan.Add(new(card, draft with { Output = output }));
        }
    }
}

public sealed class WorkflowException(string message, bool conflict = false, string? code = null) : Exception(message)
{
    public bool Conflict => conflict;
    public string? Code => code;
}
