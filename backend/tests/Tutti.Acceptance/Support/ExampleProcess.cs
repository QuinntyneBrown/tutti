using System.Diagnostics;
using System.Text;

namespace Tutti.Acceptance.Support;

/// <summary>
/// Runs an example from <c>docs/client-api/examples/</c> as a reader would (L2-085, L2-086, L2-087): a child process
/// with only the runtime's environment and the variables given, its output read line by line while it runs.
/// </summary>
public sealed class ExampleProcess : IAsyncDisposable
{
    public sealed record Run(int Exit, string Out, string Err);

    private readonly Process _process;
    private readonly StringBuilder _out = new();
    private readonly StringBuilder _err = new();
    private readonly List<(Func<string, bool> Match, TaskCompletionSource<string> Seen)> _waiting = [];
    private readonly string _name;

    private ExampleProcess(string program, IEnumerable<string> args, IReadOnlyDictionary<string, string> env, string folder, Action<string>? onOut)
    {
        _name = string.Join(' ', args.Prepend(program));
        var start = new ProcessStartInfo(program)
        {
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, WorkingDirectory = folder,
        };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        start.Environment.Clear();
        start.Environment["PATH"] = Environment.GetEnvironmentVariable("PATH");
        // Node needs SystemRoot to start on Windows. Playwright needs its browser cache and a writable profile.
        if (OperatingSystem.IsWindows())
            foreach (var key in new[] { "SystemRoot", "LOCALAPPDATA", "TEMP", "TMP" })
                if (Environment.GetEnvironmentVariable(key) is { } value) start.Environment[key] = value;
        foreach (var (name, value) in env) start.Environment[name] = value;

        _process = Process.Start(start)!;
        _process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (_out) _out.Append(e.Data).Append('\n');
            onOut?.Invoke(e.Data);
            Notify(e.Data);
        };
        _process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (_err) _err.Append(e.Data).Append('\n');
            Notify(e.Data);
        };
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    /// <summary>Starts a program that keeps running, such as a callback server.</summary>
    public static ExampleProcess Start(string program, IEnumerable<string> args, IReadOnlyDictionary<string, string> env, string folder,
        Action<string>? onOut = null) => new(program, args, env, folder, onOut);

    /// <summary>Runs a program to its end; fails the test after the timeout, 60 s if not given.</summary>
    public static async Task<Run> RunAsync(string program, IEnumerable<string> args, IReadOnlyDictionary<string, string> env, string folder,
        Action<string>? onOut = null, TimeSpan? timeout = null)
    {
        await using var process = Start(program, args, env, folder, onOut);
        return await process.ExitedAsync(timeout ?? TimeSpan.FromSeconds(60));
    }

    public string Out
    {
        get { lock (_out) return _out.ToString(); }
    }

    public string Err
    {
        get { lock (_err) return _err.ToString(); }
    }

    /// <summary>Waits for a line on standard output or standard error that matches, and returns the first such line.</summary>
    public async Task<string> WaitForLineAsync(Func<string, bool> match, TimeSpan timeout)
    {
        var seen = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_waiting) _waiting.Add((match, seen));
        foreach (var line in (Out + Err).Split('\n'))
            if (match(line)) seen.TrySetResult(line);
        try { return await seen.Task.WaitAsync(timeout); }
        catch (TimeoutException) { throw new TimeoutException($"{_name}: no such line in {timeout.TotalSeconds} s. Output: {Out} Error: {Err}"); }
    }

    /// <summary>Writes a line to the program's standard input.</summary>
    public async Task WriteLineAsync(string line)
    {
        await _process.StandardInput.WriteLineAsync(line);
        await _process.StandardInput.FlushAsync();
    }

    private void Notify(string line)
    {
        lock (_waiting)
            foreach (var (match, seen) in _waiting)
                if (match(line)) seen.TrySetResult(line);
    }

    public async Task<Run> ExitedAsync(TimeSpan timeout)
    {
        using var stop = new CancellationTokenSource(timeout);
        try { await _process.WaitForExitAsync(stop.Token); }
        catch (OperationCanceledException)
        {
            _process.Kill(entireProcessTree: true);
            throw new TimeoutException($"{_name} did not finish in {timeout.TotalSeconds} s. Output: {Out} Error: {Err}");
        }
        _process.WaitForExit(); // the last lines of output
        return new Run(_process.ExitCode, Out, Err);
    }

    public ValueTask DisposeAsync()
    {
        try
        {
            if (!_process.HasExited) _process.Kill(entireProcessTree: true);
            _process.WaitForExit(5000);
        }
        catch (InvalidOperationException) { /* never started */ }
        _process.Dispose();
        return ValueTask.CompletedTask;
    }
}
