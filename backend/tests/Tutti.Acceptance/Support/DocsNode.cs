using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Testing;

namespace Tutti.Acceptance.Support;

/// <summary>
/// The test node of the client API docs (L2-084 to L2-088): a node with a fake agent, behind the real gateway with a
/// certificate for <c>localhost</c> from a test authority, as a client program meets Tutti. <see cref="CaFile"/> is the
/// authority as <c>tutti-ca.pem</c>, for <c>TUTTI_CA_CERT</c> and its kind.
/// </summary>
public sealed class DocsNode : IAsyncDisposable
{
    private Process? _gateway;

    public TestNode Node { get; } = new();

    public TestAuthority Authority { get; } = new("Tutti Test CA");

    /// <summary>A folder of its own, holding the authority and the server certificate.</summary>
    public string Folder { get; } = Directory.CreateTempSubdirectory("tutti-docs-").FullName;

    /// <summary>The gateway's address, <c>https://localhost:&lt;port&gt;</c>.</summary>
    public string Url { get; private set; } = "";

    /// <summary>The node's own address, behind the gateway.</summary>
    public string NodeUrl { get; private set; } = "";

    public string CaFile => Path.Combine(Folder, "tutti-ca.pem");

    public FakeAgentRunner Agent => Node.Services.GetRequiredService<FakeAgentRunner>();

    public static async Task<DocsNode> StartAsync(string certificateFor = "localhost")
    {
        var docs = new DocsNode();
        try
        {
            docs.NodeUrl = docs.Node.OnRealPort();
            await docs.Node.InstallFakeAgentAsync();
            docs.Node.SkipRetryWaits();
            docs.Authority.Write(docs.Folder, "tutti-ca.pem");
            var (certificate, key) = docs.Authority.WriteServer(certificateFor, docs.Folder);
            await docs.StartGatewayAsync(certificate, key);
            return docs;
        }
        catch
        {
            await docs.DisposeAsync();
            throw;
        }
    }

    private async Task StartGatewayAsync(string certificate, string key)
    {
        var start = new ProcessStartInfo("node")
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
        };
        foreach (var argument in new[] { Path.Combine(RepoRoot(), "backend", "tests", "Tutti.Acceptance", "Support", "docs-gateway.mjs"), NodeUrl, certificate, key })
            start.ArgumentList.Add(argument);
        _gateway = Process.Start(start) ?? throw new InvalidOperationException("node did not start.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (await _gateway.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
        {
            if (!line.StartsWith('{')) continue;
            Url = JsonDocument.Parse(line).RootElement.GetProperty("url").GetString()!;
            return;
        }
        throw new InvalidOperationException($"The gateway ended before it listened: {await _gateway.StandardError.ReadToEndAsync()}");
    }

    /// <summary>A client token and its id, made by the owner.</summary>
    public Task<(string Token, Guid Id)> TokenAsync(string name) => JobEventStreamTests.TokenAsync(Node, name);

    /// <summary>
    /// An HTTP client for the gateway that trusts the test authority, as a client program given <c>tutti-ca.pem</c> does,
    /// and sends <paramref name="token"/> if one is given.
    /// </summary>
    public HttpClient Client(string? token = null)
    {
        var handler = new SocketsHttpHandler
        {
            SslOptions = { RemoteCertificateValidationCallback = Tutti.Cli.Authorities.Trusting(Authority.Certificate) },
        };
        var http = new HttpClient(handler) { BaseAddress = new Uri(Url), Timeout = TimeSpan.FromSeconds(30) };
        if (token is not null) http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    /// <summary>The repository's root: the folder with <c>backend</c> and <c>docs</c>.</summary>
    public static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "backend")) && Directory.Exists(Path.Combine(dir.FullName, "docs")))
                return dir.FullName;
        throw new InvalidOperationException("The repository root (with backend and docs) was not found.");
    }

    public async ValueTask DisposeAsync()
    {
        if (_gateway is { HasExited: false })
        {
            _gateway.StandardInput.Close();
            if (!_gateway.WaitForExit(5000)) _gateway.Kill(entireProcessTree: true);
        }
        _gateway?.Dispose();
        await Node.DisposeAsync();
        Authority.Dispose();
        try { Directory.Delete(Folder, recursive: true); } catch (IOException) { }
    }
}
