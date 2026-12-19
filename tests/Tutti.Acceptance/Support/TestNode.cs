using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;

namespace Tutti.Acceptance.Support;

/// <summary>
/// An in-process node with its own temporary data folder and web root, so tests never
/// touch the user's real application-data folder. Reuse <see cref="DataDirectory"/> to
/// simulate a restart of the same node.
/// </summary>
public sealed class TestNode : WebApplicationFactory<Program>
{
    public TestNode() : this(null) { }

    /// <summary>A node that uses an existing data folder, for example to simulate a restart.</summary>
    public static TestNode WithData(string dataDirectory) => new(dataDirectory);

    private TestNode(string? dataDirectory)
    {
        DataDirectory = dataDirectory ?? Directory.CreateTempSubdirectory("tutti-data-").FullName;
        WebRoot = Directory.CreateTempSubdirectory("tutti-web-").FullName;
        File.WriteAllText(Path.Combine(WebRoot, "index.html"), "<!doctype html><title>Tutti</title><app-root>shell</app-root>");
    }

    public string DataDirectory { get; }
    public string WebRoot { get; }
    public ListLoggerProvider Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Tutti:Data:Directory", DataDirectory);
        builder.UseSetting("Tutti:Web:Root", WebRoot);
        builder.ConfigureLogging(l => l.AddProvider(Logs));
    }

    public static string NewDataDirectory() => Directory.CreateTempSubdirectory("tutti-data-").FullName;
}
