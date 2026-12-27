// Traces to: L2-266 (AC1, AC3: content types and cache headers; AC11: from the home network)
using System.Net;
using Tutti.Acceptance.Support;

namespace Tutti.Acceptance;

public sealed class InstallableAppTests : IAsyncDisposable
{
    private readonly TestNode _node = new();

    public InstallableAppTests()
    {
        Directory.CreateDirectory(Path.Combine(_node.WebRoot, "icons"));
        File.WriteAllText(Path.Combine(_node.WebRoot, "manifest.webmanifest"), "{}");
        File.WriteAllText(Path.Combine(_node.WebRoot, "sw.js"), "");
        File.WriteAllText(Path.Combine(_node.WebRoot, "icons", "icon-192.png"), "");
        File.WriteAllText(Path.Combine(_node.WebRoot, "main.js"), "");
    }

    public async ValueTask DisposeAsync() => await _node.DisposeAsync();

    [Theory]
    [InlineData("/manifest.webmanifest", "application/manifest+json", "no-cache")]
    [InlineData("/sw.js", "text/javascript", "no-cache")]
    [InlineData("/icons/icon-192.png", "image/png", null)]
    [InlineData("/main.js", "text/javascript", null)]
    public async Task The_node_serves_the_app_files_with_their_content_type_and_cache_header(string path, string type, string? cache)
    {
        var response = await _node.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(type, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(cache, response.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("/manifest.webmanifest")]
    [InlineData("/sw.js")]
    [InlineData("/icons/icon-192.png")]
    public async Task A_device_on_the_home_network_gets_it_as_a_tablet_but_not_with_a_client_token(string path)
    {
        var device = _node.CreateClient();
        device.DefaultRequestHeaders.Add("Tutti-Network", "home");
        Assert.Equal(HttpStatusCode.OK, (await device.GetAsync(path)).StatusCode);

        device.DefaultRequestHeaders.Add("Authorization", "Bearer tutti_x");
        Assert.Equal(HttpStatusCode.Forbidden, (await device.GetAsync(path)).StatusCode);
    }
}
