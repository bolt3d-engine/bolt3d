using System.Net;
using System.Net.Sockets;

namespace Bolt.Blitz;

/// <summary>IPv4 addresses the way Blitz3D passes them: as an <see cref="int"/> of the four bytes, first byte highest.</summary>
internal static class Ipv4
{
    public static int ToInt(IPAddress address)
    {
        Span<byte> bytes = stackalloc byte[4];
        address.TryWriteBytes(bytes, out _);
        return (bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3];
    }

    public static IPAddress ToAddress(int ip) =>
        new([(byte)(ip >> 24), (byte)(ip >> 16), (byte)(ip >> 8), (byte)ip]);

    public static string Dotted(int ip) => $"{(ip >> 24) & 255}.{(ip >> 16) & 255}.{(ip >> 8) & 255}.{ip & 255}";

    /// <summary>Blitz3D keeps a port in 16 bits (htons of the int).</summary>
    public static int PortOf(int port) => port & 0xFFFF;

    /// <summary>The forms inet_addr takes (1.2.3.4, 127.1, hex and octal parts); IPv6 text is not dotted.</summary>
    public static bool TryParseDotted(string text, out IPAddress address)
    {
        if (IPAddress.TryParse(text, out var parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
        {
            address = parsed;
            return true;
        }
        address = IPAddress.None;
        return false;
    }

    /// <summary>The IPv4 addresses of the name in system order; "" is this machine, "localhost" is 127.0.0.1; a failed lookup is empty.</summary>
    public static IReadOnlyList<IPAddress> Lookup(string host)
    {
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return [IPAddress.Loopback];
        try
        {
            var all = Dns.GetHostAddresses(host.Length == 0 ? Dns.GetHostName() : host);
            return all.Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToList();
        }
        catch (Exception e) when (e is SocketException or ArgumentException)
        {
            return [];
        }
    }
}
