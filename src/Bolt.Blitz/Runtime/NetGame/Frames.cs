namespace Bolt.Blitz.NetGame;

/// <summary>The kind byte that follows a frame's length.</summary>
internal enum FrameKind : byte
{
    Hello = 1, Welcome, Refuse, PlayerCreated, PlayerDeleted, MachineJoined, MachineLeft,
    Message, Ping, Goodbye, Removed, Rejoin, RejoinAccepted,
}

/// <summary>Why a host refuses a Hello or Rejoin.</summary>
internal enum RefuseReason : byte { VersionDiffers = 1, NameDiffers, GameFull, NotHost, UnknownMachine, BadSecret }

/// <summary>Raised when bytes from the network break the protocol; closes that one connection.</summary>
internal sealed class NetProtocolException(string what) : Exception(what);

/// <summary>One machine of the game. Address is 4 (IPv4) or 16 (IPv6) bytes; SecretHash is 32 bytes.</summary>
internal readonly record struct MachineInfo(int Number, byte[] Address, int Port, byte[] SecretHash);

internal readonly record struct PlayerInfo(int Id, string Name);

/// <summary>A decoded protocol frame. Records over arrays compare arrays by reference.</summary>
internal abstract record Frame;

internal sealed record Hello(ushort Version, string GameName, int MigrationPort) : Frame;

internal sealed record Welcome(int Machine, byte[] Secret, byte[] GameId, MachineInfo[] Machines, PlayerInfo[] Players) : Frame;

internal sealed record Refuse(RefuseReason Reason) : Frame;

internal sealed record PlayerCreated(int Id, string Name) : Frame;

internal sealed record PlayerDeleted(int Id) : Frame;

internal sealed record MachineJoined(MachineInfo Machine) : Frame;

internal sealed record MachineLeft(int Number) : Frame;

internal sealed record Message(int From, int To, sbyte Type, bool Reliable, byte[] Data) : Frame;

internal sealed record Ping : Frame;

internal sealed record Goodbye : Frame;

internal sealed record Removed : Frame;

internal sealed record Rejoin(ushort Version, int Machine, byte[] Secret, PlayerInfo[] Players) : Frame;

internal sealed record RejoinAccepted(MachineInfo[] Machines, PlayerInfo[] Players) : Frame;
