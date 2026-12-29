using System.Text.Json;

namespace Tutti.Node.Agents;

// L2-271. Only the node writes this file, under the registry lock.
internal sealed record AgentLimit(DateTimeOffset Until, int Step);

internal sealed class AgentLimitStore(Storage.IAppDataPaths paths, ILogger logger)
{
    private readonly string _file = Path.Combine(paths.DataDirectory, "agent-limits.json");

    public Dictionary<string, AgentLimit> Read()
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, AgentLimit>>(File.ReadAllText(_file)) ?? [];
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            logger.LogWarning("Cannot restore agent usage limits ({Error})", ex.GetType().Name);
            return [];
        }
    }

    public void Save(Dictionary<string, AgentLimit> limits)
    {
        try
        {
            File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(limits));
            File.Move(_file + ".tmp", _file, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Agent usage limits will only apply in memory ({Error})", ex.GetType().Name);
        }
    }
}
