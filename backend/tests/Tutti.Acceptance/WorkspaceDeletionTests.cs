// Traces to: L2-354
using System.Diagnostics;
using Tutti.Acceptance.Support;
using Tutti.Node.Storage;
using Tutti.Node.Workspaces;

namespace Tutti.Acceptance;

/// <summary>Clean-up deletes whatever an agent left in a workspace, and only that (L2-354).</summary>
public sealed class WorkspaceDeletionTests
{
    private readonly WorkspaceProvider _provider = new(new AppDataPaths(TestNode.NewDataDirectory()));

    private static string Exact(string path) => OperatingSystem.IsWindows() ? @"\\?\" + path : path;

    private static void Link(string link, string target)
    {
        if (!OperatingSystem.IsWindows()) { Directory.CreateSymbolicLink(link, target); return; }
        using var made = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target]) { RedirectStandardOutput = true, CreateNoWindow = true })!;
        made.WaitForExit();
        Assert.Equal(0, made.ExitCode);
    }

    private async Task DeletesAsync(Guid id)
    {
        await _provider.DeleteAsync(id, default);
        Assert.Empty(Directory.GetFileSystemEntries(_provider.Root));
    }

    // AC1
    [Theory]
    [InlineData("ends-with-dot.")]
    [InlineData("ends-with-space ")]
    [InlineData("nul")]
    public async Task A_name_that_windows_cannot_open_normally_is_deleted(string name)
    {
        var id = Guid.NewGuid();
        var folder = Directory.CreateDirectory(Path.Combine(await _provider.CreateAsync(id, default), "out")).FullName;
        File.WriteAllText(Exact(Path.Combine(folder, name)), "x");
        Directory.CreateDirectory(Exact(Path.Combine(folder, "in." + name)));
        await DeletesAsync(id);
    }

    // AC2
    [Fact]
    public async Task Read_only_files_and_folders_at_any_depth_are_deleted()
    {
        var id = Guid.NewGuid();
        var folder = Directory.CreateDirectory(Path.Combine(await _provider.CreateAsync(id, default), "a", "b", "c")).FullName;
        var file = Path.Combine(folder, "file.txt");
        File.WriteAllText(file, "x");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        if (OperatingSystem.IsWindows()) File.SetAttributes(folder, FileAttributes.Directory | FileAttributes.ReadOnly);
        else File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        await DeletesAsync(id);
    }

    // AC3
    [Fact]
    public async Task A_link_is_deleted_and_what_it_points_to_is_untouched()
    {
        var outside = Directory.CreateTempSubdirectory("tutti-outside-").FullName;
        var file = Path.Combine(outside, "keep.txt");
        File.WriteAllText(file, "mine");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        var id = Guid.NewGuid();
        var path = await _provider.CreateAsync(id, default);
        try
        {
            Link(Path.Combine(path, "outside"), outside);
            Link(Path.Combine(path, "loop"), path);

            await DeletesAsync(id);

            Assert.Equal("mine", File.ReadAllText(file));
            Assert.True(File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly));
        }
        finally { File.SetAttributes(file, FileAttributes.Normal); Directory.Delete(outside, recursive: true); }
    }

    // AC4
    [Fact]
    public async Task A_file_in_use_keeps_only_itself()
    {
        if (!OperatingSystem.IsWindows()) return; // elsewhere an open file can be deleted
        var id = Guid.NewGuid();
        var path = await _provider.CreateAsync(id, default);
        var held = Path.Combine(path, "a-held.txt");
        var other = Path.Combine(path, "z-other.txt");
        File.WriteAllText(other, "x");
        File.SetAttributes(other, FileAttributes.ReadOnly);
        File.WriteAllText(held, "x");
        File.SetAttributes(held, FileAttributes.ReadOnly);
        using (File.Open(held, FileMode.Open, FileAccess.Read, FileShare.Read))
            await Assert.ThrowsAsync<IOException>(() => _provider.DeleteAsync(id, default));
        Assert.Equal([held], Directory.GetFiles(path));
        await DeletesAsync(id);
    }
}
