using System.Globalization;
using Tutti.Node.Seams;
using Tutti.Node.Storage;

namespace Tutti.Node.Tools;

/// <summary>
/// Notes the tool servers that run as programs, so that the next start of Tutti can stop those that a crash left behind
/// (L2-290 AC7). Each has a file named after its process ID, with the time it started.
/// </summary>
public sealed class ToolProcesses(IAppDataPaths paths, IProcessRunner processes, ILogger<ToolProcesses> logger) : IHostedService
{
    private string Notes => Path.Combine(paths.DataDirectory, "tool-processes");

    /// <summary>Where the programs start: an empty folder, so no repository can change what they run.</summary>
    public string Folder => Directory.CreateDirectory(Path.Combine(paths.DataDirectory, "tool-servers")).FullName;

    public void Started(int id, DateTimeOffset at)
    {
        try { File.WriteAllText(Path.Combine(Directory.CreateDirectory(Notes).FullName, id.ToString(CultureInfo.InvariantCulture)), at.ToString("O", CultureInfo.InvariantCulture)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { logger.LogWarning(ex, "Could not note a tool server's process"); }
    }

    public void Ended(int id)
    {
        try { File.Delete(Path.Combine(Notes, id.ToString(CultureInfo.InvariantCulture))); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { logger.LogWarning(ex, "Could not delete the note of a tool server's process"); }
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(Notes)) return;
        foreach (var note in Directory.GetFiles(Notes))
            try
            {
                if (!int.TryParse(Path.GetFileName(note), CultureInfo.InvariantCulture, out var id)
                    || !DateTimeOffset.TryParse(await File.ReadAllTextAsync(note, cancellationToken), CultureInfo.InvariantCulture, out var at)
                    || await processes.StopLeftoverAsync(id, at)) File.Delete(note);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { logger.LogWarning(ex, "Could not stop a tool server that was left running"); }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
