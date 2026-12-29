using System.Globalization;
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

/// <summary>Opt-in integer validation for launch values (L2-094 AC7).</summary>
public sealed record WorkflowIntegerRange([property: JsonRequired] int Minimum, int? Maximum = null)
{
    internal void Validate(string name, string? value)
    {
        if (Maximum < Minimum)
            throw new WorkflowException($"The maximum for {name} must be at least {Minimum}.");
        if (value is null) return; // No default. A value is required at launch.
        if (!value.Contains('\0') && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            && number >= Minimum && (Maximum is null || number <= Maximum)) return;
        throw new WorkflowException(Maximum is null
            ? $"Enter a whole number of at least {Minimum} for {name}."
            : $"Enter a whole number from {Minimum} to {Maximum} for {name}.");
    }
}

public sealed record WorkflowParameter(string Name, string? DefaultValue = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowWizardSettings? Wizard = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WorkflowIntegerRange? IntegerRange = null);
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

    private static void AddDefaults(Dictionary<Key, string?> defaults, int? id, WorkflowParameter[]? fields)
    {
        foreach (var field in fields ?? [])
        {
            if (field?.Name is null || !NamePattern().IsMatch(field.Name))
                throw new WorkflowException("Check the parameter name. Start with a letter or underscore.");
            if (field.DefaultValue?.Length > JobDraftParser.MaxPrompt)
                throw new WorkflowException($"The default for {field.Name} is too long.");
            field.Wizard?.Validate(field.Name);
            field.IntegerRange?.Validate(field.Name, field.DefaultValue);
            if (!defaults.TryAdd(new(id, field.Name), field.DefaultValue))
                throw new WorkflowException($"Parameter “{field.Name}” is already defined in this scope.");
        }
    }

    private static void CheckRanges(WorkflowParameter[]? fields, int? cardId, Dictionary<Key, string?> bound)
    {
        foreach (var field in fields ?? [])
            field.IntegerRange?.Validate(field.Name, bound[new(cardId, field.Name)]);
    }

    private static Dictionary<Key, string?> Defaults(WorkflowDefinition definition)
    {
        var defaults = new Dictionary<Key, string?>();
        AddDefaults(defaults, null, definition.Parameters);
        foreach (var card in definition.Cards) AddDefaults(defaults, card.Id, card.Parameters);
        return defaults;
    }

    /// <summary>Validates standalone job template parameters and references using the same rules as workflows.</summary>
    public static void ValidateJob(string prompt, WorkflowParameter[]? parameters)
    {
        var defaults = new Dictionary<Key, string?>();
        AddDefaults(defaults, null, parameters);
        if (defaults.Count > 0) ExpandText(null, "Job", prompt, defaults, checkOnly: true);
    }

    /// <summary>Resolves standalone job template parameters in a single pass using the same rules as workflows.</summary>
    public static string ResolveJob(string prompt, WorkflowParameter[]? parameters, WorkflowParameterValue[]? values)
    {
        var bound = new Dictionary<Key, string?>();
        AddDefaults(bound, null, parameters);
        var supplied = new HashSet<Key>();
        foreach (var input in values ?? [])
        {
            if (input?.Name is null || input.CardId is not null || !bound.ContainsKey(new(null, input.Name)))
                throw new WorkflowException("A parameter does not belong to this job template.");
            var key = new Key(null, input.Name);
            if (!supplied.Add(key)) throw new WorkflowException($"Supply {key.Name} only once per scope.");
            if (string.IsNullOrWhiteSpace(input.Value) || input.Value.Length > JobDraftParser.MaxPrompt)
                throw new WorkflowException($"Check the value of {key.Name}.");
            bound[key] = input.Value;
        }
        foreach (var (key, value) in bound)
            if (string.IsNullOrWhiteSpace(value))
                throw new WorkflowException($"Enter a value for {key.Name}.");
        CheckRanges(parameters, null, bound);
        if (bound.Count == 0) return prompt;
        return ExpandText(null, "Job", prompt, bound);
    }

    // Call after the ordinary graph checks so names, prompt lengths and IDs are available.
    public static void Validate(WorkflowDefinition definition)
    {
        var defaults = Defaults(definition);
        foreach (var card in definition.Cards)
        {
            if (card.Kind == "workflow")
            {
                ValidateNestedBindings(card, defaults);
                Validate(card.Workflow!);
                continue;
            }
            if (defaults.Count > 0) ExpandText(card, card.Prompt, defaults, checkOnly: true);
        }
    }

    private static void ValidateNestedBindings(WorkflowCard card, Dictionary<Key, string?> parentDefaults)
    {
        var childDefaults = Defaults(card.Workflow!);
        var seen = new HashSet<Key>();
        foreach (var binding in card.WorkflowValues ?? [])
        {
            if (binding?.Name is null || !childDefaults.ContainsKey(new(binding.CardId, binding.Name)))
                throw new WorkflowException($"Workflow {card.Id} binds an unknown parameter.");
            if (!seen.Add(new(binding.CardId, binding.Name)))
                throw new WorkflowException($"Workflow {card.Id} binds {binding.Name} more than once.");
            if (binding.Value is null || binding.Value.Length > JobDraftParser.MaxPrompt)
                throw new WorkflowException($"Check the value of {binding.Name} in Workflow {card.Id}.");
            if (parentDefaults.Count > 0) ExpandText(card, binding.Value, parentDefaults, checkOnly: true);
        }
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
        foreach (var (key, value) in bound)
            if (string.IsNullOrWhiteSpace(value))
                throw new WorkflowException($"Enter a value for {key.Name}.");

        CheckRanges(definition.Parameters, null, bound);
        foreach (var card in definition.Cards) CheckRanges(card.Parameters, card.Id, bound);

        var hasNested = definition.Cards.Any(c => c.Kind == "workflow");
        // Existing, unparameterized workflows without nested workflows may contain literal double braces.
        if (bound.Count == 0 && !hasNested) return definition;

        var changed = bound.Count > 0;
        var resolvedCards = new WorkflowCard[definition.Cards.Length];
        for (var i = 0; i < definition.Cards.Length; i++)
        {
            var card = definition.Cards[i];
            if (card.Kind == "workflow")
            {
                ValidateNestedBindings(card, bound);
                var childValues = (card.WorkflowValues ?? [])
                    .Select(v => v with { Value = bound.Count > 0 ? ExpandText(card, v.Value, bound) : v.Value })
                    .Where(v => !string.IsNullOrWhiteSpace(v.Value))
                    .ToArray();
                WorkflowDefinition resolvedChild;
                try { resolvedChild = Resolve(card.Workflow!, childValues.Length == 0 ? null : childValues); }
                catch (WorkflowException ex) { throw new WorkflowException($"Workflow {card.Id}: {ex.Message}", ex.Conflict); }
                if (!ReferenceEquals(resolvedChild, card.Workflow) || card.WorkflowValues is not null || card.Parameters is not null)
                    changed = true;
                resolvedCards[i] = card with { Workflow = resolvedChild, WorkflowValues = null, Parameters = null };
            }
            else
            {
                var prompt = bound.Count > 0 ? ExpandText(card, card.Prompt, bound) : card.Prompt;
                resolvedCards[i] = card with { Prompt = prompt, Parameters = null };
            }
        }
        return changed ? definition with { Parameters = null, Cards = resolvedCards } : definition;
    }

    // Match only the source text. Budget each insertion before copying it so repeated tokens
    // cannot produce an unbounded intermediate string, even with a very large supplied value.
    private static string ExpandText(WorkflowCard card, string text, Dictionary<Key, string?> values, bool checkOnly = false)
    {
        var name = card.Kind == "pause" ? $"Pause {card.Id}" : card.Kind == "workflow" ? $"Workflow {card.Id}" : $"Job {card.Id}";
        return ExpandText(card.Id, name, text, values, checkOnly);
    }

    private static string ExpandText(int? cardId, string label, string text, Dictionary<Key, string?> values, bool checkOnly = false)
    {
        var result = new StringBuilder();
        var cursor = 0;
        foreach (Match token in Reference().Matches(text))
        {
            var key = cardId is int id ? Scope(id, token) : ScopeJob(token);
            if (!values.TryGetValue(key, out var value))
                throw new WorkflowException($"{label} has an unknown parameter.");
            if (checkOnly) continue;
            if (result.Length + token.Index - cursor + value!.Length > JobDraftParser.MaxPrompt)
                throw TooLong();
            result.Append(text, cursor, token.Index - cursor).Append(value);
            cursor = token.Index + token.Length;
        }
        if (cursor == 0) return text;
        if (result.Length + text.Length - cursor > JobDraftParser.MaxPrompt) throw TooLong();
        return result.Append(text, cursor, text.Length - cursor).ToString();

        WorkflowException TooLong() => new($"{label} exceeds 65,536 characters after inserting parameters.");
    }

    private static Key ScopeJob(Match token)
    {
        var name = token.Groups[1].Value.Trim(' ', '\t');
        return name.StartsWith("job.", StringComparison.Ordinal) ? new(-1, name[4..]) : new(null, name);
    }
}
