using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Tutti.Node.Jobs;

namespace Tutti.Node.Workflows;

/// <summary>Optional author guidance (L2-259). Only the parameter value participates in expansion.</summary>
public sealed record WorkflowWizardSettings(int? Order = null, string? Question = null, string? Hint = null,
    string? Tooltip = null, string? Example = null)
{
    internal void Validate(string name)
    {
        if (Order is <= 0) throw new WorkflowException($"Use a positive wizard position for {name}.");
        Check(Question, "question", 200);
        Check(Hint, "hint", 500);
        Check(Tooltip, "tooltip", 500);
        Check(Example, "example", 1000);

        void Check(string? text, string field, int limit)
        {
            if (text?.Length > limit)
                throw new WorkflowException($"Keep the wizard {field} for {name} within {limit} characters.");
        }
    }
}

public sealed record WorkflowParameter(string Name, string? DefaultValue = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowWizardSettings? Wizard = null);
public sealed record WorkflowParameterValue(string Name, string Value, int? CardId = null);

/// <summary>Scoped text substitutions for workflow prompts (L2-094).</summary>
internal static partial class WorkflowParameters
{
    private readonly record struct Key(int? CardId, string Name);

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_-]{0,63}\z")]
    private static partial Regex NamePattern();

    [GeneratedRegex(@"\{\{([^{}\r\n]*)\}\}")]
    private static partial Regex Reference();

    private static Key Scope(int cardId, Match token)
    {
        var name = token.Groups[1].Value.Trim(' ', '\t');
        return name.StartsWith("job.", StringComparison.Ordinal) ? new(cardId, name[4..]) : new(null, name);
    }

    private static Dictionary<Key, string?> Defaults(WorkflowDefinition definition)
    {
        var defaults = new Dictionary<Key, string?>();
        Add(null, definition.Parameters);
        foreach (var card in definition.Cards) Add(card.Id, card.Parameters);
        return defaults;

        void Add(int? id, WorkflowParameter[]? fields)
        {
            foreach (var field in fields ?? [])
            {
                if (field?.Name is null || !NamePattern().IsMatch(field.Name))
                    throw new WorkflowException("Check the parameter name. Start with a letter or underscore.");
                if (field.DefaultValue?.Length > JobDraftParser.MaxPrompt)
                    throw new WorkflowException($"The default for {field.Name} is too long.");
                field.Wizard?.Validate(field.Name);
                if (!defaults.TryAdd(new(id, field.Name), field.DefaultValue))
                    throw new WorkflowException($"Parameter “{field.Name}” is already defined in this scope.");
            }
        }
    }

    // Call after the ordinary graph checks so names, prompt lengths and IDs are available.
    public static void Validate(WorkflowDefinition definition)
    {
        var defaults = Defaults(definition);
        if (defaults.Count == 0) return;
        foreach (var card in definition.Cards) Expand(card, defaults, checkOnly: true);
    }

    public static WorkflowDefinition Resolve(WorkflowDefinition definition, WorkflowParameterValue[]? values)
    {
        var bound = Defaults(definition);
        var supplied = new HashSet<Key>();
        foreach (var input in values ?? [])
        {
            if (input?.Name is null || !bound.ContainsKey(new(input.CardId, input.Name)))
                throw new WorkflowException("A parameter does not belong to this workflow or job.");
            var key = new Key(input.CardId, input.Name);
            if (!supplied.Add(key)) throw new WorkflowException($"Supply {key.Name} only once per scope.");
            if (string.IsNullOrWhiteSpace(input.Value) || input.Value.Length > JobDraftParser.MaxPrompt)
                throw new WorkflowException($"Check the value of {key.Name}.");
            bound[key] = input.Value;
        }
        // Existing, unparameterized workflows may contain literal double braces.
        if (bound.Count == 0) return definition;
        foreach (var (key, value) in bound)
            if (string.IsNullOrWhiteSpace(value))
                throw new WorkflowException($"Enter a value for {key.Name}.");

        return definition with
        {
            Parameters = null,
            Cards = definition.Cards.Select(c => c with { Prompt = Expand(c, bound), Parameters = null }).ToArray(),
        };
    }

    // Match only the source text. Budget each insertion before copying it so repeated tokens
    // cannot produce an unbounded intermediate string, even with a very large supplied value.
    private static string Expand(WorkflowCard card, Dictionary<Key, string?> values, bool checkOnly = false)
    {
        var result = new StringBuilder();
        var cursor = 0;
        foreach (Match token in Reference().Matches(card.Prompt))
        {
            if (!values.TryGetValue(Scope(card.Id, token), out var value))
                throw new WorkflowException($"{Name()} has an unknown parameter.");
            if (checkOnly) continue;
            if (result.Length + token.Index - cursor + value!.Length > JobDraftParser.MaxPrompt)
                throw TooLong();
            result.Append(card.Prompt, cursor, token.Index - cursor).Append(value);
            cursor = token.Index + token.Length;
        }
        if (cursor == 0) return card.Prompt;
        if (result.Length + card.Prompt.Length - cursor > JobDraftParser.MaxPrompt) throw TooLong();
        return result.Append(card.Prompt, cursor, card.Prompt.Length - cursor).ToString();

        string Name() => card.Kind == "pause" ? $"Pause {card.Id}" : $"Job {card.Id}";
        WorkflowException TooLong() => new($"{Name()} exceeds 65,536 characters after inserting parameters.");
    }
}
