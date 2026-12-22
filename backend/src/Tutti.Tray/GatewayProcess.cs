using System.Diagnostics;
using Tutti.Service;

namespace Tutti.Tray;

/// <summary>
/// The local HTTPS gateway (<c>node.exe gateway.mjs</c>, L2-058 AC7), started without a window inside the tray's
/// <see cref="WindowsJob"/> so closing or uninstalling the tray always ends it cleanly.
/// </summary>
internal sealed class GatewayProcess : INodeProcess
{
    private readonly Process _process;
    private readonly StreamWriter? _log;
    private readonly object _logLock = new();

    private GatewayProcess(Process process, StreamWriter? log)
    {
        _process = process;
        _log = log;
        Exited = WaitAsync();
    }

    public static INodeProcess Start(GatewayConfig config, WindowsJob job, Action<string> trayLog)
    {
        var logWriter = OpenGatewayLog(config.LogFile);
        var info = new ProcessStartInfo(config.NodePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(config.ScriptPath) ?? AppContext.BaseDirectory,
        };
        info.ArgumentList.Add(config.ScriptPath);
        foreach (var (key, value) in config.ToEnvironment())
            info.Environment[key] = value;

        Process process;
        try
        {
            process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {config.NodePath}");
        }
        catch (Exception ex)
        {
            logWriter?.Dispose();
            trayLog($"Could not start Tutti gateway ({config.NodePath}): {ex.Message}");
            return new FailedProcess();
        }

        job.Add(process);
        var gateway = new GatewayProcess(process, logWriter);
        process.OutputDataReceived += (_, e) => gateway.WriteLine(e.Data);
        process.ErrorDataReceived += (_, e) => gateway.WriteLine(e.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return gateway;
    }

    public Task<int> Exited { get; }

    private async Task<int> WaitAsync()
    {
        await _process.WaitForExitAsync();
        return _process.ExitCode;
    }

    // The gateway is stateless; terminating its process tree on stop releases ports 443 and 80 promptly on Windows.
    public void RequestStop() => Kill();

    public void Kill()
    {
        try { _process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { } // already ended
    }

    public void Dispose()
    {
        _process.Dispose();
        lock (_logLock) _log?.Dispose();
    }

    private void WriteLine(string? line)
    {
        if (line is null) return;
        lock (_logLock)
        {
            try { _log?.WriteLine($"{DateTimeOffset.Now:O} {line}"); }
            catch (ObjectDisposedException) { }
            catch (IOException) { }
        }
    }

    private static StreamWriter? OpenGatewayLog(string? configuredPath)
    {
        try
        {
            var path = string.IsNullOrWhiteSpace(configuredPath)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tutti", "gateway.log")
                : configuredPath;
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            return new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private sealed class FailedProcess : INodeProcess
    {
        public Task<int> Exited => Task.FromResult(1);
        public void RequestStop() { }
        public void Kill() { }
        public void Dispose() { }
    }
}
