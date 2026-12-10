using System.Net;

namespace Bolt.Blitz;

/// <summary>What <c>StartNetGame</c> does: search for a game of the program's name, host one, or join one at an address.</summary>
public enum NetGameStart { Search, Host, Join }

/// <summary>
/// How the net-game commands use the network: ports, addresses and timeouts. <c>bolt run</c> sets the start mode, address
/// and port from its flags; tests bind loopback, use system-chosen ports and shorten the timeouts here instead of sleeping.
/// </summary>
public sealed class NetGameOptions
{
    /// <summary>What <c>StartNetGame</c> does; the other starting commands ignore it.</summary>
    public NetGameStart Start { get; set; } = NetGameStart.Search;

    /// <summary>The address <c>StartNetGame</c> joins when <see cref="Start"/> is <see cref="NetGameStart.Join"/>.</summary>
    public string JoinAddress { get; set; } = "";

    /// <summary>The first port tried; 0 asks the system for a free one (tests).</summary>
    public int Port { get; set; } = NetGame.NetLimits.DefaultPort;

    /// <summary>The address the game's listeners bind; all interfaces by default, loopback in tests.</summary>
    public IPAddress BindAddress { get; set; } = IPAddress.Any;

    /// <summary>Where a search sends its query. Null: the broadcast address of every interface and loopback, on the
    /// consecutive ports from <see cref="Port"/>.</summary>
    public IList<IPEndPoint>? SearchTargets { get; set; }

    /// <summary>How long a search listens for answers.</summary>
    public TimeSpan SearchTime { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>How long one connection attempt, and the answer to its hello, may take.</summary>
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>A connection that has sent nothing for this long sends a ping, so the other side knows it is alive.</summary>
    public TimeSpan PingAfter { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>A connection that has received nothing for this long counts as lost.</summary>
    public TimeSpan SilenceTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>How long a joiner that lost the host tries a new connection to it, to tell a dead host from its own cut.</summary>
    public TimeSpan HostProbeTimeout { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>How long a new host accepts rejoins after it took over.</summary>
    public TimeSpan RejoinWindow { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How long a machine waits for the answer to its rejoin.</summary>
    public TimeSpan RejoinAnswerTimeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>How long leaving the game may wait for what was sent to go out and for the other side to close.</summary>
    public TimeSpan StopFlush { get; set; } = TimeSpan.FromSeconds(1);
}
