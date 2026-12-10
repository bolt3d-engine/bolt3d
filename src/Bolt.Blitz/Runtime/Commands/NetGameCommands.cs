using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Bolt.Blitz.NetGame;

namespace Bolt.Blitz;

/// <summary>
/// The net game of one run (multiplay.cpp's statics): the session, if one is started, and the current message that the
/// <c>NetMsg...</c> functions read. Created by the first net game command; a run that uses none has none. Disposing it,
/// as the end of the run does, leaves the game.
/// </summary>
internal sealed class NetGameState : IDisposable
{
    /// <summary>The game; null until a starting command succeeds and again after StopNetGame. It stays set after 200.</summary>
    internal NetSession? Session;

    /// <summary>The current message: what RecvNetMsg took last, or "no message" (0, -1, 0, "").</summary>
    internal int MsgType, MsgFrom = NetSession.UnknownPlayer, MsgTo;
    internal string MsgData = "";

    /// <summary>The network the sessions use; tests replace it.</summary>
    internal INetTransport Transport = TcpTransport.Instance;

    /// <summary>Leaves the game, if one is started; another may be started afterwards.</summary>
    internal void Stop()
    {
        var session = Session;
        Session = null;
        session?.Dispose();
    }

    public void Dispose() => Stop();
}

/// <summary>
/// Blitz3D's 14 net game commands (multiplay.cpp) over <see cref="NetSession"/>, Bolt's own protocol. StartNetGame shows
/// no dialog: it searches for a game of the program's name, joins it or hosts one, and asks through the host's console
/// only when several are found (see the multiplayer design, "StartNetGame without a dialog").
/// </summary>
[BlitzCommands]
public static class NetGameCommands
{
    internal const string AlreadyStarted = "Multiplayer game already started", NotStarted = "Multiplayer game not started";

    /// <summary>The chooser of StartNetGame and JoinNetGame with an empty address: the heading (with the game name), one
    /// line per game (number, address, player count and word), and the prompt.</summary>
    internal const string ChooserHeading = "Network games named \"{0}\":", ChooserLine = "{0}: {1} ({2} {3})",
        OnePlayer = "player", SeveralPlayers = "players", ChooserPrompt = "Game number: ";

    /// <summary>What the starting commands return.</summary>
    const int Failed = 0, Joined = 1, Hosting = 2;

    static NetGameState State(BlitzRuntime runtime) => runtime.State<NetGameState>();

    /// <summary>The state of a run that has no game yet; raises when one is started (also after 200).</summary>
    static NetGameState NotYetStarted(BlitzRuntime runtime)
    {
        var state = State(runtime);
        if (state.Session is not null) throw new BlitzRuntimeException(AlreadyStarted);
        return state;
    }

    static NetSession Started(BlitzRuntime runtime) => State(runtime).Session ?? throw new BlitzRuntimeException(NotStarted);

    [BlitzCommand]
    public static int StartNetGame(BlitzRuntime runtime)
    {
        var state = NotYetStarted(runtime);
        var name = GameName(runtime);
        var options = runtime.Options.NetGame;
        return options.Start switch
        {
            NetGameStart.Host => Host(state, name, options),
            NetGameStart.Join => Join(runtime, state, name, options.JoinAddress),
            _ => Search(runtime, state, name, hostWhenNone: true),
        };
    }

    [BlitzCommand]
    public static int HostNetGame(BlitzRuntime runtime, string game_name) =>
        Host(NotYetStarted(runtime), game_name, runtime.Options.NetGame);

    [BlitzCommand]
    public static int JoinNetGame(BlitzRuntime runtime, string game_name, string ip_address) =>
        Join(runtime, NotYetStarted(runtime), game_name, ip_address);

    /// <summary>Leaves the game and forgets its players; with no game it does nothing.</summary>
    [BlitzCommand]
    public static void StopNetGame(BlitzRuntime runtime) => State(runtime).Stop();

    [BlitzCommand]
    public static int CreateNetPlayer(BlitzRuntime runtime, string name) => Started(runtime).CreatePlayer(name);

    [BlitzCommand]
    public static void DeleteNetPlayer(BlitzRuntime runtime, int player) => Started(runtime).DeletePlayer(player);

    [BlitzCommand]
    public static string NetPlayerName(BlitzRuntime runtime, int player) =>
        State(runtime).Session is { } session ? session.PlayerName(player)
        : player == 0 ? NetLimits.AllPlayersName : NetLimits.UnknownPlayerName;

    [BlitzCommand]
    public static int NetPlayerLocal(BlitzRuntime runtime, int player) => State(runtime).Session?.PlayerLocal(player) == true ? 1 : 0;

    /// <summary>1 when the message was accepted for sending. The data travels as Latin-1 bytes (a character beyond it as
    /// '?'), the type as one signed byte.</summary>
    [BlitzCommand]
    public static int SendNetMsg(BlitzRuntime runtime, int type, string msg, int from_player, int to_player = 0, int reliable = 1) =>
        Started(runtime).Send(type, Encoding.Latin1.GetBytes(msg), from_player, to_player, reliable != 0) ? 1 : 0;

    /// <summary>Takes the next message as the current one (1), or 0 when none waits; the current message is reset first,
    /// so after a 0 the NetMsg functions read 0, -1, 0 and "".</summary>
    [BlitzCommand]
    public static int RecvNetMsg(BlitzRuntime runtime)
    {
        var state = State(runtime);
        state.MsgType = 0;
        state.MsgFrom = NetSession.UnknownPlayer;
        state.MsgTo = 0;
        state.MsgData = "";
        var session = state.Session ?? throw new BlitzRuntimeException(NotStarted);
        if (!session.Receive(out var message)) return 0;
        state.MsgType = message.Type;
        state.MsgFrom = message.From;
        state.MsgTo = message.To;
        state.MsgData = Encoding.Latin1.GetString(message.Data);
        return 1;
    }

    [BlitzCommand] public static int NetMsgType(BlitzRuntime runtime) => State(runtime).MsgType;
    [BlitzCommand] public static int NetMsgFrom(BlitzRuntime runtime) => State(runtime).MsgFrom;
    [BlitzCommand] public static int NetMsgTo(BlitzRuntime runtime) => State(runtime).MsgTo;
    [BlitzCommand] public static string NetMsgData(BlitzRuntime runtime) => State(runtime).MsgData;

    /// <summary>StartNetGame's game name: the AppTitle text when not blank, else the program's file name without its
    /// extension, else <see cref="NetLimits.DefaultGameName"/>.</summary>
    static string GameName(BlitzRuntime runtime)
    {
        var title = runtime.State<AppState>().Title;
        if (!string.IsNullOrWhiteSpace(title)) return title;
        var file = Path.GetFileNameWithoutExtension(runtime.ProgramFile ?? "");
        return string.IsNullOrWhiteSpace(file) ? NetLimits.DefaultGameName : file;
    }

    static int Host(NetGameState state, string name, NetGameOptions options)
    {
        state.Session = NetSession.Host(name, options, state.Transport);
        return state.Session is null ? Failed : Hosting;
    }

    /// <summary>
    /// JoinNetGame: a blank address searches (as StartNetGame, without hosting). Otherwise the address (an IP or a host
    /// name, IPv4 preferred) with a port is joined there; without one, the address is asked on the ports from
    /// <see cref="NetGameOptions.Port"/> where its game is, and when nothing answers each of those ports is tried.
    /// </summary>
    static int Join(BlitzRuntime runtime, NetGameState state, string name, string address)
    {
        if (string.IsNullOrWhiteSpace(address)) return Search(runtime, state, name, hostWhenNone: false);
        if (!GameSearch.TryParseAddress(address, out var host, out var port) || Resolve(host) is not { } ip) return Failed;
        var options = runtime.Options.NetGame;
        if (port is { } given) state.Session = TryJoin(runtime, state, name, ip, given);
        else if (GameSearch.Ask(name, ip, null, options) is { } found) state.Session = TryJoin(runtime, state, name, found.Address, found.Port);
        else
        {
            foreach (var each in GameSearch.Ports(options.Port))
            {
                if ((state.Session = TryJoin(runtime, state, name, ip, each)) is not null) break;
            }
        }
        return state.Session is null ? Failed : Joined;
    }

    /// <summary>Searches for games of the name: none hosts (StartNetGame) or fails, one is joined, from several the
    /// player chooses.</summary>
    static int Search(BlitzRuntime runtime, NetGameState state, string name, bool hostWhenNone)
    {
        var options = runtime.Options.NetGame;
        var found = GameSearch.Find(name, options);
        if (found.Count == 0) return hostWhenNone ? Host(state, name, options) : Failed;
        var chosen = found.Count == 1 ? found[0] : Choose(runtime.Host, name, found);
        if (chosen is not { } game) return Failed;
        state.Session = TryJoin(runtime, state, name, game.Address, game.Port);
        return state.Session is null ? Failed : Joined;
    }

    /// <summary>Lists the games through the host's console and reads a number; null for anything but a number of the list.
    /// The port is shown only for an address that appears more than once.</summary>
    internal static FoundGame? Choose(IBlitzHost host, string name, IReadOnlyList<FoundGame> games)
    {
        host.WriteLine(string.Format(CultureInfo.InvariantCulture, ChooserHeading, name));
        for (var i = 0; i < games.Count; i++)
        {
            var game = games[i];
            var shared = games.Count(g => g.Address.Equals(game.Address)) > 1;
            var where = shared ? new IPEndPoint(game.Address, game.Port).ToString() : game.Address.ToString();
            host.WriteLine(string.Format(CultureInfo.InvariantCulture, ChooserLine, i + 1, where, game.Players,
                game.Players == 1 ? OnePlayer : SeveralPlayers));
        }
        var answer = host.ReadLine(ChooserPrompt).Trim();
        return int.TryParse(answer, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 && number <= games.Count
            ? games[number - 1]
            : null;
    }

    /// <summary>Joins the game at one address and port; in debug mode a refusal is logged with its reason.</summary>
    static NetSession? TryJoin(BlitzRuntime runtime, NetGameState state, string name, IPAddress address, int port)
    {
        var session = NetSession.Join(name, address, port, runtime.Options.NetGame, state.Transport, out var refused);
        if (refused is { } reason && runtime.Debug)
            runtime.Host.DebugLog($"Net game \"{name}\" at {new IPEndPoint(address, port)} refused the join: {reason}");
        return session;
    }

    /// <summary>The address itself, or the host name's first IPv4 address (else its first); null when it cannot be resolved.</summary>
    static IPAddress? Resolve(string host)
    {
        if (IPAddress.TryParse(host, out var ip)) return ip;
        try
        {
            var all = Dns.GetHostAddresses(host);
            return all.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? all.FirstOrDefault();
        }
        catch (Exception e) when (e is SocketException or ArgumentException)
        {
            return null;
        }
    }
}
