namespace Bolt.Blitz;

/// <summary>Blitz3D's TCP and UDP commands (bbsockets.cpp).</summary>
[BlitzCommands]
public static class SocketCommands
{
    static SocketState State(BlitzRuntime r) => r.State<SocketState>();

    [BlitzCommand] public static string DottedIP(int IP) => Ipv4.Dotted(IP);

    [BlitzCommand]
    public static int CountHostIPs(BlitzRuntime runtime, string host_name)
    {
        var ips = State(runtime).HostIps;
        ips.Clear();
        ips.AddRange(Ipv4.Lookup(host_name).Select(Ipv4.ToInt));
        return ips.Count;
    }

    [BlitzCommand]
    public static int HostIP(BlitzRuntime runtime, int host_index)
    {
        var ips = State(runtime).HostIps;
        if (host_index < 1 || host_index > ips.Count) throw new BlitzRuntimeException("Host index out of range");
        return ips[host_index - 1];
    }

    [BlitzCommand]
    public static void TCPTimeouts(BlitzRuntime runtime, int read_millis, int accept_millis)
    {
        var t = State(runtime).Timeouts;
        t.ReadMillis = read_millis;
        t.AcceptMillis = accept_millis;
    }

    [BlitzCommand] public static void UDPTimeouts(BlitzRuntime runtime, int recv_timeout) => State(runtime).Timeouts.RecvMillis = recv_timeout;
}
