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

    // ---- TCP ----

    const string NoTcpStream = "TCP Stream does not exist", NoTcpServer = "TCP Server does not exist";

    static BlitzTcpStream TcpStream(BlitzRuntime runtime, int handle) => runtime.Handles.Get<BlitzTcpStream>(handle, NoTcpStream);
    static BlitzTcpServer TcpServer(BlitzRuntime runtime, int handle) => runtime.Handles.Get<BlitzTcpServer>(handle, NoTcpServer);

    static int Track(BlitzRuntime runtime, BlitzStream? stream)
    {
        if (stream is null) return 0;
        stream.Handle = runtime.Handles.Add(stream);
        return stream.Handle;
    }

    [BlitzCommand]
    public static int OpenTCPStream(BlitzRuntime runtime, string server, int server_port, int local_port = 0) =>
        Track(runtime, BlitzTcpStream.Open(server, server_port, local_port, runtime.Options.SocketBindAddress, State(runtime).Timeouts));

    [BlitzCommand]
    public static void CloseTCPStream(BlitzRuntime runtime, int tcp_stream)
    {
        var stream = TcpStream(runtime, tcp_stream);
        runtime.Handles.Remove(tcp_stream);
        stream.Dispose();
    }

    [BlitzCommand]
    public static int CreateTCPServer(BlitzRuntime runtime, int port)
    {
        var server = BlitzTcpServer.Create(port, runtime.Options.SocketBindAddress, State(runtime).Timeouts);
        return server is null ? 0 : runtime.Handles.Add(server);
    }

    /// <summary>Closes the server and the streams it accepted, whose handles then no longer exist.</summary>
    [BlitzCommand]
    public static void CloseTCPServer(BlitzRuntime runtime, int tcp_server)
    {
        var server = TcpServer(runtime, tcp_server);
        foreach (var stream in server.Accepted.ToArray()) runtime.Handles.Remove(stream.Handle);
        runtime.Handles.Remove(tcp_server);
        server.Dispose();
    }

    /// <summary>The next connection or 0; first lets the host handle its events, as Blitz3D's idle() (which may end the program).</summary>
    [BlitzCommand]
    public static int AcceptTCPStream(BlitzRuntime runtime, int tcp_server)
    {
        var server = TcpServer(runtime, tcp_server);
        runtime.Host.Delay(0);
        return Track(runtime, server.Accept());
    }

    [BlitzCommand] public static int TCPStreamIP(BlitzRuntime runtime, int tcp_stream) => TcpStream(runtime, tcp_stream).IP;
    [BlitzCommand] public static int TCPStreamPort(BlitzRuntime runtime, int tcp_stream) => TcpStream(runtime, tcp_stream).Port;

    // ---- UDP ----

    const string NoUdpStream = "UDP Stream does not exist";

    static BlitzUdpStream UdpStream(BlitzRuntime runtime, int handle) => runtime.Handles.Get<BlitzUdpStream>(handle, NoUdpStream);

    [BlitzCommand]
    public static int CreateUDPStream(BlitzRuntime runtime, int port = 0) =>
        Track(runtime, BlitzUdpStream.Create(port, runtime.Options.SocketBindAddress, State(runtime).Timeouts));

    [BlitzCommand]
    public static void CloseUDPStream(BlitzRuntime runtime, int udp_stream)
    {
        var stream = UdpStream(runtime, udp_stream);
        runtime.Handles.Remove(udp_stream);
        stream.Dispose();
    }

    /// <summary>Sends what was written as one datagram; with no port, to the stream's own port (as the help says).</summary>
    [BlitzCommand]
    public static void SendUDPMsg(BlitzRuntime runtime, int udp_stream, int dest_ip, int dest_port = 0) =>
        UdpStream(runtime, udp_stream).Send(dest_ip, dest_port);

    [BlitzCommand] public static int RecvUDPMsg(BlitzRuntime runtime, int udp_stream) => UdpStream(runtime, udp_stream).Receive();
    [BlitzCommand] public static int UDPStreamIP(BlitzRuntime runtime, int udp_stream) => UdpStream(runtime, udp_stream).IP;
    [BlitzCommand] public static int UDPStreamPort(BlitzRuntime runtime, int udp_stream) => UdpStream(runtime, udp_stream).Port;
    [BlitzCommand] public static int UDPMsgIP(BlitzRuntime runtime, int udp_stream) => UdpStream(runtime, udp_stream).MsgIP;
    [BlitzCommand] public static int UDPMsgPort(BlitzRuntime runtime, int udp_stream) => UdpStream(runtime, udp_stream).MsgPort;
}
