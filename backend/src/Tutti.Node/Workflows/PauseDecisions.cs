using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Tutti.Node.Jobs;
using Tutti.Node.Ledger;
using Tutti.Node.Storage;

namespace Tutti.Node.Workflows;

/// <summary>What a pause asks the owner, besides to continue (L2-286). Without <see cref="BackTo"/>, declining stops the branch.</summary>
public sealed record WorkflowDecision(bool Approval = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? BackTo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Rounds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowQuestion[]? Questions = null)
{
    public const int MaxQuestions = 10, MaxRounds = 10, MaxOptions = 20;

    /// <param name="before">The jobs that come before the pause.</param>
    public void Validate(int cardId, IReadOnlySet<int> before)
    {
        if (!Approval && Questions is not { Length: > 0 }) throw new WorkflowException($"Pause {cardId}: ask for approval or add a question.");
        if (!Approval && (BackTo ?? Rounds) is not null) throw new WorkflowException($"Pause {cardId}: only an approval can be declined.");
        if (BackTo is null != Rounds is null || BackTo is { } back && !before.Contains(back))
            throw new WorkflowException($"Pause {cardId}: choose a job before the pause to send the work back to.");
        if (Rounds is < 1 or > MaxRounds) throw new WorkflowException($"Pause {cardId}: use 1 to {MaxRounds} rounds.");
        if (Questions?.Length > MaxQuestions) throw new WorkflowException($"Pause {cardId}: ask at most {MaxQuestions} questions.");
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var question in Questions ?? [])
        {
            if (question?.Name is null || !WorkflowQuestion.NamePattern.IsMatch(question.Name))
                throw new WorkflowException($"Pause {cardId}: check the name of each question. Start with a letter or underscore.");
            if (!names.Add(question.Name)) throw new WorkflowException($"Pause {cardId}: the name {question.Name} is used twice.");
            question.Validate(cardId);
        }
    }
}

/// <summary>One question; <see cref="Type"/> is <c>text</c>, <c>choice</c>, <c>choices</c> or <c>files</c>.</summary>
public sealed partial record WorkflowQuestion(string Name, string Text, string Type,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Options = null, bool Required = true)
{
    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_-]{0,63}\z")]
    internal static partial Regex NamePattern { get; }

    internal void Validate(int cardId)
    {
        if (string.IsNullOrWhiteSpace(Text) || Text.Length > 500) throw new WorkflowException($"Pause {cardId}: enter a question of up to 500 characters.");
        if (Type is not ("text" or "choice" or "choices" or "files")) throw new WorkflowException($"Pause {cardId}: choose how {Name} is answered.");
        if (Type is "text" or "files" ? Options is not null : Options is not { Length: >= 2 and <= WorkflowDecision.MaxOptions } ||
            Options.Any(o => string.IsNullOrWhiteSpace(o) || o.Length > 200) || Options.Distinct().Count() != Options.Length)
            throw new WorkflowException($"Pause {cardId}: give {Name} 2 to {WorkflowDecision.MaxOptions} different options.");
    }
}

/// <summary>What was decided in one round: <c>approved</c>, <c>answered</c>, <c>sent-back</c> or <c>declined</c>.</summary>
public sealed record PauseDecision(string Decision, DateTimeOffset At,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonObject? Answers = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null)
{
    public const string Approved = "approved", Answered = "answered", SentBack = "sent-back", Declined = "declined";
}

/// <summary>The owner's decision on one round of a pause.</summary>
public sealed record DecisionRequest(int Round, bool Approve, JsonObject? Answers = null, string? Reason = null);

public sealed record DecisionDraft(JsonObject? Answers = null, string? Reason = null);

public sealed record DecisionFile(Guid JobId, int CardId, string Title, IReadOnlyList<ArtifactInfo> Files);

public sealed record DecisionForm(string Status, int Round, IReadOnlyList<DecisionFile> Files, DecisionDraft? Draft);

/// <summary>A decision was not accepted; <see cref="Errors"/> is by the question's name, or <c>reason</c>.</summary>
public sealed class DecisionException(IReadOnlyDictionary<string, string> errors) : Exception("Check your answers")
{
    public IReadOnlyDictionary<string, string> Errors { get; } = errors;
}

/// <summary>Reads and checks what the owner decides at a pause (L2-286). <see cref="WorkflowService"/> carries it out.</summary>
public sealed class PauseDecisions(NodeDatabase database, WorkflowStore store, LedgerStore jobs)
{
    private const int MaxText = 4000, MaxAnswers = 20_000, MaxReason = 2000;

    /// <summary>An answer is one line, and readable to the agent. It is never put in a page.</summary>
    internal static readonly JsonSerializerOptions Line = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public DecisionForm? Form(Guid runId, int cardId)
    {
        if (store.Get(runId) is not { } run || run.Pauses?.SingleOrDefault(p => p.CardId == cardId) is not { } pause) return null;
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT draft FROM workflow_pauses WHERE run_id = $run AND card_id = $card;";
        cmd.Parameters.AddWithValue("$run", runId.ToString());
        cmd.Parameters.AddWithValue("$card", cardId);
        var draft = cmd.ExecuteScalar() is string json ? JsonSerializer.Deserialize<DecisionDraft>(json, WorkflowDefinition.Json) : null;
        return new(pause.Status, pause.Decisions?.Length ?? 0, Files(run, cardId), draft);
    }

    /// <summary>Keeps what the owner has entered so far. False when the pause does not wait.</summary>
    public bool Keep(Guid runId, int cardId, DecisionDraft draft)
    {
        if (draft.Reason?.Length > MaxReason || draft.Answers?.ToJsonString(Line).Length > MaxAnswers * 2)
            throw new WorkflowException("The answers are too long to keep.");
        using var connection = database.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE workflow_pauses SET draft = $draft WHERE run_id = $run AND card_id = $card AND status = 'Paused';";
        cmd.Parameters.AddWithValue("$draft", JsonSerializer.Serialize(draft, WorkflowDefinition.Json));
        cmd.Parameters.AddWithValue("$run", runId.ToString());
        cmd.Parameters.AddWithValue("$card", cardId);
        return cmd.ExecuteNonQuery() == 1;
    }

    /// <summary>The files published by the steps before the pause, those before a nested run included.</summary>
    private IReadOnlyList<DecisionFile> Files(WorkflowRun run, int cardId)
    {
        var before = Before(run.Definition, cardId);
        return [.. (run.Inherited?.After ?? []).Select(id => (JobId: id, CardId: 0))
            .Concat(WorkflowStore.Members(run, store.Get).Where(m => before.Contains(m.CardId)).Select(m => (m.JobId, m.CardId)))
            .Select(m => jobs.GetJob(m.JobId) is { } job && ArtifactStore.List(job) is { Count: > 0 } files ? new DecisionFile(m.JobId, m.CardId, job.Draft.Title, files) : null)
            .OfType<DecisionFile>()];
    }

    /// <summary>Every step that comes before this one.</summary>
    internal static HashSet<int> Before(WorkflowDefinition definition, int cardId)
    {
        var cards = definition.Cards.ToDictionary(c => c.Id);
        var found = new HashSet<int>();
        void Visit(int id)
        {
            foreach (var previous in cards[id].After) if (found.Add(previous)) Visit(previous);
        }
        Visit(cardId);
        return found;
    }

    /// <summary>Checks the request and gives the decision it makes.</summary>
    internal PauseDecision Check(WorkflowRun run, WorkflowCard card, DecisionRequest request, DateTimeOffset now)
    {
        var form = card.Decision!;
        if (!request.Approve)
        {
            if (!form.Approval) throw new WorkflowException("This pause cannot be declined.");
            if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > MaxReason)
                throw new DecisionException(new Dictionary<string, string> { ["reason"] = $"Give a reason of up to {MaxReason:N0} characters." });
            var round = run.Pauses!.Single(p => p.CardId == card.Id).Decisions?.Length ?? 0;
            return new(form.BackTo is not null && round < form.Rounds ? PauseDecision.SentBack : PauseDecision.Declined, now, Reason: request.Reason.Trim());
        }

        var errors = new Dictionary<string, string>();
        var kept = new JsonObject();
        var given = request.Answers ?? [];
        foreach (var (name, _) in given)
            if (form.Questions?.Any(q => q.Name == name) != true) errors[name] = "This pause has no such question.";
        foreach (var question in form.Questions ?? [])
        {
            var (value, error) = Answer(question, given[question.Name], () => Files(run, card.Id));
            if (error is not null) errors[question.Name] = error;
            else if (value is not null) kept[question.Name] = value;
            else if (question.Required) errors[question.Name] = question.Type switch
            {
                "files" => "Choose at least one file.", "choices" => "Choose at least one.", "choice" => "Choose one.", _ => "Enter an answer.",
            };
        }
        if (errors.Count == 0 && kept.ToJsonString(Line).Length > MaxAnswers)
            errors[form.Questions![0].Name] = $"Keep all answers together within {MaxAnswers:N0} characters.";
        if (errors.Count > 0) throw new DecisionException(errors);
        return new(form.Approval ? PauseDecision.Approved : PauseDecision.Answered, now, Answers: kept.Count == 0 ? null : kept);
    }

    /// <summary>The answer to keep, or what is wrong with it; neither when nothing was answered.</summary>
    private static (JsonNode? Value, string? Error) Answer(WorkflowQuestion question, JsonNode? given, Func<IReadOnlyList<DecisionFile>> files)
    {
        if (given is null) return default;
        if (question.Type is "text" or "choice")
        {
            if (given is not JsonValue v || !v.TryGetValue<string>(out var text)) return (null, "Must be text.");
            if (string.IsNullOrWhiteSpace(text)) return default;
            if (question.Type == "choice") return question.Options!.Contains(text) ? (text, null) : (null, "Choose one of the options.");
            return text.Length > MaxText ? (null, $"Use at most {MaxText:N0} characters.") : (text, null);
        }
        if (given is not JsonArray list) return (null, "Must be a list.");
        if (list.Count == 0) return default;
        if (question.Type == "choices")
        {
            var chosen = list.Select(i => i is JsonValue v && v.TryGetValue<string>(out var text) ? text : "").ToHashSet();
            return chosen.IsSubsetOf(question.Options!) ? (new JsonArray([.. question.Options!.Where(chosen.Contains).Select(o => (JsonNode)o)]), null) : (null, "Choose from the options.");
        }
        var offered = files().SelectMany(g => g.Files.Select(f => (g.JobId, g.Title, File: f))).ToDictionary(f => (f.JobId, f.File.Id));
        var kept = new JsonArray();
        foreach (var item in list)
        {
            if (item is not JsonObject o || !Id(o["jobId"], out var job) || !Id(o["artifactId"], out var id) || !offered.Remove((job, id), out var file))
                return (null, "Choose from the files that earlier steps published.");
            kept.Add(new JsonObject { ["name"] = file.File.Name, ["step"] = file.Title, ["jobId"] = job, ["artifactId"] = id });
        }
        return (kept, null);

        static bool Id(JsonNode? node, out Guid id)
        {
            id = default;
            return node is JsonValue v && v.TryGetValue<string>(out var text) && Guid.TryParse(text, out id);
        }
    }
}
