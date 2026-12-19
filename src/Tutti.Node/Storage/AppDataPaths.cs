namespace Tutti.Node.Storage;

/// <summary>Settings under <c>Tutti:Data</c>.</summary>
public sealed class DataOptions
{
    public const string Section = "Tutti:Data";

    /// <summary>Overrides the per-user application-data folder.</summary>
    public string? Directory { get; set; }
}

/// <summary>Where the node keeps its files (L2-018).</summary>
public interface IAppDataPaths
{
    string DataDirectory { get; }
    string DatabasePath { get; }
}

public sealed class AppDataPaths(string dataDirectory) : IAppDataPaths
{
    public string DataDirectory { get; } = Path.GetFullPath(dataDirectory);
    public string DatabasePath => Path.Combine(DataDirectory, "tutti.db");

    public static AppDataPaths FromOptions(DataOptions options) =>
        new(string.IsNullOrWhiteSpace(options.Directory) ? DefaultDirectory(CurrentPlatform(), Environment.GetEnvironmentVariable) : options.Directory);

    /// <summary>The per-user application-data folder for Tutti on each operating system.</summary>
    public static string DefaultDirectory(OSPlatformKind os, Func<string, string?> env)
    {
        string Home() => env("HOME") ?? env("USERPROFILE") ?? throw new InvalidOperationException("No home folder.");
        return os switch
        {
            OSPlatformKind.Windows => Path.Combine(env("LOCALAPPDATA") ?? Path.Combine(Home(), "AppData", "Local"), "Tutti"),
            OSPlatformKind.MacOS => Path.Combine(Home(), "Library", "Application Support", "Tutti"),
            _ => Path.Combine(NonEmpty(env("XDG_DATA_HOME")) ?? Path.Combine(Home(), ".local", "share"), "tutti"),
        };
    }

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static OSPlatformKind CurrentPlatform() =>
        OperatingSystem.IsWindows() ? OSPlatformKind.Windows : OperatingSystem.IsMacOS() ? OSPlatformKind.MacOS : OSPlatformKind.Linux;
}

public enum OSPlatformKind { Windows, MacOS, Linux }
