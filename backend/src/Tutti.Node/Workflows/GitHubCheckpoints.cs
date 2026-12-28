using System.Text.Json;
using System.Text.Json.Nodes;
using Tutti.Node.Jobs;

namespace Tutti.Node.Workflows;

/// <summary>Owner-supplied instructions and publication evidence for workflow jobs (L2-113).</summary>
internal static class GitHubCheckpoints
{
    private const string Marker = "@github-checkpoints";
    private const string Task = "\n@task\n";

    public static string? Prefix(string prompt)
    {
        if (!prompt.StartsWith(Marker, StringComparison.Ordinal)) return null;
        var text = prompt.ReplaceLineEndings("\n");
        if (text != Marker && !text.StartsWith(Marker + "\n", StringComparison.Ordinal)) return null;
        var end = text.IndexOf(Task, StringComparison.Ordinal);
        if (end <= Marker.Length || string.IsNullOrWhiteSpace(text[Marker.Length..end]) ||
            string.IsNullOrWhiteSpace(text[(end + Task.Length)..]))
            throw new WorkflowException("Include GitHub publication instructions, an @task line and a job description.");
        return text[..(end + Task.Length)];
    }

    public static readonly JobOutputSpec Evidence = new()
    {
        Format = OutputFormat.Json,
        Schema = JsonSerializer.Deserialize<JsonElement>("""
            {
              "type": "object", "required": ["checkpoints"], "additionalProperties": false,
              "properties": {
                "checkpoints": {
                  "type": "array", "minItems": 1,
                  "description": "Report each new verified push. Only a retry recovering its earlier marked merge can report unchanged.",
                  "items": {
                    "type": "object", "additionalProperties": false,
                    "required": ["repository", "branch", "commit", "action", "checks", "verification", "summary"],
                    "properties": {
                      "repository": { "type": "string", "pattern": "^https://github[.]com/[A-Za-z0-9-]+/[A-Za-z0-9_.-]+$", "maxLength": 200 },
                      "branch": { "type": "string", "pattern": "^[^\\s]+$", "maxLength": 255 },
                      "commit": { "type": "string", "pattern": "^[0-9a-f]{40}$", "maxLength": 40,
                                  "not": { "const": "0000000000000000000000000000000000000000" } },
                      "action": { "enum": ["pushed", "unchanged"] },
                      "checks": { "type": "string", "pattern": "\\S", "minLength": 8, "maxLength": 1500 },
                      "verification": { "enum": ["tip", "ancestor"] },
                      "summary": { "type": "string", "pattern": "\\S", "minLength": 8, "maxLength": 1500 }
                    }
                  }
                }
              }
            }
            """),
    };

    public static JobOutputSpec WithTasks(JobOutputSpec generator)
    {
        var schema = JsonNode.Parse(generator.Schema!.Value.GetRawText())!;
        schema["required"]!.AsArray().Add("checkpoints");
        schema["properties"]!["checkpoints"] = JsonNode.Parse(
            Evidence.Schema!.Value.GetProperty("properties").GetProperty("checkpoints").GetRawText());
        return generator with { Schema = schema.Deserialize<JsonElement>() };
    }
}
