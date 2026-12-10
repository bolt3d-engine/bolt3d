using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Bolt.Blitz.Tests.Conformance;
using Bolt.Blitz.Tests.Net;

namespace Bolt.Blitz.Tests.Commands;

[Collection(BlitzProgramsCollection.Name)]
public sealed class SocketCommandsTests
{
    /// <summary>The error's own text, without the "m.bb(line): " in front, is exactly <paramref name="expected"/> (so "Stream
    /// does not exist" is told apart from "TCP Stream does not exist" and "UDP Stream does not exist").</summary>
    static void AssertError(string expected, BlitzRuntimeException error) =>
        Assert.Equal(expected, Regex.Replace(error.Message, @"^m\.bb\(\d+\): ", ""));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DottedIP_formats(bool debug) =>
        Assert.Equal("127.0.0.1\n255.255.255.255\n",
            BlitzRun.LoopbackOutput("Print DottedIP(2130706433)\nPrint DottedIP(-1)\n", debug));

    [Fact]
    public void Localhost_has_one_address() =>
        Assert.Equal("1\n127.0.0.1\n",
            BlitzRun.LoopbackOutput("n = CountHostIPs(\"localhost\")\nPrint n\nPrint DottedIP(HostIP(1))\n"));

    [Theory]
    [InlineData("Print HostIP(1)", true)]
    [InlineData("Print HostIP(1)", false)]
    [InlineData("n = CountHostIPs(\"localhost\") : Print HostIP(0)", true)]
    [InlineData("n = CountHostIPs(\"localhost\") : Print HostIP(2)", false)]
    public void HostIP_out_of_range_fails_in_both_modes(string source, bool debug) =>
        AssertError("Host index out of range", BlitzRun.LoopbackFails(source + "\n", debug));

    [Fact]
    public void An_ipv6_name_has_no_ipv4_address() =>
        Assert.Equal("0\n", BlitzRun.LoopbackOutput("Print CountHostIPs(\"::1\")\n"));

    [Fact]
    public void Timeouts_commands_run() =>
        Assert.Equal("ok\n", BlitzRun.LoopbackOutput("TCPTimeouts 500, 100\nUDPTimeouts 50\nPrint \"ok\"\n"));

    // ---- TCP ----

    /// <summary>A program's start: a server on <paramref name="p"/>, a client c connected to it and the server's stream s.
    /// The accept waits up to 2 s so a slow connect cannot make s 0.</summary>
    static string Pair(int p) =>
        $"TCPTimeouts 10000, 2000\nsrv = CreateTCPServer({p})\nc = OpenTCPStream(\"127.0.0.1\", {p})\ns = AcceptTCPStream(srv)\n";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Every_value_crosses_a_tcp_stream(bool debug) =>
        Assert.Equal("200\n65534\n-5\n1.5\nhi\nline\n", BlitzRun.LoopbackOutput(Pair(LoopbackSockets.FreePort()) + """
            WriteByte c,200 : WriteShort c,-2 : WriteInt c,-5 : WriteFloat c,1.5 : WriteString c,"hi" : WriteLine c,"line"
            Print ReadByte(s)
            Print ReadShort(s)
            Print ReadInt(s)
            Print ReadFloat(s)
            Print ReadString(s)
            Print ReadLine(s)

            """, debug));

    [Fact]
    public void Banks_cross_a_tcp_stream() =>
        Assert.Equal("4\n4\n1\n4\n", BlitzRun.LoopbackOutput(Pair(LoopbackSockets.FreePort()) + """
            b = CreateBank(4) : PokeByte b,0,1 : PokeByte b,3,4
            Print WriteBytes(b, c, 0, 4)
            b2 = CreateBank(4)
            Print ReadBytes(b2, s, 0, 4)
            Print PeekByte(b2, 0)
            Print PeekByte(b2, 3)

            """));

    [Fact]
    public void ReadAvail_counts_what_arrived() =>
        Assert.Equal("0\n8\n", BlitzRun.LoopbackOutput(Pair(LoopbackSockets.FreePort()) + """
            Print ReadAvail(s)
            WriteInt c,1 : WriteInt c,2
            Delay 50
            Print ReadAvail(s)

            """));

    [Fact]
    public void CopyStream_copies_a_file_into_a_tcp_stream()
    {
        var folder = Directory.CreateTempSubdirectory("bolt-sockets-");
        try
        {
            File.WriteAllBytes(Path.Combine(folder.FullName, "data.bin"), "abc"u8.ToArray());
            Assert.Equal("3\nabc\n", BlitzRun.LoopbackOutput(Pair(LoopbackSockets.FreePort()) + """
                f = ReadFile("data.bin")
                CopyStream f, c
                CloseFile f
                Delay 50
                Print ReadAvail(s)
                Print Chr(ReadByte(s)) + Chr(ReadByte(s)) + Chr(ReadByte(s))

                """, options: o => o.WorkingDirectory = folder.FullName));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Eof_turns_1_once_the_peer_closed_and_all_was_read(bool debug) =>
        Assert.Equal("0\n123\n1\n", BlitzRun.LoopbackOutput(Pair(LoopbackSockets.FreePort()) + """
            WriteByte c,1 : WriteByte c,2 : WriteByte c,3
            CloseTCPStream c
            Delay 100
            Print Eof(s)
            Print ReadByte(s) + "" + ReadByte(s) + ReadByte(s)
            Delay 100
            Print Eof(s)

            """, debug));

    [Fact]
    public void A_read_that_times_out_reads_0_and_Eof_is_minus_1() =>
        Assert.Equal("0\n-1\n", BlitzRun.LoopbackOutput(Pair(LoopbackSockets.FreePort()) + """
            TCPTimeouts 200, 0
            Print ReadInt(s)
            Print Eof(s)

            """));

    [Fact]
    public void Addresses_and_ports_of_tcp_streams()
    {
        var p = LoopbackSockets.FreePort();
        Assert.Equal($"0\n2130706433\n2130706433\n{p}\n1\n", BlitzRun.LoopbackOutput(Pair(p) + """
            Print AcceptTCPStream(srv)
            Print TCPStreamIP(s)
            Print TCPStreamIP(c)
            Print TCPStreamPort(c)
            Print TCPStreamPort(s) <> 0

            """));
    }

    [Fact]
    public void Accept_with_nobody_waiting_and_the_default_timeout_is_0()
    {
        var p = LoopbackSockets.FreePort();
        Assert.Equal("0\n", BlitzRun.LoopbackOutput($"srv = CreateTCPServer({p})\nPrint AcceptTCPStream(srv)\n"));
    }

    [Fact]
    public void A_stream_opens_to_localhost_by_name()
    {
        var p = LoopbackSockets.FreePort();
        Assert.Equal("1\n1\n", BlitzRun.LoopbackOutput(
            $"TCPTimeouts 10000, 2000\nsrv = CreateTCPServer({p})\nc = OpenTCPStream(\"localhost\", {p})\nPrint c <> 0\nPrint AcceptTCPStream(srv) <> 0\n"));
    }

    [Fact]
    public void A_program_that_binds_nothing_prints_the_same_under_the_default_options()
    {
        // The design's check that the loopback test option changes nothing for a program that binds nothing: only
        // OpenTCPStream with no local port, to a listener the test opens on 127.0.0.1, and DottedIP. Bolt neither listens
        // nor binds here, so the default options (all interfaces) cannot raise a firewall prompt.
        Assert.Equal(IPAddress.Any, new BlitzRunOptions().SocketBindAddress);
        using var listener = LoopbackSockets.Listen();
        var p = LoopbackSockets.PortOf(listener);
        var source = $"""
            c = OpenTCPStream("127.0.0.1", {p})
            Print c <> 0
            Print DottedIP(TCPStreamIP(c))
            Print TCPStreamPort(c)
            WriteByte c, 42
            CloseTCPStream c

            """;
        var expected = $"1\n127.0.0.1\n{p}\n";

        var host = new TestHost();
        BlitzRun.Load(source, host).Run();
        Assert.Equal(expected, host.Output.ToString());
        Assert.Equal(expected, BlitzRun.LoopbackOutput(source));

        foreach (var _ in new[] { "default", "loopback" })
        {
            using var peer = LoopbackSockets.Accept(listener);
            peer.ReceiveTimeout = 5000;
            var got = new byte[1];
            Assert.Equal(1, peer.Receive(got));
            Assert.Equal(42, got[0]);
        }
    }

    [Fact]
    public void A_stream_to_a_port_nobody_listens_on_is_0() =>
        Assert.Equal("0\n", BlitzRun.LoopbackOutput($"Print OpenTCPStream(\"127.0.0.1\", {LoopbackSockets.FreePort()})\n"));

    [Fact]
    public void A_second_server_on_a_taken_port_is_0()
    {
        var p = LoopbackSockets.FreePort();
        Assert.Equal("1\n0\n", BlitzRun.LoopbackOutput($"a = CreateTCPServer({p})\nPrint a <> 0\nPrint CreateTCPServer({p})\n"));
    }

    [Fact]
    public void A_server_port_keeps_its_low_16_bits()
    {
        var p = LoopbackSockets.FreePort();
        Assert.Equal("1\n1\n1\n", BlitzRun.LoopbackOutput(
            $"TCPTimeouts 10000, 2000\nsrv = CreateTCPServer({p + 65536})\nPrint srv <> 0\nc = OpenTCPStream(\"127.0.0.1\", {p})\nPrint c <> 0\nPrint AcceptTCPStream(srv) <> 0\n"));
    }

    [Theory]
    [InlineData("CloseTCPStream 0", "TCP Stream does not exist", true)]
    [InlineData("CloseTCPStream 0", "TCP Stream does not exist", false)]
    [InlineData("CloseTCPStream c : CloseTCPStream c", "TCP Stream does not exist", true)]
    [InlineData("CloseTCPStream c : CloseTCPStream c", "TCP Stream does not exist", false)]
    [InlineData("Print TCPStreamIP(srv)", "TCP Stream does not exist", true)]
    [InlineData("Print TCPStreamIP(srv)", "TCP Stream does not exist", false)]
    [InlineData("Print TCPStreamPort(srv)", "TCP Stream does not exist", true)]
    [InlineData("Print TCPStreamPort(srv)", "TCP Stream does not exist", false)]
    [InlineData("Print AcceptTCPStream(0)", "TCP Server does not exist", true)]
    [InlineData("Print AcceptTCPStream(0)", "TCP Server does not exist", false)]
    [InlineData("CloseTCPServer c", "TCP Server does not exist", true)]
    [InlineData("CloseTCPServer c", "TCP Server does not exist", false)]
    [InlineData("Print ReadInt(srv)", "Stream does not exist", true)]
    [InlineData("Print ReadInt(srv)", "Stream does not exist", false)]
    [InlineData("CloseFile c", "File does not exist", true)]
    [InlineData("CloseFile c", "File does not exist", false)]
    [InlineData("CloseTCPServer srv : Print ReadLine(s)", "Stream does not exist", true)]
    [InlineData("CloseTCPServer srv : Print ReadLine(s)", "Stream does not exist", false)]
    [InlineData("CloseTCPServer srv : CloseTCPStream s", "TCP Stream does not exist", true)]
    [InlineData("CloseTCPServer srv : CloseTCPStream s", "TCP Stream does not exist", false)]
    public void Tcp_handle_errors_in_both_modes(string statement, string message, bool debug) =>
        AssertError(message, BlitzRun.LoopbackFails(Pair(LoopbackSockets.FreePort()) + statement + "\n", debug));

    [Fact]
    public void A_huge_string_length_is_out_of_memory_at_once()
    {
        var clock = Stopwatch.StartNew();
        var error = BlitzRun.LoopbackFails(Pair(LoopbackSockets.FreePort()) + "WriteInt c,$7FFFFFFF\nPrint ReadString(s)\n");
        AssertError("Out of memory", error);
        Assert.True(clock.ElapsedMilliseconds < 3000, $"took {clock.ElapsedMilliseconds} ms"); // far below the 10 s read timeout
    }

    [Fact]
    public void Nothing_listens_after_a_run_that_ended()
    {
        var p = LoopbackSockets.FreePort();
        Assert.Equal("1\n1\n", BlitzRun.LoopbackOutput(Pair(p) + "Print c <> 0\nPrint s <> 0\n"));
        AssertRefused(p);
    }

    [Fact]
    public void Nothing_listens_after_a_run_that_failed()
    {
        var p = LoopbackSockets.FreePort();
        AssertError("Stream does not exist", BlitzRun.LoopbackFails(Pair(p) + "Print ReadInt(srv)\n"));
        AssertRefused(p);
    }

    /// <summary>A connection to the port is refused, within 10 s (a refused connect takes about 2 s on Windows).</summary>
    static void AssertRefused(int port)
    {
        using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        using var limit = new CancellationTokenSource(10000);
        var error = Assert.Throws<SocketException>(() =>
            client.ConnectAsync(new IPEndPoint(IPAddress.Loopback, port), limit.Token).AsTask().GetAwaiter().GetResult());
        Assert.Equal(SocketError.ConnectionRefused, error.SocketErrorCode);
    }

    [Fact]
    public void AcceptTCPStream_lets_the_host_handle_its_events()
    {
        var host = new TestHost();
        var delays = 0;
        host.Delayed += _ => delays++;
        BlitzRun.LoadLoopback($"srv = CreateTCPServer({LoopbackSockets.FreePort()})\na = AcceptTCPStream(srv) : a = AcceptTCPStream(srv) : a = AcceptTCPStream(srv)\n", host).Run();
        Assert.Equal(3, delays);
    }

    // ---- UDP ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Values_cross_a_udp_stream(bool debug) =>
        Assert.Equal("127.0.0.1\n1\n12\n7\nhi\n2.5\n1\n", BlitzRun.LoopbackOutput("""
            a = CreateUDPStream() : b = CreateUDPStream()
            WriteInt a,7 : WriteLine a,"hi" : WriteFloat a,2.5 : SendUDPMsg a, UDPStreamIP(b), UDPStreamPort(b)
            UDPTimeouts 1000 : ip = RecvUDPMsg(b)
            Print DottedIP(ip)
            Print UDPMsgPort(b) = UDPStreamPort(a)
            Print ReadAvail(b)
            Print ReadInt(b)
            Print ReadLine(b)
            Print ReadFloat(b)
            Print Eof(b)

            """, debug));

    [Fact]
    public void A_message_without_port_comes_back_to_the_sender() =>
        Assert.Equal("1\n1\n1\n9\n", BlitzRun.LoopbackOutput("""
            a = CreateUDPStream()
            WriteByte a,9 : SendUDPMsg a, UDPStreamIP(a)
            UDPTimeouts 1000
            Print RecvUDPMsg(a) = UDPStreamIP(a)
            Print UDPMsgIP(a) = UDPStreamIP(a)
            Print UDPMsgPort(a) = UDPStreamPort(a)
            Print ReadByte(a)

            """));

    [Fact]
    public void Before_any_message_the_message_address_is_the_streams_own() =>
        Assert.Equal("2130706433\n1\n1\n", BlitzRun.LoopbackOutput("""
            a = CreateUDPStream()
            Print UDPStreamIP(a)
            Print UDPMsgIP(a) = UDPStreamIP(a)
            Print UDPMsgPort(a) = UDPStreamPort(a)

            """));

    [Fact]
    public void RecvUDPMsg_with_nothing_waiting_is_0() =>
        Assert.Equal("0\n1\n", BlitzRun.LoopbackOutput("a = CreateUDPStream()\nPrint RecvUDPMsg(a)\nPrint Eof(a)\n"));

    [Fact]
    public void A_second_udp_stream_on_a_taken_port_is_0() =>
        Assert.Equal("1\n0\n", BlitzRun.LoopbackOutput("a = CreateUDPStream()\nPrint a <> 0\nPrint CreateUDPStream(UDPStreamPort(a))\n"));

    /// <summary>How long RecvUDPMsg on an empty stream takes under the given UDPTimeouts (the run only, not the compile).</summary>
    static long EmptyReceiveMillis(int recvMillis)
    {
        var program = BlitzRun.LoadLoopback($"a = CreateUDPStream()\nUDPTimeouts {recvMillis}\nn = RecvUDPMsg(a)\n", new TestHost());
        var clock = Stopwatch.StartNew();
        program.Run();
        return clock.ElapsedMilliseconds;
    }

    [Fact]
    public void UDPTimeouts_sets_how_long_RecvUDPMsg_waits() =>
        Assert.InRange(EmptyReceiveMillis(300), 250, 2000);

    [Fact]
    public void UDPTimeouts_0_makes_RecvUDPMsg_return_at_once()
    {
        var millis = EmptyReceiveMillis(0);
        Assert.True(millis < 3000, $"took {millis} ms");
    }

    [Theory]
    [InlineData("CloseUDPStream 0", "UDP Stream does not exist", true)]
    [InlineData("CloseUDPStream 0", "UDP Stream does not exist", false)]
    [InlineData("CloseUDPStream u : CloseUDPStream u", "UDP Stream does not exist", true)]
    [InlineData("CloseUDPStream u : CloseUDPStream u", "UDP Stream does not exist", false)]
    [InlineData("CloseUDPStream c", "UDP Stream does not exist", true)]
    [InlineData("CloseUDPStream c", "UDP Stream does not exist", false)]
    [InlineData("Print UDPMsgIP(srv)", "UDP Stream does not exist", true)]
    [InlineData("Print UDPMsgIP(srv)", "UDP Stream does not exist", false)]
    [InlineData("Print UDPMsgPort(0)", "UDP Stream does not exist", true)]
    [InlineData("Print UDPStreamIP(c)", "UDP Stream does not exist", false)]
    [InlineData("Print UDPStreamPort(srv)", "UDP Stream does not exist", true)]
    [InlineData("SendUDPMsg 0, 2130706433, 1", "UDP Stream does not exist", false)]
    [InlineData("CloseUDPStream u : Print RecvUDPMsg(u)", "UDP Stream does not exist", true)]
    [InlineData("CloseUDPStream u : Print ReadInt(u)", "Stream does not exist", false)]
    [InlineData("CloseTCPStream u", "TCP Stream does not exist", true)]
    [InlineData("CloseFile u", "File does not exist", false)]
    public void Udp_handle_errors_in_both_modes(string statement, string message, bool debug) =>
        AssertError(message, BlitzRun.LoopbackFails(Pair(LoopbackSockets.FreePort()) + "u = CreateUDPStream()\n" + statement + "\n", debug));

    [Fact]
    public void Nothing_is_bound_after_a_run_that_ended()
    {
        var port = int.Parse(BlitzRun.LoopbackOutput("u = CreateUDPStream()\nPrint UDPStreamPort(u)\n"));
        AssertUdpFree(port);
    }

    [Fact]
    public void Nothing_is_bound_after_a_run_that_failed()
    {
        var host = new TestHost();
        Assert.Throws<BlitzRuntimeException>(() =>
            BlitzRun.LoadLoopback("u = CreateUDPStream()\nPrint UDPStreamPort(u)\nCloseUDPStream 0\n", host).Run());
        AssertUdpFree(int.Parse(host.Output.ToString()));
    }

    /// <summary>A UDP socket can bind the port on 127.0.0.1 again.</summary>
    static void AssertUdpFree(int port)
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
    }
}
