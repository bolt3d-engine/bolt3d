namespace Bolt.Blitz;

/// <summary>What TCPTimeouts and UDPTimeouts set (bbsockets.cpp's globals), in milliseconds.</summary>
internal sealed class SocketTimeouts
{
    public int ReadMillis { get; set; } = 10000;
    public int AcceptMillis { get; set; }
    public int RecvMillis { get; set; }

    /// <summary>How long a send waits with no progress (a TCP write with no byte going out, a UDP send for room for its datagram):
    /// the read timeout when above 0, else <see cref="BlitzTcpStream.DefaultWriteLimitMillis"/> (Blitz3D would wait for ever).</summary>
    public int WriteLimitMillis => ReadMillis > 0 ? ReadMillis : BlitzTcpStream.DefaultWriteLimitMillis;

    /// <summary>The microseconds to give Socket.Poll for the time left: never negative, never past what an int holds.</summary>
    public static int PollMicros(long remainingMillis) => (int)Math.Clamp(remainingMillis * 1000, 0, int.MaxValue);
}
