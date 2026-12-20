using System.Net.NetworkInformation;
using System.Net.Sockets;
using Tutti.Node.Seams;

namespace Tutti.Node.Adapters;

/// <summary>The real <see cref="INetworkInterfaces"/>: the operating system's interface list (L2-010).</summary>
public sealed class SystemNetworkInterfaces : INetworkInterfaces
{
    public IReadOnlyList<NetworkInterfaceInfo> List()
    {
        RealWorldGuard.Check("the network interface list");
        return NetworkInterface.GetAllNetworkInterfaces().Select(Map).ToList();
    }

    private static NetworkInterfaceInfo Map(NetworkInterface nic)
    {
        var ipv4 = nic.Supports(NetworkInterfaceComponent.IPv4) ? nic.GetIPProperties() : null;
        var address = ipv4?.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address;
        var index = 0;
        try { index = ipv4?.GetIPv4Properties()?.Index ?? 0; }
        catch (NetworkInformationException) { }
        catch (PlatformNotSupportedException) { }

        var kind = nic.NetworkInterfaceType switch
        {
            NetworkInterfaceType.Loopback => InterfaceKind.Loopback,
            NetworkInterfaceType.Wireless80211 => InterfaceKind.Wireless,
            NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp => InterfaceKind.Tunnel,
            NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT
                or NetworkInterfaceType.FastEthernetFx or NetworkInterfaceType.Ethernet3Megabit => InterfaceKind.Ethernet,
            _ => InterfaceKind.Other,
        };
        return new NetworkInterfaceInfo(nic.Name, nic.Description, nic.Id, kind,
            nic.OperationalStatus == OperationalStatus.Up, nic.SupportsMulticast, address, index);
    }
}
