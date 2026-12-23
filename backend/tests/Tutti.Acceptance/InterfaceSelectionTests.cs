// Traces to: L2-010
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Tutti.Acceptance.Support;
using Tutti.Node.Mesh;
using Tutti.Node.Seams;
using Tutti.Testing;

namespace Tutti.Acceptance;

public class InterfaceSelectionTests
{
    private static readonly NetworkInterfaceInfo WiFi = FakeNetworkInterfaces.WiFi;
    private static readonly NetworkInterfaceInfo Docker = new("docker0", "Docker bridge", "docker0", InterfaceKind.Ethernet, true, true, IPAddress.Parse("172.17.0.1"), 5);
    private static readonly NetworkInterfaceInfo Wsl = new("vEthernet (WSL (Hyper-V firewall))", "Hyper-V Virtual Ethernet Adapter", "{wsl}", InterfaceKind.Ethernet, true, true, IPAddress.Parse("172.29.16.1"), 41);
    private static readonly NetworkInterfaceInfo Vpn = new("Tailscale", "Tailscale Tunnel", "{ts}", InterfaceKind.Other, true, true, IPAddress.Parse("100.101.102.103"), 9);
    private static readonly NetworkInterfaceInfo Loopback = new("Loopback Pseudo-Interface 1", "Software Loopback Interface 1", "{lo}", InterfaceKind.Loopback, true, true, IPAddress.Loopback, 1);
    private static readonly NetworkInterfaceInfo Ethernet = new("Ethernet", "Realtek PCIe GbE Family Controller", "{eth}", InterfaceKind.Ethernet, true, true, IPAddress.Parse("192.168.1.30"), 7);

    private static async Task<JsonElement> Mesh(TestNode node) =>
        (await node.CreateClient().GetFromJsonAsync<JsonElement>("/api/health")).GetProperty("mesh");

    // L2-010 AC1: Wi-Fi and a Docker bridge: the node joins on Wi-Fi only and logs the choice.
    [Fact]
    public async Task With_wifi_and_a_docker_bridge_the_node_chooses_wifi_and_logs_it()
    {
        await using var node = new TestNode().WithInterfaces(WiFi, Docker, Wsl, Vpn, Loopback);

        var mesh = await Mesh(node);

        Assert.Equal("connected", mesh.GetProperty("mode").GetString());
        var chosen = mesh.GetProperty("interfaces").EnumerateArray().ToList();
        Assert.Single(chosen);
        Assert.Equal("Wi-Fi", chosen[0].GetProperty("name").GetString());
        Assert.Equal("192.168.1.20", chosen[0].GetProperty("address").GetString());
        Assert.Contains(node.Logs.Messages, m => m.Contains("Wi-Fi") && m.Contains("192.168.1.20"));
    }

    // L2-010 AC2: a configured interface that does not exist is logged and reported, and the API keeps running.
    [Fact]
    public async Task A_missing_configured_interface_is_reported_and_the_api_keeps_running()
    {
        await using var node = new TestNode().WithInterfaces(WiFi, Docker).WithSetting("Tutti:Mesh:Interface", "eth9");

        var health = await node.CreateClient().GetAsync("/api/health");
        var body = await health.Content.ReadFromJsonAsync<JsonElement>();
        var mesh = body.GetProperty("mesh");

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("degraded", body.GetProperty("status").GetString());
        Assert.Equal("interface-not-found", mesh.GetProperty("mode").GetString());
        Assert.Equal("Network interface not found", mesh.GetProperty("error").GetString());
        Assert.Empty(mesh.GetProperty("interfaces").EnumerateArray());
        Assert.Contains(node.Logs.Messages, m => m.StartsWith("Error:") && m.Contains("eth9") && m.Contains("Wi-Fi"));
        Assert.Equal(HttpStatusCode.OK, (await node.CreateClient().GetAsync("/api/ping")).StatusCode);
    }

    // L2-010 AC4
    [Fact]
    public async Task A_disconnected_pinned_adapter_with_a_stale_address_keeps_the_API_available()
    {
        var down = WiFi with { IsUp = false };
        await using var node = new TestNode().WithInterfaces(down, Ethernet).WithSetting("Tutti:Mesh:Interface", WiFi.Name);

        var mesh = await Mesh(node);

        Assert.Equal("interface-not-found", mesh.GetProperty("mode").GetString());
        Assert.Empty(mesh.GetProperty("interfaces").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, (await node.CreateClient().GetAsync("/api/ping")).StatusCode);
    }

    // L2-010 AC4
    [Fact]
    public void A_pinned_adapter_can_disappear_and_return_with_a_new_address()
    {
        var missing = InterfaceSelector.Select([Ethernet], WiFi.Id);
        Assert.Equal(MeshModes.InterfaceNotFound, missing.Mode);
        Assert.Empty(missing.Interfaces);

        var restored = WiFi with { IPv4 = IPAddress.Parse("192.168.1.42") };
        var selection = InterfaceSelector.Select([Ethernet, restored], WiFi.Id);
        Assert.Equal(MeshModes.Connected, selection.Mode);
        Assert.Equal(restored.IPv4, Assert.Single(selection.Interfaces).Address);
    }

    // L2-010 AC3: with no usable interface the node runs isolated.
    [Fact]
    public async Task With_no_usable_interface_the_node_runs_isolated()
    {
        var down = WiFi with { IsUp = false };
        var ipv6Only = Ethernet with { IPv4 = null };
        await using var node = new TestNode().WithInterfaces(down, ipv6Only, Loopback, Docker);

        var mesh = await Mesh(node);

        Assert.Equal("isolated", mesh.GetProperty("mode").GetString());
        Assert.Contains(node.Logs.Messages, m => m.Contains("isolated"));
    }

    // L2-010: the selection rules, one case each.
    [Fact]
    public void The_selector_keeps_usable_physical_interfaces_and_honours_the_configured_name()
    {
        static string[] Names(InterfaceSelection s) => s.Interfaces.Select(i => i.Name).ToArray();

        Assert.Equal(["Wi-Fi", "Ethernet"], Names(InterfaceSelector.Select([WiFi, Ethernet, Docker, Wsl, Vpn, Loopback], null)));
        Assert.Empty(Names(InterfaceSelector.Select([WiFi with { SupportsMulticast = false }], null)));
        Assert.Empty(Names(InterfaceSelector.Select([Ethernet with { Kind = InterfaceKind.Tunnel, Name = "wg0" }], null)));

        // A configured name wins, even for an interface that looks virtual, and matches name or ID ignoring case.
        var pinned = InterfaceSelector.Select([WiFi, Docker], "DOCKER0");
        Assert.Equal(MeshModes.Connected, pinned.Mode);
        Assert.Equal(["docker0"], Names(pinned));
        Assert.Equal(["Wi-Fi"], Names(InterfaceSelector.Select([WiFi, Docker], "{wifi}")));
        Assert.Equal(MeshModes.InterfaceNotFound, InterfaceSelector.Select([WiFi], "eth9").Mode);

        foreach (var nic in new[] { Docker, Wsl, Vpn })
            Assert.True(InterfaceSelector.IsVirtual(nic), nic.Name);
        foreach (var nic in new[] { WiFi, Ethernet })
            Assert.False(InterfaceSelector.IsVirtual(nic), nic.Name);
    }
}
