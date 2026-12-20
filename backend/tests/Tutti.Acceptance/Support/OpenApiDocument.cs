using System.Globalization;
using System.Text.Json.Nodes;
using Json.Schema;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Tutti.Acceptance.Support;

/// <summary>
/// <c>docs/client-api/openapi.yaml</c> read as JSON (L2-084): its operations, and checks of answers against its schemas,
/// which are JSON Schema 2020-12 as OpenAPI 3.1 has them, with <c>$ref</c>s resolved inside the document.
/// </summary>
public sealed class OpenApiDocument
{
    private static readonly Uri BaseUri = new("https://tutti.local/docs/client-api/openapi.yaml");
    private static readonly string[] Methods = ["get", "post", "put", "patch", "delete", "options", "head"];

    public JsonObject Root { get; }

    private OpenApiDocument(JsonObject root) => Root = root;

    public static OpenApiDocument Load(string path) => Parse(File.ReadAllText(path));

    public static OpenApiDocument Parse(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        return new OpenApiDocument(ToJson(stream.Documents[0].RootNode) as JsonObject
            ?? throw new InvalidDataException("openapi.yaml must hold one mapping."));
    }

    /// <summary>A scalar keeps its type, as JSON would: plain <c>true</c>, numbers and <c>null</c> are not strings.</summary>
    private static JsonNode? ToJson(YamlNode node) => node switch
    {
        YamlMappingNode map => new JsonObject(map.Children.Select(c =>
            KeyValuePair.Create(((YamlScalarNode)c.Key).Value!, ToJson(c.Value)))),
        YamlSequenceNode list => new JsonArray(list.Children.Select(ToJson).ToArray()),
        YamlScalarNode { Style: ScalarStyle.Plain } s => Plain(s.Value ?? ""),
        YamlScalarNode s => JsonValue.Create(s.Value ?? ""),
        _ => throw new InvalidDataException($"Unexpected YAML node at {node.Start}."),
    };

    private static JsonNode? Plain(string text) => text switch
    {
        "null" or "~" or "" => null,
        "true" => JsonValue.Create(true),
        "false" => JsonValue.Create(false),
        _ when long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) => JsonValue.Create(n),
        _ when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => JsonValue.Create(d),
        _ => JsonValue.Create(text),
    };

    /// <summary>One documented operation: <c>GET /api/jobs/{id}</c> and its OpenAPI object.</summary>
    public sealed record Operation(string Method, string Path, JsonObject Body)
    {
        public string Name => $"{Method} {Path}";

        public string Id => Body["operationId"]?.GetValue<string>() ?? Name;

        /// <summary>The documented answers, by status code.</summary>
        public IReadOnlyList<int> Statuses => (Body["responses"] as JsonObject ?? []).Select(r => int.Parse(r.Key, CultureInfo.InvariantCulture)).ToList();
    }

    public IReadOnlyList<Operation> Operations() =>
        (Root["paths"] as JsonObject ?? []).SelectMany(path => (path.Value as JsonObject ?? [])
                .Where(m => Methods.Contains(m.Key))
                .Select(m => new Operation(m.Key.ToUpperInvariant(), path.Key, (JsonObject)m.Value!)))
            .ToList();

    public Operation Find(string method, string path) =>
        Operations().SingleOrDefault(o => o.Method == method && o.Path == path)
        ?? throw new KeyNotFoundException($"openapi.yaml does not describe {method} {path}.");

    /// <summary>Follows a <c>$ref</c> such as <c>#/components/responses/NotFound</c> to the object it names.</summary>
    public JsonObject Resolve(JsonObject node)
    {
        while (node["$ref"]?.GetValue<string>() is { } reference)
        {
            JsonNode? target = Root;
            foreach (var part in reference.TrimStart('#', '/').Split('/'))
                target = target?[part.Replace("~1", "/").Replace("~0", "~")];
            node = target as JsonObject ?? throw new KeyNotFoundException($"{reference} names nothing in openapi.yaml.");
        }
        return node;
    }

    /// <summary>The documented answer of <paramref name="operation"/> for <paramref name="status"/>, resolved.</summary>
    public JsonObject Response(Operation operation, int status) =>
        Resolve(operation.Body["responses"]?[status.ToString(CultureInfo.InvariantCulture)] as JsonObject
            ?? throw new KeyNotFoundException($"{operation.Name} documents no {status} answer."));

    /// <summary>The schema of <paramref name="mediaType"/> in a resolved answer, or null if it documents none.</summary>
    public static JsonNode? SchemaOf(JsonObject response, string mediaType) => response["content"]?[mediaType]?["schema"];

    /// <summary>The errors of <paramref name="instance"/> against <paramref name="schema"/>, with their paths; empty when it matches.</summary>
    public IReadOnlyList<string> Check(JsonNode? instance, JsonNode schema)
    {
        var options = new EvaluationOptions { OutputFormat = OutputFormat.List };
        options.SchemaRegistry.Register(new JsonNodeBaseDocument(Root.DeepClone(), BaseUri));
        // A schema in the document refers to its siblings as #/components/...: give it the document's address.
        var wrapped = schema.DeepClone().AsObject();
        if (wrapped["$ref"]?.GetValue<string>() is { } reference && reference.StartsWith('#'))
            wrapped["$ref"] = BaseUri + reference;
        var parsed = JsonSchema.FromText(Rebase(wrapped).ToJsonString());
        var results = parsed.Evaluate(instance, options);
        if (results.IsValid) return [];
        return results.Details.Where(d => d.Errors is { Count: > 0 })
            .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation} ({d.EvaluationPath}): {e.Value}"))
            .DefaultIfEmpty("does not match")
            .ToList();
    }

    /// <summary>Points every local <c>$ref</c> in a schema taken out of the document back into it.</summary>
    private static JsonNode Rebase(JsonNode node)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var (key, value) in o.ToList())
                {
                    if (key == "$ref" && value?.GetValue<string>() is { } r && r.StartsWith('#')) o[key] = BaseUri + r;
                    else if (value is not null) Rebase(value);
                }
                break;
            case JsonArray a:
                foreach (var item in a)
                    if (item is not null) Rebase(item);
                break;
        }
        return node;
    }
}
