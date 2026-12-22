using Tutti.Node.Seams;

namespace Tutti.Node.Worker;

/// <summary>L2-112. Run only compiled-in code, with no shell, peer-supplied arguments or repository.</summary>
public sealed class Verification(IProcessRunner processes, IProcessEnvironment environment)
{
    public const string Fixture = """
        const source = '(a,t)=>[...a,{text:t.trim(),done:false}]';
        const add = Function('return '+source)();
        const original = [];
        const next = add(original,' test ');
        const checks = [original.length === 0, next[0].text === 'test', next[0].done === false];
        console.log('fixture-v1:'+process.argv[1]+':'+checks.filter(Boolean).length+':'+checks.length);
        if (!checks.every(Boolean)) process.exitCode = 1;
        """;

    public async Task<string?> Check(string workspace, Guid job, CancellationToken ct)
    {
        var executable = (environment.Get("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(Path.IsPathFullyQualified).Select(dir => Path.Combine(dir, OperatingSystem.IsWindows() ? "node.exe" : "node"))
            .FirstOrDefault(File.Exists);
        if (executable is null) return "runner-unavailable";
        var nonce = $"{job:N}-{Guid.NewGuid():N}";
        string? evidence = null;
        var lines = 0;
        try
        {
            var file = Path.Combine(workspace, nonce);
            await File.WriteAllTextAsync(file, "probe", ct);
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return "workspace-write-failed"; }
        var result = await processes.RunAsync(new ProcessSpec(executable, ["-e", Fixture, nonce], workspace,
            TimeSpan.FromSeconds(15), new Dictionary<string, string?> { ["NODE_OPTIONS"] = null, ["NODE_PATH"] = null }),
            line => { evidence = line; Interlocked.Increment(ref lines); return ValueTask.CompletedTask; }, ct);
        if (!result.Started || result.ExitCode == unchecked((int)0xc0000142)) return "runner-start-failed";
        if (result.TimedOut) return "runner-timeout";
        if (result.ExitCode != 0) return "assertions-failed";
        if (lines == 0) return "missing-evidence";
        return lines == 1 && evidence == $"fixture-v1:{nonce}:3:3" ? null : "invalid-evidence";
    }
}
