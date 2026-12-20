using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;

namespace Tutti.Node.Jobs;

/// <summary>Where the output didn't match its schema: a JSON Pointer and a plain sentence (L2-066).</summary>
public sealed record OutputError(string Path, string Message);

/// <summary>
/// JSON Schema (draft 2020-12) checks for a job's output (L2-066), the only code that knows JsonSchema.Net. A schema's
/// references are checked by hand first, so the library never sees one that points outside the schema, and nothing
/// is ever fetched. Errors are written as plain sentences per keyword.
/// </summary>
public static class OutputSchemas
{
    public const int MaxBytes = 64 * 1024;
    public const int MaxErrors = 20;
    public const string Draft202012 = "https://json-schema.org/draft/2020-12/schema";
    public const string Mismatch = "The output does not match the schema";

    /// <summary>The first <c>$ref</c> or <c>$dynamicRef</c> that does not point inside the schema, or null.</summary>
    public static string? ExternalRef(JsonElement schema)
    {
        switch (schema.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in schema.EnumerateObject())
                {
                    if (p.Name is "$ref" or "$dynamicRef" && p.Value.ValueKind == JsonValueKind.String && !p.Value.GetString()!.StartsWith('#'))
                        return p.Value.GetString();
                    if (ExternalRef(p.Value) is { } found) return found;
                }
                return null;
            case JsonValueKind.Array:
                foreach (var item in schema.EnumerateArray())
                    if (ExternalRef(item) is { } found) return found;
                return null;
            default:
                return null;
        }
    }

    /// <summary>Whether <paramref name="schema"/> is a valid draft 2020-12 schema. Call <see cref="ExternalRef"/> first.</summary>
    public static bool IsValid(JsonElement schema)
    {
        if (schema.TryGetProperty("$schema", out var dialect) && (dialect.ValueKind != JsonValueKind.String || dialect.GetString() != Draft202012))
            return false;
        try
        {
            var node = JsonNode.Parse(schema.GetRawText());
            if (!MetaSchemas.Draft202012.Evaluate(node, new EvaluationOptions { OutputFormat = Json.Schema.OutputFormat.Flag }).IsValid) return false;
            _ = JsonSchema.FromText(schema.GetRawText());
            return true;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or FormatException)
        {
            return false;
        }
    }

    /// <summary>Where <paramref name="output"/> doesn't match <paramref name="schema"/>: at most 20 errors, none when it matches.</summary>
    public static IReadOnlyList<OutputError> Check(JsonElement output, JsonElement schema)
    {
        var parsed = JsonSchema.FromText(schema.GetRawText());
        var instance = JsonNode.Parse(output.GetRawText());
        var results = parsed.Evaluate(instance, new EvaluationOptions { OutputFormat = Json.Schema.OutputFormat.List });
        if (results.IsValid) return [];

        var schemaNode = JsonNode.Parse(schema.GetRawText());
        var errors = new List<OutputError>();
        foreach (var unit in results.Details.Prepend(results))
        {
            if (unit.Errors is not { Count: > 0 } keywords) continue;
            var path = unit.InstanceLocation.ToString();
            var value = Resolve(instance, path);
            var subschema = Resolve(schemaNode, unit.SchemaLocation.Fragment.TrimStart('#')) ?? Resolve(schemaNode, LocalPointer(unit.EvaluationPath.ToString()));
            foreach (var (keyword, fallback) in keywords)
                foreach (var message in Sentences(keyword, fallback, path, value, subschema))
                {
                    if (errors.Any(e => e.Path == path && e.Message == message)) continue;
                    errors.Add(new OutputError(path, message));
                    if (errors.Count == MaxErrors) return errors;
                }
        }
        if (errors.Count == 0) errors.Add(new OutputError("", "The output doesn't match the schema."));
        return errors;
    }

    private static IEnumerable<string> Sentences(string keyword, string fallback, string path, JsonNode? value, JsonNode? schema)
    {
        var field = Field(path);
        var rule = schema is JsonObject o && o.TryGetPropertyValue(keyword, out var r) ? r : null;
        switch (keyword)
        {
            case "required" when rule is JsonArray required && value is JsonObject present:
                foreach (var name in required.Select(n => n?.GetValue<string>()).OfType<string>().Where(n => !present.ContainsKey(n)))
                    yield return $"{name} is missing; the schema requires it.";
                yield break;
            case "enum" when rule is JsonArray allowed:
                yield return $"{field} is {Show(value)}; the schema allows {List(allowed.Select(Bare), "or")}.";
                yield break;
            case "const":
                yield return $"{field} is {Show(value)}; the schema wants {Show(rule)}.";
                yield break;
            case "type":
                var wanted = rule is JsonArray types ? types.Select(t => t?.GetValue<string>()).OfType<string>() : rule is JsonValue one ? [one.GetValue<string>()] : [];
                yield return $"{Capital(field)} is {Article(TypeOf(value))}; the schema wants {List(wanted.Select(Article), "or")}.";
                yield break;
            case "minimum" or "exclusiveMinimum" or "maximum" or "exclusiveMaximum":
                var bound = keyword switch { "minimum" => "at least", "exclusiveMinimum" => "more than", "maximum" => "at most", _ => "less than" };
                yield return $"{Capital(field)} is {Show(value)}; the schema wants {bound} {Show(rule)}.";
                yield break;
            case "minLength" or "maxLength" when value is JsonValue text && text.TryGetValue<string>(out var s):
                yield return $"{Capital(field)} is {new StringInfo(s).LengthInTextElements} characters long; the schema wants {(keyword == "minLength" ? "at least" : "at most")} {Show(rule)}.";
                yield break;
            case "minItems" or "maxItems" when value is JsonArray items:
                yield return $"{Capital(field)} has {items.Count} items; the schema wants {(keyword == "minItems" ? "at least" : "at most")} {Show(rule)}.";
                yield break;
            case "pattern":
                yield return $"{Capital(field)} doesn't match the pattern {Show(rule)}.";
                yield break;
            case "additionalProperties" or "unevaluatedProperties" or "false":
                yield return $"{Capital(field)} is not allowed; the schema has no such field.";
                yield break;
            default:
                yield return $"{Capital(field)} doesn't match the schema's {keyword} rule: {fallback.TrimEnd('.')}.";
                yield break;
        }
    }

    private static string Field(string pointer)
    {
        if (pointer is "" or "/") return "the output";
        var text = new StringBuilder();
        foreach (var raw in pointer.Split('/').Skip(1))
        {
            var part = raw.Replace("~1", "/").Replace("~0", "~");
            if (int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _)) text.Append('[').Append(part).Append(']');
            else text.Append(text.Length > 0 ? "." : "").Append(part);
        }
        return text.Length > 0 && text[0] == '[' ? "item " + text.ToString().Trim('[', ']') : text.ToString();
    }

    private static string Capital(string text) => text == "the output" ? "The output" : text;

    private static string TypeOf(JsonNode? value) => value switch
    {
        null => "null",
        JsonObject => "object",
        JsonArray => "array",
        JsonValue v when v.GetValueKind() == JsonValueKind.String => "string",
        JsonValue v when v.GetValueKind() is JsonValueKind.True or JsonValueKind.False => "boolean",
        JsonValue v when v.TryGetValue<decimal>(out var d) && d == decimal.Truncate(d) => "integer",
        _ => "number",
    };

    private static string Article(string type) => type is "null" ? "null" : type is "integer" or "object" or "array" ? $"an {type}" : $"a {type}";

    private static string Show(JsonNode? value) => value?.ToJsonString() ?? "null";

    private static string Bare(JsonNode? value) => value is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : Show(value);

    private static string List(IEnumerable<string> items, string last)
    {
        var all = items.ToList();
        return all.Count switch { 0 => "nothing", 1 => all[0], _ => string.Join(", ", all[..^1]) + $" {last} " + all[^1] };
    }

    /// <summary>The node at a JSON Pointer, or null.</summary>
    private static JsonNode? Resolve(JsonNode? root, string pointer)
    {
        if (pointer is "" or "/") return root;
        var node = root;
        foreach (var raw in pointer.Split('/').Skip(1))
        {
            var part = Uri.UnescapeDataString(raw).Replace("~1", "/").Replace("~0", "~");
            node = node switch
            {
                JsonObject o when o.TryGetPropertyValue(part, out var child) => child,
                JsonArray a when int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var i) && i < a.Count => a[i],
                _ => null,
            };
            if (node is null) return null;
        }
        return node;
    }

    /// <summary>An evaluation path with its <c>$ref</c> steps removed: a pointer into the schema itself.</summary>
    private static string LocalPointer(string evaluationPath) => evaluationPath.Replace("/$ref", "");
}
