using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Tutti.Testing;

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
        File.WriteAllText(Path.Combine(WebRoot, "index.html"),
            "<!doctype html><meta name=\"tutti-device\" content=\"__TUTTI_DEVICE__\"><title>Tutti</title><app-root ngCspNonce=\"__TUTTI_CSP_NONCE__\">shell</app-root>");
        // The node only answers its own origin (L2-047), and cookies are handled by Session.
        ClientOptions.BaseAddress = new Uri("http://localhost:7700");
        ClientOptions.HandleCookies = false;
    }

    /// <summary>Loads the app shell like a browser and returns a client that sends its cookies and CSRF token.</summary>
    public async Task<HttpClient> CreateSessionClientAsync()
    {
        var client = CreateClient();
        var shell = await client.GetAsync("/");
        var cookies = Session.CookiesFrom(shell);
        client.DefaultRequestHeaders.Add("Cookie", string.Join("; ", cookies.Select(c => $"{c.Key}={c.Value}")));
        client.DefaultRequestHeaders.Add("X-CSRF-Token", cookies["__Host-Tutti-CSRF"]);
        return client;
    }

    private readonly Dictionary<string, string> _settings = [];
    private List<Tutti.Node.Seams.NetworkInterfaceInfo>? _interfaces;
    private SimulatedNetwork? _network;
    private Microsoft.Extensions.Time.Testing.FakeTimeProvider? _time;
    private string _meshName = "node";

    /// <summary>Puts the node on a shared simulated network and clock, under a name; call before first use.</summary>
    public TestNode OnNetwork(SimulatedNetwork network, Microsoft.Extensions.Time.Testing.FakeTimeProvider time, string name)
    {
        (_network, _time, _meshName) = (network, time, name);
        return this;
    }

    /// <summary>Makes the node a member of a factory, as creating or joining one will (038, 039).</summary>
    public TestNode JoinFactory(Tutti.Node.Factory.FactoryMembership membership)
    {
        Services.GetRequiredService<Tutti.Node.Factory.CurrentFactory>().Set(membership);
        return this;
    }

    private FakeSecretStore? _secrets;

    /// <summary>Uses this credential store, for example to keep a factory secret across a restart; call before first use.</summary>
    public TestNode WithSecrets(FakeSecretStore secrets)
    {
        _secrets = secrets;
        return this;
    }

    /// <summary>The node's fake credential store.</summary>
    public FakeSecretStore Secrets => Services.GetRequiredService<FakeSecretStore>();

    /// <summary>The network interfaces the node sees; call before the node is first used.</summary>
    public TestNode WithInterfaces(params Tutti.Node.Seams.NetworkInterfaceInfo[] interfaces)
    {
        _interfaces = [.. interfaces];
        return this;
    }

    /// <summary>Adds a configuration setting; call before the node is first used.</summary>
    /// <summary>
    /// Serves the node on a free loopback port over real HTTP, for a browser (L2-072 AC4), and returns its origin.
    /// The node only answers its own port (L2-047), so the port is its setting too.
    /// </summary>
    public string OnRealPort()
    {
        var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        probe.Start();
        var port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        WithSetting("Tutti:Web:Port", port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        UseKestrel();
        var origin = $"http://localhost:{port}";
        ClientOptions.BaseAddress = new Uri(origin);
        return origin;
    }

    public TestNode WithSetting(string key, string value)
    {
        _settings[key] = value;
        return this;
    }

    /// <summary>
    /// Puts a fake <c>claude</c> executable (and, unless <paramref name="withGit"/> is false, a fake <c>git</c>, so the node
    /// has <c>tool:git</c>, L2-022) on the fake PATH and probes it, so the worker can run jobs.
    /// </summary>
    public async Task InstallFakeAgentAsync(bool withGit = true)
    {
        var bin = Directory.CreateTempSubdirectory("tutti-bin-").FullName;
        File.WriteAllText(Path.Combine(bin, OperatingSystem.IsWindows() ? "claude.exe" : "claude"), "");
        if (withGit) File.WriteAllText(Path.Combine(bin, OperatingSystem.IsWindows() ? "git.exe" : "git"), "");
        Services.GetRequiredService<FakeEnvironment>().Variables["PATH"] = bin;
        await Services.GetRequiredService<Tutti.Node.Agents.AgentRegistry>().ProbeAllAsync(CancellationToken.None);
    }

    /// <summary>
    /// Moves the node's clock past each wait before a job's next attempt (L2-270). The clock stands still otherwise, so
    /// a client that waits for a job that fails would wait for ever.
    /// </summary>
    public void SkipRetryWaits()
    {
        var clock = Services.GetRequiredService<Microsoft.Extensions.Time.Testing.FakeTimeProvider>();
        Services.GetRequiredService<Tutti.Node.Ledger.LedgerStore>().JobChanged += job =>
        {
            if (job is { Status: Tutti.Node.Ledger.JobStatus.Queued, NotBefore: { } due } && due > clock.GetUtcNow())
                _ = Task.Run(() => { if (due > clock.GetUtcNow()) clock.SetUtcNow(due); });
        };
    }

    /// <summary>Polls until the condition holds (real time), for background work such as the job worker.</summary>
    public static async Task Eventually(Func<bool> condition, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Condition not met in time.");
            await Task.Delay(10);
        }
    }

    /// <summary>
    /// Polls until the condition holds, moving the shared fake clock on 20 ms per step, for background work that waits
    /// on node time, such as the claim window on a mesh (L2-023).
    /// </summary>
    public static async Task Eventually(Func<bool> condition, Microsoft.Extensions.Time.Testing.FakeTimeProvider time, int timeoutMs = 5000,
        TimeSpan? step = null)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Condition not met in time.");
            await Task.Delay(5);
            time.Advance(step ?? TimeSpan.FromMilliseconds(20));
        }
    }

    /// <summary>Keeps the jobs' checkouts in the data folder, as a real node does, so they survive a restart.</summary>
    public bool RealWorkspaces { get; set; }

    public string DataDirectory { get; }
    public string WebRoot { get; }
    public ListLoggerProvider Logs { get; } = new();
    public FakeProcessRunner WifiProcesses { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Tutti:Data:Directory", DataDirectory);
        // The installed service may point at a real checkout. Only publication fixtures opt in.
        builder.UseSetting("Tutti:Issues:Directory", Path.Combine(DataDirectory, "issues"));
        builder.UseSetting("Tutti:Issues:AutoPublish", "false");
        builder.UseSetting("Tutti:Logging:Console", "text"); // the JSON file is still written; test output stays readable
        builder.UseSetting("Tutti:Web:Root", WebRoot);
        builder.UseSetting("Tutti:Service:StopGrace", "00:00:00"); // disposing a node stops it at once (L2-041); a test may set a grace
        // Keep parallel hosts off the installed node's UDP ports. Transport tests supply their own routes.
        builder.UseSetting("Tutti:Telemetry:Listen", "off");
        builder.UseSetting("Tutti:Telemetry:Destination", "off");
        foreach (var (key, value) in _settings) builder.UseSetting(key, value);
        builder.ConfigureLogging(l => l.AddProvider(Logs));
        builder.ConfigureTestServices(services =>
        {
            services.AddTuttiFakes(_network, _meshName, _time);
            // Keep background telemetry probes independent of agent and checkout process scripts.
            services.AddSingleton(sp => new Tutti.Node.Settings.WifiReader(WifiProcesses,
                sp.GetRequiredService<Tutti.Node.Seams.INetworkInterfaces>()));
            if (RealWorkspaces)
                services.RemoveAll<Tutti.Node.Seams.IWorkspaceProvider>()
                    .AddSingleton<Tutti.Node.Seams.IWorkspaceProvider, Tutti.Node.Workspaces.WorkspaceProvider>();
            if (_secrets is not null)
                services.RemoveAll<FakeSecretStore>().AddSingleton(_secrets);
            if (_interfaces is not null)
                services.AddSingleton(new FakeNetworkInterfaces { Interfaces = _interfaces });
        });
    }

    /// <summary>Disposes the node as if its process were killed: running jobs stay Running here (L2-026 tests).</summary>
    public async Task KillAsync()
    {
        Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<Tutti.Node.Hosting.NodeShutdown>().Single().Abandon();
        await DisposeAsync();
    }

    public static string NewDataDirectory() => Directory.CreateTempSubdirectory("tutti-data-").FullName;
}
