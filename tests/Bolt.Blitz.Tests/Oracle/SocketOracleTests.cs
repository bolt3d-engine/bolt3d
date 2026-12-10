using System.Buffers.Binary;
using System.Net.Sockets;
using Bolt.Blitz.Oracle;
using Bolt.Blitz.Tests.Conformance;
using Bolt.Blitz.Tests.Net;

namespace Bolt.Blitz.Tests.Oracle;

/// <summary>Bolt's socket commands against real Blitz3D 1.98 (BOLT_ORACLE=1). Each case runs one small console program on
/// Blitz3D and on Bolt, each against a fresh <see cref="LoopbackPeer"/> in this process, and asserts that both print the
/// same and send the peer the same bytes. Real Blitz3D never listens or binds here: its programs only connect out to the
/// peer with OpenTCPStream (no local port); servers, UDP and local ports rest on the source and Bolt's own tests.</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class SocketOracleTests
{
    // ---- the comparison ----

    /// <summary>Runs the program (with <c>{port}</c> replaced by the peer's port) on Blitz3D and on Bolt, each against a
    /// fresh peer running the script; asserts equal output and equal bytes received. Returns Blitz3D's output.</summary>
    static string Compare(string program, Func<Socket, Task> script) => CompareWithReceived(program, script).Output;

    /// <summary><see cref="Compare(string, Func{Socket, Task})"/>, also returning what Blitz3D sent the peer.</summary>
    static (string Output, byte[] Received) CompareWithReceived(string program, Func<Socket, Task> script)
    {
        var (blitz, blitzReceived) = RunAgainstPeer(program, script, source => Blitz3DOracle.Run(source, timeoutMs: 20000));
        var (bolt, boltReceived) = RunAgainstPeer(program, script, source => BlitzRun.LoopbackOutput(source));
        Assert.True(blitz == bolt, $"Blitz3D printed:\n[{blitz}]\nBolt printed:\n[{bolt}]");
        Assert.Equal(blitzReceived, boltReceived);
        return (blitz, blitzReceived);
    }

    static (string Output, byte[] Received) RunAgainstPeer(string program, Func<Socket, Task> script, Func<string, string> run)
    {
        using var peer = new LoopbackPeer();
        var served = Task.Run(() => peer.Serve(script));
        var output = run(program.Replace("{port}", peer.Port.ToString()));
        Assert.True(served.Wait(LoopbackPeer.LimitMillis + 5000), "the peer did not finish");
        return (output, peer.Received);
    }

    /// <summary>Runs a program that needs no peer on both and asserts equal output; returns Blitz3D's output.</summary>
    static string Compare(string program)
    {
        var blitz = Blitz3DOracle.Run(program, timeoutMs: 20000);
        var bolt = BlitzRun.LoopbackOutput(program);
        Assert.True(blitz == bolt, $"Blitz3D printed:\n[{blitz}]\nBolt printed:\n[{bolt}]");
        return blitz;
    }

    /// <summary>A program line: s connects to the peer.</summary>
    const string Open = "s = OpenTCPStream(\"127.0.0.1\", {port})\n";

    /// <summary>A program line waiting at most about 500 ms until <paramref name="bytes"/> bytes can be read from s.</summary>
    static string WaitFor(int bytes) => $"t = 0 : While ReadAvail(s) < {bytes} And t < 50 : Delay 10 : t = t + 1 : Wend\n";

    // ---- peer scripts ----

    static Func<Socket, Task> Sends(byte[] bytes, bool thenClose) => async peer =>
    {
        await peer.SendAsync(bytes);
        if (thenClose) peer.Shutdown(SocketShutdown.Send);
    };

    static Func<Socket, Task> ResetsAfter(int millis) => async peer =>
    {
        await Task.Delay(millis);
        LoopbackSockets.Reset(peer);
    };

    static Task Nothing(Socket peer) => Task.CompletedTask;

    static byte[] Int(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        return bytes;
    }

    // ---- cases ----

    [OracleFact]
    public void Every_read_command()
    {
        byte[] data =
        [
            200,
            .. BitConverter.GetBytes((short)-2),
            .. Int(-5),
            .. BitConverter.GetBytes(1.5f),
            .. Int(2), .. "hi"u8,
            1, 2, 3,
            .. "a\r\nb\nc"u8,
        ];
        var output = Compare(Open + WaitFor(data.Length) + """
            Print ReadByte(s)
            Print ReadShort(s)
            Print ReadInt(s)
            Print ReadFloat(s)
            Print ReadString(s)
            b = CreateBank(3)
            Print ReadBytes(b, s, 0, 3)
            Print PeekByte(b, 0) + " " + PeekByte(b, 1) + " " + PeekByte(b, 2)
            Print ReadLine(s)
            Print ReadLine(s)
            Print ReadLine(s)
            Print Eof(s)
            CloseTCPStream s
            End
            """, Sends(data, thenClose: true));
        Assert.Equal("200\n65534\n-5\n1.5\nhi\n3\n1 2 3\na\nb\nc\n1\n", output);
    }

    [OracleFact]
    public void Every_write_command()
    {
        var (output, received) = CompareWithReceived(Open + """
            WriteByte s, 200
            WriteShort s, -2
            WriteInt s, -5
            WriteFloat s, 1.5
            WriteString s, "hi"
            WriteLine s, "line"
            b = CreateBank(5)
            For i = 0 To 4 : PokeByte b, i, i * 10 + 1 : Next
            Print WriteBytes(b, s, 0, 5)
            CloseTCPStream s
            End
            """, Nothing);
        Assert.Equal("5\n", output);
        byte[] expected =
        [
            200, .. BitConverter.GetBytes((short)-2), .. Int(-5), .. BitConverter.GetBytes(1.5f), .. Int(2), .. "hi"u8, .. "line\r\n"u8,
            1, 11, 21, 31, 41,
        ];
        Assert.Equal(expected, received);
    }

    [OracleFact]
    public void ReadAvail_before_and_after()
    {
        var output = Compare(Open + "Print ReadAvail(s)\n" + WaitFor(4) + """
            Print ReadAvail(s)
            Print ReadInt(s)
            Print ReadAvail(s)
            CloseTCPStream s
            End
            """, async peer =>
        {
            await Task.Delay(200);
            await peer.SendAsync(Int(7));
        });
        Assert.Equal("0\n4\n7\n0\n", output);
    }

    [OracleFact]
    public void Eof_while_data_waits_after_close()
    {
        var output = Compare(Open + WaitFor(4) + """
            Delay 100
            Print Eof(s)
            Print ReadInt(s)
            Print Eof(s)
            CloseTCPStream s
            End
            """, Sends(Int(7), thenClose: true));
        Assert.Equal("0\n7\n1\n", output);
    }

    [OracleFact]
    public void Eof_after_clean_close()
    {
        var output = Compare(Open + """
            Delay 200
            Print Eof(s)
            Print ReadInt(s)
            Print Eof(s)
            CloseTCPStream s
            End
            """, Sends([], thenClose: true));
        Assert.Equal("1\n0\n1\n", output);
    }

    [OracleFact]
    public void Eof_after_reset()
    {
        var output = Compare(Open + """
            Delay 200
            Print Eof(s)
            CloseTCPStream s
            End
            """, ResetsAfter(50));
        Assert.Equal("1\n", output);
    }

    [OracleFact]
    public void Read_after_reset()
    {
        var output = Compare(Open + """
            Delay 200
            Print ReadInt(s)
            Print Eof(s)
            CloseTCPStream s
            End
            """, ResetsAfter(50));
        Assert.Equal("0\n-1\n", output);
    }

    [OracleFact]
    public void Read_timeout()
    {
        var output = Compare("TCPTimeouts 300, 0\n" + Open + """
            Print ReadInt(s)
            Print Eof(s)
            Print ReadInt(s)
            CloseTCPStream s
            End
            """, _ => Task.Delay(1000));
        Assert.Equal("0\n-1\n0\n", output);
    }

    [OracleFact]
    public void Read_timeout_zero()
    {
        // Data already waiting is read; with none waiting the read fails the stream at once.
        var output = Compare("TCPTimeouts 0, 0\n" + Open + WaitFor(4) + """
            Print ReadInt(s)
            Print ReadInt(s)
            Print Eof(s)
            CloseTCPStream s
            End
            """, async peer =>
        {
            await peer.SendAsync(Int(7));
            await Task.Delay(1000);
        });
        Assert.Equal("7\n0\n-1\n", output);
    }

    const string PrintsPeer = """
        Print s <> 0
        Print TCPStreamIP(s)
        Print TCPStreamPort(s) = {port}
        CloseTCPStream s
        End
        """;

    [OracleFact]
    public void Open_by_localhost_and_dotted()
    {
        Assert.Equal("1\n2130706433\n1\n", Compare("s = OpenTCPStream(\"localhost\", {port})\n" + PrintsPeer, Nothing));
        Assert.Equal("1\n2130706433\n1\n", Compare(Open + PrintsPeer, Nothing));
    }

    [OracleFact]
    public void Open_closed_port() =>
        Assert.Equal("0\n", Compare($"Print OpenTCPStream(\"127.0.0.1\", {LoopbackSockets.FreePort()})\nEnd\n"));

    [OracleFact]
    public void Names()
    {
        var output = Compare("""
            Print CountHostIPs("localhost")
            Print DottedIP(HostIP(1))
            Print DottedIP(0)
            Print DottedIP(-1)
            Print DottedIP(2130706433)
            Print DottedIP(-939524096)
            s = OpenTCPStream("127.1", {port})

            """ + PrintsPeer, Nothing);
        Assert.Equal("1\n127.0.0.1\n0.0.0.0\n255.255.255.255\n127.0.0.1\n200.0.0.0\n1\n2130706433\n1\n", output);
    }
}
