// Traces to: L2-058 AC6, AC7; L2-041 AC1; L2-042
using Microsoft.Extensions.Time.Testing;
using Tutti.Service;

namespace Tutti.Node.Tests;

public sealed class GatewayConfigTests : IDisposable
{
    private readonly string _temp = Path.Combine(Path.GetTempPath(), $"tutti-gw-{Guid.NewGuid():N}");

    public GatewayConfigTests() => Directory.CreateDirectory(_temp);

    public void Dispose()
    {
        if (Directory.Exists(_temp)) Directory.Delete(_temp, recursive: true);
    }

    [Fact]
    public void TryLoad_returns_null_when_config_is_missing_or_incomplete()
    {
        Assert.Null(GatewayConfig.TryLoad(Path.Combine(_temp, "missing.json")));

        var invalid = Path.Combine(_temp, "invalid.json");
        File.WriteAllText(invalid, "{not json");
        Assert.Null(GatewayConfig.TryLoad(invalid));

        var incomplete = Path.Combine(_temp, "incomplete.json");
        File.WriteAllText(incomplete, """{"publicHostname":"tutti.local"}""");
        Assert.Null(GatewayConfig.TryLoad(incomplete));
    }

    [Fact]
    public void TryLoad_reads_gateway_settings_and_builds_environment_variables()
    {
        var path = Path.Combine(_temp, "gateway.json");
        File.WriteAllText(path, """
        {
          "nodePath": "C:\\Program Files\\nodejs\\node.exe",
          "scriptPath": "C:\\Users\\ada\\AppData\\Local\\Programs\\Tutti\\gateway\\gateway.mjs",
          "publicHostname": "tutti.local",
          "upstreamHost": "127.0.0.1:7700",
          "apiUrl": "http://127.0.0.1:7700",
          "bindAddress": "127.0.0.1",
          "httpsPort": 443,
          "httpPort": 80,
          "tlsCert": "C:\\Users\\ada\\AppData\\Local\\Tutti\\tls\\tutti.local.pem",
          "tlsKey": "C:\\Users\\ada\\AppData\\Local\\Tutti\\tls\\tutti.local-key.pem",
          "logFile": "C:\\Users\\ada\\AppData\\Local\\Tutti\\gateway.log"
        }
        """);

        var config = GatewayConfig.TryLoad(path);

        Assert.NotNull(config);
        Assert.Equal("https://tutti.local", config.PublicUrl);
        var env = config.ToEnvironment();
        Assert.Equal("tutti.local", env["TUTTI_PUBLIC_HOSTNAME"]);
        Assert.Equal("127.0.0.1:7700", env["TUTTI_UPSTREAM_HOST"]);
        Assert.Equal("http://127.0.0.1:7700", env["TUTTI_API_URL"]);
        Assert.Equal("127.0.0.1", env["TUTTI_GATEWAY_BIND"]);
        Assert.Equal("443", env["TUTTI_HTTPS_PORT"]);
        Assert.Equal("80", env["TUTTI_HTTP_PORT"]);
        Assert.Equal(@"C:\Users\ada\AppData\Local\Tutti\tls\tutti.local.pem", env["TUTTI_TLS_CERT"]);
        Assert.Equal(@"C:\Users\ada\AppData\Local\Tutti\tls\tutti.local-key.pem", env["TUTTI_TLS_KEY"]);
    }

    [Fact]
    public void PublicUrl_includes_port_when_https_port_is_not_443()
    {
        var config = new GatewayConfig(
            NodePath: "node.exe",
            ScriptPath: "gateway.mjs",
            PublicHostname: "tutti.local",
            UpstreamHost: "127.0.0.1:7700",
            ApiUrl: "http://127.0.0.1:7700",
            BindAddress: "127.0.0.1",
            HttpsPort: 8443,
            HttpPort: 8080,
            TlsCert: "cert.pem",
            TlsKey: "key.pem");

        Assert.Equal("https://tutti.local:8443", config.PublicUrl);
    }

    [Fact]
    public void DisplayAddress_prefers_https_gateway_when_configured_and_falls_back_to_localhost()
    {
        var config = new GatewayConfig(
            NodePath: "node.exe",
            ScriptPath: "gateway.mjs",
            PublicHostname: "tutti.local",
            UpstreamHost: "127.0.0.1:7700",
            ApiUrl: "http://127.0.0.1:7700",
            BindAddress: "127.0.0.1",
            HttpsPort: 443,
            HttpPort: 80,
            TlsCert: "cert.pem",
            TlsKey: "key.pem");

        Assert.Equal("https://tutti.local", NodeAddress.DisplayAddress(_ => null, config));
        Assert.Equal("http://localhost:7700", NodeAddress.DisplayAddress(_ => null, null));
        Assert.Equal("http://localhost:8123", NodeAddress.DisplayAddress(k => k == "Tutti__Web__Port" ? "8123" : null, null));
    }

    [Fact]
    public async Task NodeSupervisor_uses_custom_process_name_for_gateway_logs()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var logs = new List<string>();
        var exit = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;

        INodeProcess Start()
        {
            started++;
            return new StubProcess(started == 1 ? exit.Task : new TaskCompletionSource<int>().Task);
        }

        using var stop = new CancellationTokenSource();
        var supervisor = new NodeSupervisor(Start, time, logs.Add, "Tutti gateway");
        var run = supervisor.RunAsync(stop.Token);

        exit.TrySetResult(1);
        for (var i = 0; i < 200 && logs.Count == 0; i++) await Task.Delay(5);
        Assert.Contains(logs, l => l.Contains("Tutti gateway exited with code 1"));

        stop.Cancel();
        await run;
    }

    private sealed class StubProcess(Task<int> exited) : INodeProcess
    {
        private readonly TaskCompletionSource<int> _stopExit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Task<int>? _exited;
        public Task<int> Exited => _exited ??= Task.WhenAny(exited, _stopExit.Task).Unwrap();
        public void RequestStop() => _stopExit.TrySetResult(0);
        public void Kill() => _stopExit.TrySetResult(1);
        public void Dispose() { }
    }
}
