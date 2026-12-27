// Traces to: L2-076 (AC1, AC2, AC3, AC6, AC7: the Network section's owner routes and requests the gateway marks as from the home network), L2-047 (no UI session from the home network), L2-060 AC3
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tutti.Acceptance.Support;
using Tutti.Node.Seams;
using Tutti.Testing;
using static Tutti.Acceptance.JobEventStreamTests;

namespace Tutti.Acceptance;

public class HomeNetworkTests
{
    private static readonly NetworkInterfaceInfo Vpn = new("utun3", "utun3", "utun3", InterfaceKind.Tunnel, true, false, IPAddress.Parse("100.64.0.2"), 20);
    private static readonly NetworkInterfaceInfo Bridge = new("bridge100", "bridge100", "bridge100", InterfaceKind.Ethernet, true, true, IPAddress.Parse("192.168.64.1"), 21);
    private static readonly NetworkInterfaceInfo WiFi = new("en0", "en0", "en0", InterfaceKind.Ethernet, true, true, IPAddress.Parse("192.168.1.24"), 14);
    private static readonly NetworkInterfaceInfo Loopback = new("lo0", "lo0", "lo0", InterfaceKind.Loopback, true, true, IPAddress.Loopback, 1);

    /// <summary>This Mac: named Quinns-Mac, on the Wi-Fi "Harbour Labs 5G" (null: the name is not known), its own commands faked.</summary>
    private static TestNode Mac(string? wifi = "Harbour Labs 5G", string localHostName = "Quinns-Mac", params NetworkInterfaceInfo[] interfaces)
    {
        var node = new TestNode().WithInterfaces(interfaces.Length > 0 ? interfaces : [Vpn, Bridge, WiFi, Loopback]);
        var ssid = interfaces.Length == 0 || interfaces.Contains(WiFi) ? wifi : null;
        node.Services.GetRequiredService<FakeProcessRunner>().Script = (spec, _) => Task.FromResult(Path.GetFileName(spec.FileName) switch
        {
            "scutil" when spec.Arguments.SequenceEqual(["--get", "LocalHostName"]) => FakeProcessRunner.Exit(0, localHostName),
            "netsh" when spec.Arguments.SequenceEqual(["wlan", "show", "interfaces"]) =>
                FakeProcessRunner.Exit(0, $"    SSID : {ssid ?? "<redacted>"}"),
            "iwgetid" when spec.Arguments.SequenceEqual(["-r"]) => FakeProcessRunner.Exit(0, ssid ?? ""),
            "nmcli" => FakeProcessRunner.Exit(0),
            "ipconfig" when spec.Arguments.SequenceEqual(["getsummary", "en0"]) && wifi is not null =>
                FakeProcessRunner.Exit(0, "<dictionary> {", "  InterfaceType : WiFi", $"  SSID : {wifi}", "}"),
            "ipconfig" => FakeProcessRunner.Exit(0, "<dictionary> {", "  InterfaceType : WiFi", "  SSID : <redacted>", "}"),
            _ => FakeProcessRunner.Exit(0, "fake 1.0.0"),
        });
        return node;
    }

    [Theory]
    [InlineData("Harbour Labs 5G")]
    [InlineData(null)]
    public async Task Network_fixture_uses_the_same_wifi_on_each_host(string? wifi)
    {
        await using var node = Mac(wifi);
        var reader = new Tutti.Node.Settings.WifiReader(node.Services.GetRequiredService<FakeProcessRunner>(),
            node.Services.GetRequiredService<INetworkInterfaces>());
        foreach (var platform in new[] { Tutti.Node.Settings.WifiPlatform.Windows, Tutti.Node.Settings.WifiPlatform.MacOS,
                     Tutti.Node.Settings.WifiPlatform.Linux })
            Assert.Equal(wifi, await reader.ReadAsync(platform, default));
    }

    /// <summary>A device on the home network, as the gateway passes its requests on (L2-076): marked, with its address.</summary>
    private static HttpClient Device(TestNode node, string? token = null, string address = "192.168.1.50")
    {
        var http = node.CreateClient();
        http.DefaultRequestHeaders.Add("Tutti-Network", "home");
        http.DefaultRequestHeaders.Add("X-Forwarded-For", address);
        if (token is not null) http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    private static async Task<JsonElement> Network(HttpClient owner) => await owner.GetFromJsonAsync<JsonElement>("/api/node/network");

    /// <summary>Not known: the node leaves a null out of its JSON.</summary>
    private static bool Unknown(JsonElement body, string name) => !body.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null;

    // L2-076 AC7, AC2: the address client programs use, its fallback, the Wi-Fi's name, and the switch, off until the owner turns it on.
    [Fact]
    public async Task The_network_section_reads_the_address_and_home_network_access_starts_off()
    {
        await using var node = Mac();
        var owner = await node.CreateSessionClientAsync();

        var network = await Network(owner);

        Assert.Equal("quinns-mac.local", network.GetProperty("hostname").GetString());
        Assert.Equal("192.168.1.24", network.GetProperty("address").GetString());
        Assert.Equal(7443, network.GetProperty("port").GetInt32());
        Assert.Equal("Harbour Labs 5G", network.GetProperty("wifi").GetString());
        Assert.False(network.GetProperty("homeNetwork").GetBoolean());
        Assert.False(File.Exists(Path.Combine(node.DataDirectory, "home-network.json")));
    }

    // L2-076 AC7: "on your home network" when the Wi-Fi's name is not known; "No address yet" without a network.
    [Fact]
    public async Task Without_a_network_there_is_no_address_and_an_unknown_wifi_has_no_name()
    {
        await using var hidden = Mac(wifi: null);
        Assert.True(Unknown(await Network(await hidden.CreateSessionClientAsync()), "wifi"));

        await using var offline = Mac(interfaces: [Vpn, Loopback]);
        var network = await Network(await offline.CreateSessionClientAsync());
        Assert.True(Unknown(network, "address"));
        Assert.True(Unknown(network, "wifi"));
        Assert.Equal("quinns-mac.local", network.GetProperty("hostname").GetString());

        await using var nameless = Mac(localHostName: "not a host name!");
        Assert.True(Unknown(await Network(await nameless.CreateSessionClientAsync()), "hostname"));
    }

    // L2-076 AC7: the owner turns the switch on and off; the node keeps it where the gateway reads it.
    [Fact]
    public async Task Turning_home_network_access_on_and_off_is_kept_where_the_gateway_reads_it()
    {
        await using var node = Mac();
        var owner = await node.CreateSessionClientAsync();
        var file = Path.Combine(node.DataDirectory, "home-network.json");

        var on = await owner.PutAsJsonAsync("/api/node/network", new { homeNetwork = true });
        Assert.Equal(HttpStatusCode.OK, on.StatusCode);
        Assert.True((await on.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("homeNetwork").GetBoolean());
        Assert.True(JsonDocument.Parse(File.ReadAllText(file)).RootElement.GetProperty("homeNetwork").GetBoolean());
        Assert.True((await Network(owner)).GetProperty("homeNetwork").GetBoolean());
        Assert.Contains(node.Logs.Messages, m => m.Contains("Home network access turned on"));

        var off = await owner.PutAsJsonAsync("/api/node/network", new { homeNetwork = false });
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.False(JsonDocument.Parse(File.ReadAllText(file)).RootElement.GetProperty("homeNetwork").GetBoolean());
        Assert.False((await Network(owner)).GetProperty("homeNetwork").GetBoolean());
    }

    [Fact]
    public async Task The_switch_takes_only_true_or_false()
    {
        await using var node = Mac();
        var owner = await node.CreateSessionClientAsync();

        foreach (var body in new object[] { new { homeNetwork = "yes" }, new { homeNetwork = true, internet = true }, new { } })
        {
            var response = await owner.PutAsJsonAsync("/api/node/network", body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        var errors = (await (await owner.PutAsJsonAsync("/api/node/network", new { homeNetwork = true, internet = true }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("internet", out _));
        Assert.False(File.Exists(Path.Combine(node.DataDirectory, "home-network.json")));
    }

    // L2-076: GET and PUT /api/node/network are owner routes.
    [Fact]
    public async Task Only_the_owner_reads_or_changes_the_network_settings()
    {
        await using var node = Mac();
        var (token, _) = await TokenAsync(node, "Kitchen tablet");

        Assert.Equal(HttpStatusCode.Forbidden, (await Bearer(node, token).GetAsync("/api/node/network")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Bearer(node, token).PutAsJsonAsync("/api/node/network", new { homeNetwork = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await node.CreateClient().GetAsync("/api/node/network")).StatusCode);
        Assert.False(File.Exists(Path.Combine(node.DataDirectory, "home-network.json")));
    }

    // L2-076 AC1: a phone on the Wi-Fi, through the gateway, with a valid token.
    [Fact]
    public async Task A_device_on_the_home_network_sends_and_reads_a_job_with_its_token()
    {
        await using var node = Mac();
        var (token, _) = await TokenAsync(node, "Kitchen tablet");
        var phone = Device(node, token);

        var client = await phone.GetAsync("/api/client");
        Assert.Equal(HttpStatusCode.OK, client.StatusCode);
        Assert.Equal("Kitchen tablet", (await client.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString());

        var id = await SubmitAsync(phone);
        var job = await phone.GetAsync($"/api/jobs/{id}");
        Assert.Equal(HttpStatusCode.OK, job.StatusCode);
        Assert.False(client.Headers.Contains("Set-Cookie"));
    }

    // L2-076 AC3, AC6, L2-047: no token, no way in; the owner's session never answers the home network.
    [Fact]
    public async Task Without_a_token_the_home_network_gets_401_and_never_a_session()
    {
        await using var node = Mac();

        var noToken = await Device(node).GetAsync("/api/jobs");
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        Assert.Contains(noToken.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");

        // Only the page that asks for a pairing code (L2-304).
        var app = await Device(node).GetAsync("/");
        Assert.Contains("content=\"new\"", await app.Content.ReadAsStringAsync());
        var session = await Device(node).GetAsync("/api/session");
        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);

        // The owner's own cookie and CSRF token, claiming to come from this computer: still the home network (AC6).
        var stolen = await node.CreateSessionClientAsync();
        stolen.DefaultRequestHeaders.Add("Tutti-Network", "home");
        stolen.DefaultRequestHeaders.Add("X-Forwarded-For", "127.0.0.1");
        Assert.Equal(HttpStatusCode.Unauthorized, (await stolen.GetAsync("/api/jobs")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stolen.PutAsJsonAsync("/api/node/network", new { homeNetwork = true })).StatusCode);

        foreach (var response in new[] { noToken, app, session })
            Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.False(File.Exists(Path.Combine(node.DataDirectory, "home-network.json")));
    }

    // L2-076: with a token, the home network still reaches only the client routes.
    [Fact]
    public async Task With_a_token_the_home_network_never_reaches_an_owner_route()
    {
        await using var node = Mac();
        var (token, _) = await TokenAsync(node, "Kitchen tablet");
        var phone = Device(node, token);

        foreach (var path in new[] { "/api/node/network", "/api/client-tokens", "/api/session", "/api/node/settings" })
            Assert.Equal(HttpStatusCode.Forbidden, (await phone.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await phone.GetAsync("/")).StatusCode);
    }

    // L2-060 AC3: failed tokens lock out the device that sent them, not every device behind the gateway.
    [Fact]
    public async Task Failed_tokens_lock_out_only_the_device_that_sent_them()
    {
        await using var node = Mac();
        var (token, _) = await TokenAsync(node, "Kitchen tablet");
        var bad = Device(node, "tutti_" + new string('x', 43));

        for (var i = 0; i < 10; i++) Assert.Equal(HttpStatusCode.Unauthorized, (await bad.GetAsync("/api/client")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Device(node, token).GetAsync("/api/client")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Device(node, token, "192.168.1.51").GetAsync("/api/client")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Bearer(node, token).GetAsync("/api/client")).StatusCode);
    }
}
