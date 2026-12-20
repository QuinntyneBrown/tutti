using System.Net;
using System.Net.Sockets;

namespace Tutti.Node.Callbacks;

/// <summary>
/// Where a callback may go (L2-073): this computer or the home network. That is a loopback, private (RFC 1918),
/// link-local or IPv6 unique-local address, <c>localhost</c>, or a <c>.local</c> name, whose addresses are checked
/// again when the callback is sent.
/// </summary>
public static class CallbackAddress
{
    public const int MaxUrl = 2048;
    public const string NotLocal = "callback-url-not-local";

    /// <summary>Null when <paramref name="url"/> may be a callback's address; otherwise what is wrong and, for a public address, its code.</summary>
    public static (string Message, string? Code)? Check(string url)
    {
        if (url.Length > MaxUrl) return ($"Use at most {MaxUrl} characters.", null);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || string.IsNullOrEmpty(uri.Host))
            return ("Use an http or https address.", null);
        if (!string.IsNullOrEmpty(uri.UserInfo)) return ("Leave out a user name and password.", null);
        return IsLocalHost(uri) ? null
            : ("Use an address on this computer or the home network: a loopback, private, link-local or unique-local address, or a .local name.", NotLocal);
    }

    /// <summary>Whether the address's host is a local IP address, <c>localhost</c> or a <c>.local</c> name.</summary>
    public static bool IsLocalHost(Uri uri)
    {
        var host = uri.IdnHost.Trim('[', ']');
        if (IPAddress.TryParse(host, out var ip)) return IsLocal(ip);
        return IsLocalName(host);
    }

    public static bool IsLocalName(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || (host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) && host.Length > ".local".Length);

    /// <summary>Loopback, 10/8, 172.16/12, 192.168/16, 169.254/16, ::1, fe80::/10 or fc00::/7.</summary>
    public static bool IsLocal(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return true;
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
        }
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return address.IsIPv6LinkLocal || address.IsIPv6UniqueLocal;
        return false;
    }
}
