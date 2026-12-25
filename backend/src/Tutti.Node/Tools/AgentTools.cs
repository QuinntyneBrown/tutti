using System.Text.Json;
using System.Text.Json.Nodes;
using Tutti.Node.Agents;

namespace Tutti.Node.Tools;

/// <summary>
/// How each agent is told about the tool servers of one run (L2-290 AC3, AC6). The files are beside the checkout, so the
/// owner's own settings and the repository stay as they are. An agent with the owner's own arguments can't be told.
/// </summary>
public static class AgentTools
{
    public const string TokenVariable = "TUTTI_TOOLS_TOKEN";
    public const string Path = "/job-tools";

    public static string FolderFor(string workspace) => workspace + ".tools";

    /// <summary>The name that the agent sees. The prefix keeps it apart from the owner's own servers.</summary>
    public static string NameOf(string key) => "tutti-" + key;

    public static void Write(string folder, ToolSession session, string baseAddress)
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder); // the data folder belongs to the owner
        else Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        JsonObject Config(Func<string, JsonObject> server) => new()
        {
            ["mcpServers"] = new JsonObject(session.Servers.Keys.Select(k =>
            {
                var entry = server($"{baseAddress}{Path}/{k}");
                entry["headers"] = new JsonObject { ["Authorization"] = "Bearer " + session.Token };
                return KeyValuePair.Create(NameOf(k), (JsonNode?)entry);
            })),
        };
        File.WriteAllText(System.IO.Path.Combine(folder, "claude.json"), Config(u => new() { ["type"] = "http", ["url"] = u }).ToJsonString());
        File.WriteAllText(System.IO.Path.Combine(folder, "copilot.json"), Config(u => new() { ["type"] = "http", ["url"] = u, ["tools"] = new JsonArray("*") }).ToJsonString());
        var agy = Directory.CreateDirectory(System.IO.Path.Combine(folder, "agy", ".agents")).FullName;
        File.WriteAllText(System.IO.Path.Combine(agy, "mcp_config.json"), Config(u => new() { ["serverUrl"] = u }).ToJsonString());
    }

    /// <summary>The run's arguments with the ones that name the tool servers.</summary>
    public static IReadOnlyList<string> Arguments(AgentProfile profile, IReadOnlyList<string> arguments, string folder, ToolSession session, string baseAddress)
    {
        if (profile.ArgumentTemplate == AgentProfile.Claude.ArgumentTemplate)
            return [.. arguments, "--mcp-config", System.IO.Path.Combine(folder, "claude.json")];
        if (profile.ArgumentTemplate == AgentProfile.Copilot.ArgumentTemplate)
            return ["--additional-mcp-config", "@" + System.IO.Path.Combine(folder, "copilot.json"), .. arguments];
        if (profile.ArgumentTemplate == AgentProfile.Antigravity.ArgumentTemplate)
            return ["--add-dir", System.IO.Path.Combine(folder, "agy"), .. arguments];
        if (profile.ArgumentTemplate != AgentProfile.Codex.ArgumentTemplate) throw new ArgumentException($"{profile.Name} can't be given tool servers.", nameof(profile));
        var settings = session.Servers.Keys.SelectMany(k => new[]
        {
            $"url={JsonSerializer.Serialize($"{baseAddress}{Path}/{k}")}",
            $"bearer_token_env_var=\"{TokenVariable}\"",
            $"tool_timeout_sec={ToolConnection.CallLimit.TotalSeconds:0}",
        }.SelectMany(s => new[] { "-c", $"mcp_servers.{NameOf(k)}.{s}" }));
        return [arguments[0], .. settings, .. arguments.Skip(1)]; // after "exec"
    }
}
