using System.Diagnostics;
using System.Net;
using System.Text;
using Bolt.Blitz.NetGame;

namespace Bolt.Blitz.Tests.NetGame;

using Frame = Bolt.Blitz.NetGame.Frame;

/// <summary>Test classes that create sessions run one at a time, so <see cref="NetTestKit.AssertNoNetThreads"/> sees only their threads.</summary>
[CollectionDefinition(Name)]
public sealed class NetSessionsCollection
{
    public const string Name = "Net sessions";
}

/// <summary>Shared helpers of the net-game tests: short timeouts on loopback, bounded polling, draining a session.</summary>
internal static class NetTestKit
{
    /// <summary>How long a test waits to see that something does NOT happen.</summary>
    public const int QuietMilliseconds = 400;

    /// <summary>Loopback, a system-chosen port, and short timeouts: most of 200 to 500 ms, but silence 3 s (pings every
    /// 500 ms) and a 2 s handshake, so a machine busy under parallel test load is not taken for a lost one. Tests of
    /// silence or timing set their own.</summary>
    public static NetGameOptions Options() => Apply(new NetGameOptions());

    /// <summary>Sets the values of <see cref="Options"/> on <paramref name="options"/> (a run's
    /// <see cref="BlitzRunOptions.NetGame"/>, which cannot be replaced) and returns it.</summary>
    public static NetGameOptions Apply(NetGameOptions options)
    {
        options.Start = NetGameStart.Host;
        options.BindAddress = IPAddress.Loopback;
        options.Port = 0;
        options.SearchTime = TimeSpan.FromMilliseconds(300);
        options.ConnectTimeout = TimeSpan.FromSeconds(2);
        options.PingAfter = TimeSpan.FromMilliseconds(500);
        options.SilenceTimeout = TimeSpan.FromSeconds(3);
        options.HostProbeTimeout = TimeSpan.FromMilliseconds(200);
        options.RejoinWindow = TimeSpan.FromMilliseconds(500);
        options.RejoinAnswerTimeout = TimeSpan.FromMilliseconds(500);
        options.StopFlush = TimeSpan.FromMilliseconds(500);
        return options;
    }

    /// <summary>Run options whose net game is <see cref="Options"/> (then changed by <paramref name="change"/>), on loopback
    /// for the socket commands too.</summary>
    public static BlitzRunOptions RunOptions(Action<NetGameOptions>? change = null, IBlitzHost? host = null)
    {
        var options = new BlitzRunOptions { Host = host, SocketBindAddress = IPAddress.Loopback };
        Apply(options.NetGame);
        change?.Invoke(options.NetGame);
        return options;
    }

    /// <summary>Polls <paramref name="condition"/> until it holds; fails the test after <paramref name="milliseconds"/>.</summary>
    public static void Until(Func<bool> condition, int milliseconds = 5000, string what = "condition")
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > milliseconds) Assert.Fail($"Timed out after {milliseconds} ms waiting for {what}");
            Thread.Sleep(5);
        }
    }

    /// <summary>One message as "type from to data" (no trailing space when the data is empty).</summary>
    public static string Show(NetMessage m)
    {
        var head = $"{m.Type} {m.From} {m.To}";
        return m.Data.Length == 0 ? head : head + " " + Encoding.Latin1.GetString(m.Data);
    }

    /// <summary>Every message waiting now.</summary>
    public static List<string> Drain(NetSession session)
    {
        var all = new List<string>();
        while (session.Receive(out var m)) all.Add(Show(m));
        return all;
    }

    /// <summary>Drains until <paramref name="count"/> messages were received (fails after the bound), then returns them.</summary>
    public static List<string> Collect(NetSession session, int count, int milliseconds = 5000)
    {
        var all = new List<string>();
        Until(() =>
        {
            all.AddRange(Drain(session));
            return all.Count >= count;
        }, milliseconds, $"{count} messages (got: {string.Join(" | ", all)})");
        return all;
    }

    /// <summary>No thread of a net game is running, and none ended on an exception it did not expect (debug builds record those).</summary>
    public static void AssertNoNetThreads()
    {
        var live = NetThreads.LiveNames();
        Assert.True(live.Length == 0, "Net threads left: " + string.Join(", ", live));
        var errors = NetThreads.TakeUnexpected();
        Assert.True(errors.Length == 0, "Unexpected exceptions on net threads: " + string.Join("; ", errors.Select(e => e.ToString())));
    }

    public static NetSession Host(INetTransport transport, string name = "game", NetGameOptions? options = null) =>
        NetSession.Host(name, options ?? Options(), transport) ?? throw new InvalidOperationException("Host failed");

    public static NetSession Join(NetSession host, INetTransport transport, string name = "game", NetGameOptions? options = null)
    {
        var joiner = NetSession.Join(name, IPAddress.Loopback, host.Port, options ?? Options(), transport, out var refused);
        Assert.Null(refused);
        return joiner ?? throw new InvalidOperationException("Join failed");
    }

    public static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    /// <summary>Runs <paramref name="work"/> on a thread of its own: a host played by hand must accept and answer within
    /// the joiner's ConnectTimeout (2 s here), which a thread pool busy with other blocking tests can outlast before it
    /// starts a Task.Run.</summary>
    public static Task<T> OnOwnThread<T>(Func<T> work) =>
        Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    /// <summary>Writes one frame on a raw connection (a test playing a peer by hand).</summary>
    public static void Write(INetConnection connection, Frame frame)
    {
        connection.Stream.Write(FrameCodec.Write(frame));
        connection.Stream.Flush();
    }

    /// <summary>Reads one frame from a raw connection within the bound; null at the end of the stream.</summary>
    public static Frame? Read(INetConnection connection, int milliseconds = 5000)
    {
        var task = Task.Run(() => FrameCodec.Read(connection.Stream));
        Assert.True(task.Wait(milliseconds), "No frame arrived in time");
        return task.Result;
    }

    /// <summary>Reads frames, skipping pings, until one that is not a ping (or the end).</summary>
    public static Frame? ReadSkippingPings(INetConnection connection, int milliseconds = 5000)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            var left = (int)Math.Max(1, milliseconds - clock.ElapsedMilliseconds);
            var frame = Read(connection, left);
            if (frame is not Ping) return frame;
        }
    }

    /// <summary>Connects by hand and passes the hello; returns the connection and its welcome.</summary>
    public static (INetConnection Connection, Welcome Welcome) RawJoin(INetTransport transport, int port, string name = "game")
    {
        var connection = transport.Connect(IPAddress.Loopback, port, TimeSpan.FromSeconds(5)) ?? throw new InvalidOperationException("connect failed");
        Write(connection, new Hello(NetLimits.ProtocolVersion, name, 0));
        var welcome = Assert.IsType<Welcome>(Read(connection));
        return (connection, welcome);
    }
}
