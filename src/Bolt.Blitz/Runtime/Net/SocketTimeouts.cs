namespace Bolt.Blitz;

/// <summary>What TCPTimeouts and UDPTimeouts set (bbsockets.cpp's globals), in milliseconds.</summary>
internal sealed class SocketTimeouts
{
    public int ReadMillis { get; set; } = 10000;
    public int AcceptMillis { get; set; }
    public int RecvMillis { get; set; }

    /// <summary>The microseconds to give Socket.Poll for the time left: never negative, never past what an int holds.</summary>
    public static int PollMicros(long remainingMillis) => (int)Math.Clamp(remainingMillis * 1000, 0, int.MaxValue);
}
