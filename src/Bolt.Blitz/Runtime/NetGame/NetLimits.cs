namespace Bolt.Blitz.NetGame;

/// <summary>
/// Every number of the net-game protocol in one place, so no limit is a bare literal elsewhere.
/// </summary>
internal static class NetLimits
{
    /// <summary>Protocol version carried in Hello and Rejoin; a session refuses another version.</summary>
    public const ushort ProtocolVersion = 1;

    /// <summary>First TCP port tried, and how many consecutive ports are tried.</summary>
    public const int DefaultPort = 47700, PortCount = 8;

    public const int MaxMachines = 32, MaxLivePlayersPerMachine = 64, MaxPlayersEverPerMachine = 65535;

    /// <summary>Longest name in bytes, longest message data in bytes, and the largest frame (kind plus body).</summary>
    public const int MaxNameBytes = 255, MaxDataBytes = 1 << 20, MaxFrame = MaxDataBytes + 64;

    public const int InboxMessages = 4096, InboxBytes = 16 << 20, OutgoingBytes = 4 << 20;

    public const int MaxPendingConnections = 16, SecretBytes = 16, GameIdBytes = 8, PlayerBlock = 65536;

    /// <summary>Length of a machine's secret hash (SHA-256).</summary>
    public const int HashBytes = 32;

    /// <summary>Highest machine number (a player id must fit in a positive int).</summary>
    public const int MaxMachineNumber = 32767;

    /// <summary>Marks the start of Hello and Rejoin bodies so a stray connection is recognised early ("BNET").</summary>
    public const uint Mark = 0x54454E42;

    /// <summary>The game name <c>StartNetGame</c> uses when the program has no <c>AppTitle</c> and no file name.</summary>
    public const string DefaultGameName = "Bolt";

    /// <summary>What <c>NetPlayerName</c> answers for player 0 (everyone) and for an id this machine does not know.</summary>
    public const string AllPlayersName = "<all>", UnknownPlayerName = "<unknown>";

    /// <summary>Starts the name of every thread of a net game, so they can be told apart from others.</summary>
    public const string ThreadPrefix = "Bolt.Net ";

    /// <summary>How long leaving the game waits for each of its threads once every connection is closed.</summary>
    public const int ThreadJoinMilliseconds = 2000;

    /// <summary>A connection's writer writes a frame in chunks of this size; a chunk that makes no progress for the silence
    /// timeout ends the connection.</summary>
    public const int WriteChunkBytes = 64 << 10;

    /// <summary>A connection's watchdog looks this many times within the shortest bound it keeps, but never more often than
    /// every <see cref="WatchMinMilliseconds"/> or less often than every <see cref="WatchMaxMilliseconds"/>.</summary>
    public const int WatchSteps = 8, WatchMinMilliseconds = 10, WatchMaxMilliseconds = 250;

    /// <summary>Most distinct games one search keeps (further answers are ignored), and the size of every buffer a search
    /// datagram is received into (larger than the longest query or answer, so a longer datagram never parses).</summary>
    public const int MaxFoundGames = 64, SearchBufferBytes = 512;

    /// <summary>The player id of player <paramref name="n"/> created by <paramref name="machine"/> (machine 1..32767, n 1..65535).</summary>
    public static int PlayerId(int machine, int n) => machine * PlayerBlock + n;

    /// <summary>The machine that created a player id; 0 for ids below the first block.</summary>
    public static int MachineOf(int playerId) => playerId / PlayerBlock;

    /// <summary>The n of a player id within its machine's block (0 is no player).</summary>
    public static int NumberOf(int playerId) => playerId % PlayerBlock;
}
