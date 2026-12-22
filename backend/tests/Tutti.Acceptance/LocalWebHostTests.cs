// Traces to: L2-042
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tutti.Acceptance.Support;
using Tutti.Node.Hosting;

namespace Tutti.Acceptance;

public sealed class LocalWebHostTests : IDisposable
{
    private readonly string _webRoot = Directory.CreateTempSubdirectory("tutti-web-").FullName;

    public LocalWebHostTests() =>
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), "<!doctype html><title>Tutti</title><app-root>shell</app-root>");

    public void Dispose() => Directory.Delete(_webRoot, recursive: true);

    private WebApplication BuildRealHost(int port, ListLoggerProvider? logs = null) =>
        NodeApp.Build(
            ["--Tutti:Telemetry:Listen=off", "--Tutti:Telemetry:Destination=off",
             $"--Tutti:Web:Port={port}", $"--Tutti:Web:Root={_webRoot}", $"--Tutti:Data:Directory={TestNode.NewDataDirectory()}"],
            builder =>
            {
                if (logs is not null) builder.Logging.AddProvider(logs);
                builder.Services.AddSingleton<Tutti.Node.Seams.INetworkInterfaces, Tutti.Testing.FakeNetworkInterfaces>();
                builder.Services.AddSingleton<Tutti.Node.Seams.ISecretStore, Tutti.Testing.FakeSecretStore>();
            });

    // L2-042 AC1: the node listens on loopback only, so the LAN address refuses connections.
    [Fact]
    public async Task Listens_on_loopback_only()
    {
        var port = Ports.FreeTcpPort();
        await using var app = BuildRealHost(port);
        await app.StartAsync();

        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
        Assert.NotEmpty(addresses);
        Assert.All(addresses, a => Assert.True(IsLoopback(new Uri(a).Host), a));

        using (var ok = new TcpClient()) await ok.ConnectAsync(IPAddress.Loopback, port);

        var lan = Ports.LanAddress();
        if (lan is not null)
        {
            using var remote = new TcpClient();
            var error = await Assert.ThrowsAnyAsync<SocketException>(() => remote.ConnectAsync(lan, port));
            Assert.Equal(SocketError.ConnectionRefused, error.SocketErrorCode);
        }
    }

    private static bool IsLoopback(string host) =>
        host == "localhost" || IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip);

    // L2-042 AC2: the app shell loads at / and for deep links; unknown API routes stay 404.
    [Theory]
    [InlineData("/")]
    [InlineData("/jobs/3f6c1f1e-0000-4000-8000-000000000001")]
    [InlineData("/settings")]
    public async Task Serves_the_app_shell_for_ui_routes(string path)
    {
        await using var factory = new TestNode();
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains(">shell</app-root>", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unknown_api_routes_are_404_not_the_shell()
    {
        await using var factory = new TestNode();
        var response = await factory.CreateClient().GetAsync("/api/no-such-thing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("app-root", await response.Content.ReadAsStringAsync());
    }

    // L2-042 AC3: Tutti:Web:Port chooses the port, and the URL is logged.
    [Fact]
    public async Task Uses_the_configured_port_and_logs_the_url()
    {
        var port = Ports.FreeTcpPort();
        var logs = new ListLoggerProvider();
        await using var app = BuildRealHost(port, logs);

        Assert.True(await NodeApp.TryStartAsync(app));

        Assert.Contains(logs.Messages, m => m.Contains($"http://localhost:{port}/"));
    }

    // L2-042 AC3: a port in use fails start-up with a clear message naming the setting.
    [Fact]
    public async Task Port_in_use_fails_with_a_clear_message()
    {
        var busy = new TcpListener(IPAddress.Loopback, 0);
        busy.Start();
        try
        {
            var port = ((IPEndPoint)busy.LocalEndpoint).Port;
            var logs = new ListLoggerProvider();
            await using var app = BuildRealHost(port, logs);

            Assert.False(await NodeApp.TryStartAsync(app));

            Assert.Contains(logs.Messages, m => m.StartsWith("Critical:") && m.Contains($"Port {port} is in use") && m.Contains("Tutti:Web:Port"));
        }
        finally
        {
            busy.Stop();
        }
    }
}
