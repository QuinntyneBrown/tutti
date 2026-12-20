using Tutti.Node.Storage;

namespace Tutti.Node.Hosting;

/// <summary>
/// L2-041 AC3: one node per user. The lock is <c>tutti.lock</c> in the per-user data folder, opened with no sharing,
/// which the operating system enforces between processes (an exclusive <c>flock</c> on macOS and Linux, a share
/// mode on Windows). It is released when this process exits, however it exits, so a crash never leaves it held.
/// </summary>
public sealed class InstanceLock(IAppDataPaths paths) : IDisposable
{
    private FileStream? _file;

    public string Path => System.IO.Path.Combine(paths.DataDirectory, "tutti.lock");

    /// <summary>Takes the lock; false when another process (or another node in this process) holds it.</summary>
    public bool TryAcquire()
    {
        if (_file is not null) return true;
        Directory.CreateDirectory(paths.DataDirectory);
        try
        {
            _file = new FileStream(Path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            _file.SetLength(0);
            using var writer = new StreamWriter(_file, leaveOpen: true);
            writer.Write(Environment.ProcessId);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _file?.Dispose();
        _file = null;
    }
}
