using System.Net;
using System.Net.Sockets;

namespace ParallelChatServer.Infrastructure.Cors;

/// <summary>
/// Allows browser origins from localhost and RFC1918 private networks (LAN).
/// Intended for Development / university demos only.
/// </summary>
public static class LocalNetworkOriginMatcher
{
    public static bool IsAllowed(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin))
            return false;

        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
            return false;

        if (uri.Scheme is not "http" and not "https")
            return false;

        if (uri.Port is < 1 or > 65535)
            return false;

        var host = uri.Host;

        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            return true;

        if (!IPAddress.TryParse(host, out var ip))
            return false;

        if (IPAddress.IsLoopback(ip))
            return true;

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            return ip.IsIPv6LinkLocal || IsUniqueLocalIPv6(ip);

        return IsPrivateIPv4(ip);
    }

    private static bool IsPrivateIPv4(IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        return bytes[0] switch
        {
            10 => true,
            172 => bytes[1] is >= 16 and <= 31,
            192 => bytes[1] == 168,
            _ => false
        };
    }

    private static bool IsUniqueLocalIPv6(IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        return bytes[0] == 0xfd;
    }
}
