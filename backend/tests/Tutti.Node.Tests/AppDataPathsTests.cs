using Tutti.Node.Storage;

namespace Tutti.Node.Tests;

// L2-018: storage lives in the operating system's per-user application-data folder.
public class AppDataPathsTests
{
    private static Func<string, string?> Env(params (string Key, string Value)[] vars) =>
        key => vars.FirstOrDefault(v => v.Key == key).Value;

    [Fact]
    public void Windows_uses_local_app_data() =>
        Assert.Equal(Path.Combine(@"C:\Users\ada\AppData\Local", "Tutti"),
            AppDataPaths.DefaultDirectory(OSPlatformKind.Windows, Env(("LOCALAPPDATA", @"C:\Users\ada\AppData\Local"))));

    [Fact]
    public void MacOS_uses_application_support() =>
        Assert.Equal(Path.Combine("/Users/ada", "Library", "Application Support", "Tutti"),
            AppDataPaths.DefaultDirectory(OSPlatformKind.MacOS, Env(("HOME", "/Users/ada"))));

    [Fact]
    public void Linux_uses_xdg_data_home_when_set() =>
        Assert.Equal(Path.Combine("/data/ada", "tutti"),
            AppDataPaths.DefaultDirectory(OSPlatformKind.Linux, Env(("HOME", "/home/ada"), ("XDG_DATA_HOME", "/data/ada"))));

    [Fact]
    public void Linux_falls_back_to_local_share() =>
        Assert.Equal(Path.Combine("/home/ada", ".local", "share", "tutti"),
            AppDataPaths.DefaultDirectory(OSPlatformKind.Linux, Env(("HOME", "/home/ada"))));

    [Fact]
    public void Configured_directory_wins() =>
        Assert.Equal(Path.GetFullPath("custom-data"), AppDataPaths.FromOptions(new DataOptions { Directory = "custom-data" }).DataDirectory);
}
