# Multiplayer (net game) commands Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Blitz3D's 14 net game commands work between Bolt programs on Windows, Linux and macOS, with Blitz3D's meaning, on Bolt's own TCP session layer.

**Architecture:** A new internal namespace `Bolt.Blitz.NetGame` in `src/Bolt.Blitz/Runtime/NetGame/` holds a pure frame codec, a small transport seam (TCP and in-memory), a `NetSession` (host relay, players, bounded queues, keep-alive, host migration) and a UDP search layer. `NetGameCommands` is a thin command class over a per-run disposable state. Nothing of it is touched by a program that uses none of the commands.

**Tech Stack:** .NET 10, `System.Net.Sockets`, `System.Security.Cryptography` (SHA-256, random bytes), xUnit 2.9.3. No new package.

**Spec:** `docs/superpowers/specs/2026-12-06-multiplayer-design.md` (read it first; it is the authority for behaviour). Reference source, read-only: `%LOCALAPPDATA%/Bolt/corpus/6beb288cb5962393684a59a4a44ac11524894939/bbruntime/multiplay.cpp`.

## Global Constraints

- Never modify, run or commit anything under `Original/`, `My Code/`, `External/`, `.superpowers/`, or in the corpus. Push nothing. Merge nothing. Do not touch the branch `claude/sockets-a7fa52` or its files.
- No oracle runs for these commands. Never fetch anything from the web. No new NuGet package.
- Build must end with `0 Warning(s)` and `0 Error(s)`: `dotnet build` (warnings are errors).
- Tests: loopback only; every listener and UDP socket in a test binds `IPAddress.Loopback` on port 0 (system-chosen) through `NetGameOptions`; no outside host; no broadcast (tests give `SearchTargets`); no firewall prompt; no sound; never kill or count processes by name. Every wait in a test has a time bound (fail, do not hang); timeouts are shortened through `NetGameOptions`, never by sleeping for the production values.
- A program that uses no net command creates no socket, no thread and no `NetGameState`.
- The compiler stays on `System.Linq.Expressions`; commands are `[BlitzCommand]` static methods in a `[BlitzCommands]` class, as `BankCommands.cs` shows. Command names and parameters are those of `src/Bolt.Blitz/Commands/blitz3d-commands.txt`.
- Runtime errors are `BlitzRuntimeException` with exactly `Multiplayer game already started` or `Multiplayer game not started`.
- No string used as a code: kinds and reasons are enums; numbers are named constants in `NetLimits`.
- Everything read from the network is checked before use; a violation throws `NetProtocolException` (internal), which closes that connection only. No network input may cause an allocation larger than `NetLimits.MaxFrame`.
- Strings on the wire are bytes by `Encoding.Latin1`, as `StreamCommands.WriteString` does.
- Shared files (`docs/blitz-differences.md`, `docs/reports/command-coverage.md`, `tests/Bolt.Blitz.Tests/Commands/BuiltInSignatureTests.cs`, `tools/Bolt.Cli/CliArguments.cs`): smallest possible edits, appended where the file allows.
- Commit after every task; messages end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`.

## Review Focus

1. **A program that stops calling `RecvNetMsg`** (paused, loading): it stays in the game until its inbox is full, then it alone receives 200; the others see 101 for its players and go on. Test in Task 4.
2. **The host process dies without goodbye in a two-machine game**: the survivor receives 101 for the host's players, then 102, and can go on creating players and sending. Test in Task 5.
3. **`StopNetGame` then `HostNetGame` again in the same run, and a run that ends with a game open**: all threads and sockets of the old game are gone (the same port can be bound again at once). Tests in Task 3 and Task 7.
4. **`JoinNetGame` to an address where nothing listens or nothing answers**: returns 0 within the connect timeout; never hangs. Test in Task 3.
5. **Odd strings**: empty player name, empty data, data with a NUL byte, characters above 255 (become `?` as in `WriteString`): all round-trip without error. Test in Task 7.

---

## File Structure

| File | Responsibility |
|---|---|
| `src/Bolt.Blitz/Runtime/NetGame/NetLimits.cs` (create) | every number of the spec's "Limits", ports and protocol version |
| `src/Bolt.Blitz/Runtime/NetGame/Frames.cs` (create) | frame records, `FrameKind`, `RefuseReason`, `NetProtocolException` |
| `src/Bolt.Blitz/Runtime/NetGame/FrameCodec.cs` (create) | bytes to frames and back, with all checks |
| `src/Bolt.Blitz/Runtime/NetGame/Transport.cs` (create) | the seam: `INetTransport`, `INetListener`, `INetConnection`; `TcpTransport` |
| `src/Bolt.Blitz/Runtime/NetGame/NetGameOptions.cs` (create) | public options (`BlitzRunOptions.NetGame`) |
| `src/Bolt.Blitz/Runtime/NetGame/NetSession.cs` and `NetSession.*.cs` partials (create) | the session: `.Host.cs` relay and checks, `.Peer.cs` joiner side, `.Migration.cs`, `.Inbox.cs` |
| `src/Bolt.Blitz/Runtime/NetGame/GameSearch.cs` (create) | UDP query, answer, deduplication |
| `src/Bolt.Blitz/Runtime/Commands/NetGameCommands.cs` (create) | the 14 commands and `NetGameState` |
| `src/Bolt.Blitz/Runtime/BlitzRunOptions.cs` (modify) | `NetGame` property |
| `tools/Bolt.Cli/CliArguments.cs`, `Program.cs` (modify) | `--net-host`, `--net-join`, `--net-port` |
| `tests/Bolt.Blitz.Tests/NetGame/` (create) | `MemoryTransport.cs`, `FrameCodecTests.cs`, `NetSessionTests.cs`, `HostilePeerTests.cs`, `MigrationTests.cs`, `GameSearchTests.cs`, `NetGameCommandsTests.cs`, `NetTestKit.cs` |
| `samples/blitz/netgame.bb` (create) | the two-player sample |
| `docs/blitz-differences.md`, `docs/reports/command-coverage.md`, `docs/reports/multiplayer.md` | docs |

All `NetGame` types are `internal` except `NetGameOptions` and its enum.

---

### Task 1: Limits, frames and codec

**Files:**
- Create: `NetLimits.cs`, `Frames.cs`, `FrameCodec.cs` (paths above)
- Test: `tests/Bolt.Blitz.Tests/NetGame/FrameCodecTests.cs`

**Interfaces (Produces):**

```csharp
namespace Bolt.Blitz.NetGame;
static class NetLimits
{
    public const ushort ProtocolVersion = 1;
    public const int DefaultPort = 47700, PortCount = 8;
    public const int MaxMachines = 32, MaxLivePlayersPerMachine = 64, MaxPlayersEverPerMachine = 65535;
    public const int MaxNameBytes = 255, MaxDataBytes = 1 << 20, MaxFrame = MaxDataBytes + 64;
    public const int InboxMessages = 4096, InboxBytes = 16 << 20, OutgoingBytes = 4 << 20;
    public const int MaxPendingConnections = 16, SecretBytes = 16, GameIdBytes = 8, PlayerBlock = 65536;
    public static int PlayerId(int machine, int n) => machine * PlayerBlock + n;   // machine 1..32767, n 1..65535
    public static int MachineOf(int playerId) => playerId / PlayerBlock;            // 0 for ids below the first block
}
enum FrameKind : byte { Hello = 1, Welcome, Refuse, PlayerCreated, PlayerDeleted, MachineJoined, MachineLeft, Message, Ping, Goodbye, Removed, Rejoin, RejoinAccepted }
enum RefuseReason : byte { VersionDiffers = 1, NameDiffers, GameFull, NotHost, UnknownMachine, BadSecret }
sealed class NetProtocolException(string what) : Exception(what);
readonly record struct MachineInfo(int Number, byte[] Address, int Port, byte[] SecretHash);   // Address: 4 or 16 bytes
readonly record struct PlayerInfo(int Id, string Name);
abstract record Frame;
sealed record Hello(ushort Version, string GameName, int MigrationPort) : Frame;
sealed record Welcome(int Machine, byte[] Secret, byte[] GameId, MachineInfo[] Machines, PlayerInfo[] Players) : Frame;
sealed record Refuse(RefuseReason Reason) : Frame;
sealed record PlayerCreated(int Id, string Name) : Frame;
sealed record PlayerDeleted(int Id) : Frame;
sealed record MachineJoined(MachineInfo Machine) : Frame;
sealed record MachineLeft(int Number) : Frame;
sealed record Message(int From, int To, sbyte Type, bool Reliable, byte[] Data) : Frame;
sealed record Ping : Frame;  sealed record Goodbye : Frame;  sealed record Removed : Frame;
sealed record Rejoin(ushort Version, int Machine, byte[] Secret, PlayerInfo[] Players) : Frame;
sealed record RejoinAccepted(MachineInfo[] Machines, PlayerInfo[] Players) : Frame;
static class FrameCodec
{
    public static byte[] Write(Frame frame);                         // whole frame: 4-byte LE length (kind + body), kind, body
    public static Frame Parse(ReadOnlySpan<byte> kindAndBody);       // throws NetProtocolException
    public static Frame? Read(Stream stream);                        // null at a clean end of stream; throws NetProtocolException; IOException passes through
}
```

`Hello` and `Rejoin` bodies begin with the 4-byte mark (`NetLimits.Mark`, a named `uint` constant) and the version, so `Parse` of a hello with another version still returns the `Hello` (the session refuses it), while a wrong mark throws. `Read` checks the length (1..`MaxFrame`) before allocating. `Parse` checks: kind known; body fully consumed and not short; names at most `MaxNameBytes`; data at most `MaxDataBytes`; machine arrays at most `MaxMachines`; player arrays at most `MaxMachines * MaxLivePlayersPerMachine`; address length 4 or 16; port 0..65535; secret, hash (32) and game id lengths exact; machine numbers 1..32767; player ids positive.

- [ ] **Step 1: Write the failing tests** in `FrameCodecTests.cs`:
  - `Every_frame_round_trips` (theory over one instance of each record, including `Message` with empty data, data of `MaxDataBytes`, type -56, name of 255 bytes of `é`): `Parse(Write(f)[4..])` equals `f` field by field (arrays by content).
  - `Read_returns_frames_in_order_then_null` over a `MemoryStream` of three frames.
  - `Oversized_length_is_refused_before_allocation`: stream with length `MaxFrame + 1` and no body throws `NetProtocolException` (not `EndOfStreamException`, not `OutOfMemoryException`); also length 0 and length `0xFFFFFFFF`.
  - `Malformed_bodies_throw` (theory): unknown kind 0 and 200; truncated body of each kind; trailing extra byte; name length 256; data length field larger than the body; 33 machines; address length 5; wrong mark in hello.
  - `Stream_ending_mid_frame_throws_NetProtocolException`.
  - `PlayerId_and_MachineOf_agree`: `MachineOf(PlayerId(3, 7)) == 3`, `PlayerId(1,1) == 65537`, `MachineOf(5) == 0`.
- [ ] **Step 2: Run** `dotnet test tests/Bolt.Blitz.Tests --filter FullyQualifiedName~FrameCodecTests` and see them fail to compile.
- [ ] **Step 3: Implement** the three files. Little-endian with `BinaryPrimitives`; strings as 1-byte length + Latin-1 bytes; data as 4-byte length + bytes.
- [ ] **Step 4: Run** the same filter: all pass. `dotnet build`: 0 warnings.
- [ ] **Step 5: Commit** `Multiplayer: frame codec and limits`.

---

### Task 2: Transport seam

**Files:**
- Create: `src/Bolt.Blitz/Runtime/NetGame/Transport.cs`, `tests/Bolt.Blitz.Tests/NetGame/MemoryTransport.cs`
- Test: `tests/Bolt.Blitz.Tests/NetGame/TransportTests.cs`

**Interfaces (Produces):**

```csharp
interface INetConnection : IDisposable
{
    Stream Stream { get; }            // blocking reads and writes; Dispose unblocks both (they then throw IOException or ObjectDisposedException)
    IPAddress RemoteAddress { get; }
}
interface INetListener : IDisposable
{
    int Port { get; }                                  // the real port after binding
    INetConnection? Accept();                          // blocks; null once disposed
}
interface INetTransport
{
    INetListener? Listen(IPAddress bind, int port);    // null when the port cannot be bound
    INetConnection? Connect(IPAddress address, int port, TimeSpan timeout);   // null on refusal or timeout
}
sealed class TcpTransport : INetTransport { public static readonly TcpTransport Instance; }
// tests:
sealed class MemoryTransport : INetTransport           // ports are keys in a dictionary; port 0 gives the next free number from 50000
{
    public void Cut(int port);                         // disposes the listener on that port and every connection made through it, on both ends, without any frame
    public int Connections { get; }                    // live connection pairs
}
```

`TcpTransport`: `NoDelay = true`; listener backlog `MaxPendingConnections`; no `ReuseAddress` (a second host on a busy port must fail). `MemoryTransport` connections are two bounded pipes (64 KiB each way, so a peer that never reads blocks the writer as TCP does).

- [ ] **Step 1: Tests** (each as a theory over both transports, TCP on loopback port 0): `Bytes_written_on_one_end_are_read_on_the_other_both_ways`; `Listen_on_a_busy_port_returns_null`; `Connect_to_a_port_nobody_listens_on_returns_null_within_the_timeout` (timeout 500 ms, assert under 3 s); `Dispose_unblocks_a_blocked_read_and_Accept`; `Port_reports_the_bound_port_for_port_0`. Memory only: `Cut_ends_both_ends_without_data`; `A_writer_blocks_when_the_reader_does_not_read_and_Dispose_frees_it`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TransportTests`: fails to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run**: pass. Build: 0 warnings.
- [ ] **Step 5: Commit** `Multiplayer: transport seam (TCP and in-memory)`.

---

### Task 3: Session: host, join, players, messages

**Files:**
- Create: `NetGameOptions.cs`, `NetSession.cs`, `NetSession.Host.cs`, `NetSession.Peer.cs`, `NetSession.Inbox.cs`; modify `BlitzRunOptions.cs` (add `public NetGameOptions NetGame { get; } = new();`)
- Test: `tests/Bolt.Blitz.Tests/NetGame/NetSessionTests.cs`, `NetTestKit.cs`

**Interfaces:**
- Consumes: Task 1 frames and codec; Task 2 seam.
- Produces:

```csharp
namespace Bolt.Blitz;
public enum NetGameStart { Search, Host, Join }
public sealed class NetGameOptions
{
    public NetGameStart Start { get; set; } = NetGameStart.Search;   // StartNetGame only
    public string JoinAddress { get; set; } = "";                    // for Start = Join
    public int Port { get; set; } = 47700;                           // first port; 0 = system-chosen (tests)
    public IPAddress BindAddress { get; set; } = IPAddress.Any;
    public IList<IPEndPoint>? SearchTargets { get; set; }            // null: broadcast of every interface and loopback, PortCount ports from Port
    public TimeSpan SearchTime { get; set; } = TimeSpan.FromSeconds(1);
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(5);
    public TimeSpan PingAfter { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan SilenceTimeout { get; set; } = TimeSpan.FromSeconds(10);
    public TimeSpan HostProbeTimeout { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan RejoinWindow { get; set; } = TimeSpan.FromSeconds(5);
    public TimeSpan RejoinAnswerTimeout { get; set; } = TimeSpan.FromSeconds(15);
    public TimeSpan StopFlush { get; set; } = TimeSpan.FromSeconds(1);
}
namespace Bolt.Blitz.NetGame;
readonly record struct NetMessage(int Type, int From, int To, byte[] Data);
sealed partial class NetSession : IDisposable
{
    public const int NewPlayer = 100, PlayerLeft = 101, NowHost = 102, SessionLost = 200, UnknownPlayer = -1;
    public static NetSession? Host(string gameName, NetGameOptions options, INetTransport transport);
    public static NetSession? Join(string gameName, IPAddress address, int port, NetGameOptions options, INetTransport transport, out RefuseReason? refused);
    public bool IsHost { get; }
    public int Port { get; }            // host: the game port; joiner: its migration listener's port
    public byte[] GameId { get; }
    public string GameName { get; }
    public int PlayerCount { get; }     // network knowledge, for search answers
    public bool Lost { get; }           // true once 200 was queued
    public int CreatePlayer(string name);           // 0 on failure
    public void DeletePlayer(int id);
    public string PlayerName(int id);               // "<all>", "<unknown>"
    public bool PlayerLocal(int id);
    public bool Send(int type, byte[] data, int from, int to, bool reliable);
    public bool Receive(out NetMessage message);    // RecvNetMsg's loop: pending new players first, type 0 swallowed, local senders dropped
    public void Dispose();                          // goodbye, flush up to StopFlush, close everything, join threads; idempotent
}
```

Decisions the tests do not settle:
- `Host` tries `Port`, then the next `PortCount - 1` ports (only `Port` itself when it is 0); returns null when the name is over `MaxNameBytes` or nothing binds.
- Two tables: the *network* table (updated by reader threads on arrival, under a lock; used for `Send`'s `to` check, relaying and checks) and the *program* table (changed only by `CreatePlayer`, `DeletePlayer`, `Receive`). The inbox holds records in arrival order: created, deleted, message, now-host, lost. `Receive` applies a created record to the program table and appends to the pending-new-players list, which is always served first.
- At joining, the welcome's players go into both tables and the pending list at once.
- `Send` type is `(sbyte)type`. Returns false after `Lost`. For `to` owned by this machine it returns true and sends nothing.
- Threads: one reader per connection, one writer per connection draining its bounded outgoing queue (pings from the writer), one accept thread; all `IsBackground`, all named with a `NetLimits` constant prefix so tests can assert none is left.
- The host checks every frame from a joiner per the spec's "Checking"; the joiner checks the host; violation closes the connection (host side: machine left; joiner side: `Lost`; migration comes in Task 5, so for now any loss of the host queues 200).
- A joiner's hello includes a migration port; in this task the joiner opens the listener (bind `BindAddress`, port 0) but nothing accepts on it yet.
- A broadcast is handed out once per machine with at least one local player; a machine without local players queues no user messages.
- `MachineInfo.Address` is the joiner's address as the host sees it; `SecretHash` is SHA-256 of the 16 random bytes given in the welcome.

`NetTestKit`: `Options()` returning `NetGameOptions` with loopback bind, port 0 and all timeouts at 200 to 500 ms; `Until(Func<bool>, int ms = 5000)` polling assert; `Drain(session)` returning all waiting messages as `"type from to data"` strings; `AssertNoNetThreads()`.

- [ ] **Step 1: Write the failing tests** (in-memory transport unless marked TCP):
  - `Host_then_join_gives_host_and_joiner` (TCP and memory): `IsHost`, refused null, a second `Host` on the same port returns null.
  - `Join_with_another_name_is_refused_NameDiffers`; `Join_is_case_sensitive`; `Join_with_another_version_is_refused_VersionDiffers` (raw hello with version 2 gets a `Refuse` frame).
  - `Join_where_nothing_listens_returns_null_in_time` (TCP, under 3 s). *(Review Focus 4)*
  - `The_33rd_machine_is_refused_GameFull`.
  - `Player_ids_are_machine_times_65536_plus_n_and_never_reused`: host creates 65537, 65538; deletes and creates 65539; joiner's first is 131073.
  - `A_new_remote_player_arrives_as_100_with_its_id_and_name`: before `Receive` on the other side `PlayerName` is `<unknown>`; after it, the name; `PlayerLocal` 0 there, 1 at home.
  - `A_joiner_receives_100_for_every_player_already_in_the_game`, before any other message.
  - `Pending_new_players_come_before_older_messages`: host has a player A; joiner J has a player; A sends 1 message to all, then the host creates B; after both arrived at J, `Drain` gives `100 B`, then the message.
  - `Delete_gives_101_with_the_id_and_the_name_goes_unknown_after`; `Deleting_a_remote_player_only_forgets_it_here`; `Deleting_an_unknown_id_does_nothing`.
  - `Broadcast_reaches_every_other_machine_once_and_not_the_sender` (three machines; sender machine with two local players sees nothing).
  - `A_message_to_one_player_reaches_only_its_machine` (joiner to joiner through the host; `NetMsgTo` is the id).
  - `Messages_from_one_sender_keep_their_order` (500 reliable messages).
  - `Send_returns_0_for_a_from_that_is_not_local_for_an_unknown_to_and_for_data_over_the_limit`; `Send_to_a_player_whose_100_is_still_waiting_returns_1`.
  - `Type_travels_as_a_signed_byte`: 200 arrives as -56, 256+5 as 5; `Type_0_is_swallowed`: after sending type 0 then type 7, one `Receive` returns the 7.
  - `A_machine_without_local_players_gets_system_messages_but_no_user_messages`.
  - `CreatePlayer_fails_beyond_64_live_and_for_a_name_over_255_bytes`.
  - `A_joiner_that_leaves_gives_101_for_each_of_its_players`; `A_cut_joiner_gives_101` (`MemoryTransport.Cut` is not usable for one joiner: dispose the joiner's connection through a test hook `internal void TestCutConnections()`).
  - `Silence_is_noticed`: a raw connection that completes the hello and then sends nothing is removed after `SilenceTimeout`; a real idle joiner is not (pings).
  - `Host_loss_gives_200_and_then_sends_and_receives_return_0` (replaced by migration in Task 5 for the goodbye and dead-host cases; keep the test for the "host broke the protocol" case by having a fake host send an unknown kind).
  - `Dispose_frees_the_port_and_leaves_no_thread` (TCP): host with two joiners, dispose all, `Host` again on the same port succeeds at once, `AssertNoNetThreads()`. *(Review Focus 3)*
  - Mutation notes in comments: the relay test fails if the host stops forwarding; the order test fails if pending players are not served first; the local-sender test fails if the filter is removed.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~NetSessionTests`: fails to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter three times in a row: all pass each time (no flakiness). Build: 0 warnings.
- [ ] **Step 5: Commit** `Multiplayer: session with host relay, players and messages`.

---

### Task 4: Bounds and hostile peers

**Files:**
- Modify: `NetSession.*.cs` as needed
- Test: `tests/Bolt.Blitz.Tests/NetGame/HostilePeerTests.cs`

**Interfaces:** Consumes Task 3. Produces nothing new except `Removed` handling: a joiner that reads `Removed` queues 200.

Rules to implement or confirm (spec "Never blocking the program, never blocking the network" and "Limits"): inbox bound of `InboxMessages` records and `InboxBytes` of data, system records counted; full inbox drops unreliable messages; a reliable message or system record that does not fit makes this machine leave (goodbye as joiner; as host see below) and queue 200 as the last thing the program reads after what is already in the inbox. Outgoing queue bound `OutgoingBytes` plus one frame; full queue drops unreliable; a reliable frame that does not fit removes that machine (try to send `Removed`, close). On a listener at most `MaxPendingConnections` connections before a valid hello, each closed after `ConnectTimeout` without one; further connections are closed at once. A host whose own inbox overflows stops its game as `Dispose` would (the others then lose the host) and queues 200. (planner's call)

- [ ] **Step 1: Write the failing tests.** A helper `RawPeer` in the test file connects through the transport, can complete a valid hello, and writes arbitrary bytes. Every test asserts three things: the hostile connection is closed within 3 s; an honest joiner present in the game still exchanges a message with the host afterwards; where the hostile peer had players, the others receive 101 for them.
  - Before the hello: `Wrong_mark`, `Garbage_bytes`, `Length_of_4_GiB`, `Hello_never_finished` (closed after `ConnectTimeout`), `Seventeen_half_open_connections` (the 17th is closed at once, and an honest join still succeeds after the others time out).
  - After the hello: `Unknown_kind`, `Truncated_frame_then_silence`, `PlayerCreated_with_an_id_of_another_machine`, `PlayerCreated_with_id_0_or_negative`, `A_65th_live_player`, `Message_with_a_from_that_is_not_its_player`, `Message_with_a_from_of_another_machine`, `PlayerDeleted_for_a_player_of_another_machine`, `A_host_only_frame_from_a_joiner` (`Welcome`, `MachineJoined`, `RejoinAccepted`), `A_second_Hello`.
  - `A_peer_that_never_reads_is_removed_and_memory_stays_bounded`: the raw peer stops reading; the host broadcasts reliable 64 KiB messages until `Send` has been called for 3 times `OutgoingBytes`; the peer's connection is closed; `GC.GetTotalMemory(true)` grew by less than 4 times `OutgoingBytes`; unreliable messages to it before that are dropped without closing.
  - `A_flood_of_unreliable_messages_is_dropped_when_the_inbox_is_full`: 5000 unreliable messages to a session that does not call `Receive`; then `Drain` returns at most `InboxMessages`, the session is not `Lost`.
  - `A_program_that_stops_receiving_gets_200_alone`: joiner B never calls `Receive`; A sends reliable messages past `InboxMessages`; B becomes `Lost` and `Drain(B)` ends with `200`; the host and A receive 101 for B's players and still exchange messages. *(Review Focus 1)*
  - Hostile host (a `RawPeer` listening): `Welcome_with_a_player_in_the_joiners_own_block`, `Welcome_with_33_machines` (join returns null), `A_frame_only_joiners_send` after the welcome, `Oversized_length` (joiner `Lost`, 200).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~HostilePeerTests`: see which fail.
- [ ] **Step 3: Implement** what is missing.
- [ ] **Step 4: Run** the filter and Task 3's filter: pass. Build: 0 warnings.
- [ ] **Step 5: Commit** `Multiplayer: queue bounds and hostile-peer checks`.

---

### Task 5: Host migration

**Files:**
- Create: `NetSession.Migration.cs`; modify the other partials
- Test: `tests/Bolt.Blitz.Tests/NetGame/MigrationTests.cs`

**Interfaces:** Consumes Tasks 1 to 4. Produces: no new public member; `NetSession.IsHost` becomes true on the successor.

Implement the spec's "Host migration" section exactly, including its table of four ways to lose the host. Points the spec leaves to this plan:
- The joiner's migration listener accepts from the moment of joining. A connection on it must send `Rejoin` as its first frame within `ConnectTimeout` (the pending-connection bounds of Task 4 apply). While this machine is not host and has not lost its host, the rejoin is held (at most `MaxMachines` held, each up to `RejoinAnswerTimeout`), then answered `RejoinAccepted` or `Refuse(NotHost)`.
- Refusals: version differs `VersionDiffers`; machine number not in the list, or already rejoined, `UnknownMachine`; SHA-256 of the secret not equal to the listed hash `BadSecret`; players outside that machine's block or over the limits: close.
- On becoming host the successor: marks itself host; queues 101 for the old host's players, then 102; keeps the machine list minus the old host; continues machine numbering after the highest number in its list; after `RejoinWindow` treats machines that have not rejoined as left (101s) and tells the rejoined ones with `MachineLeft`.
- `RejoinAccepted` carries the new host's machine and player lists; the rejoining machine reconciles its network table to it: players in its table but not in the list are queued as deleted (101), players in the list but not in its table as created (100). Its own players are announced in its `Rejoin` and need no new 100 elsewhere when already known there.
- The probe of the old host is a plain `Connect` to the address and port it was reached at, closed at once; the host's accept side treats it as one more pending connection.
- Messages sent between losing the host and `RejoinAccepted` wait in the outgoing queue (same bound) and go out after it.
- The address used for the successor: the list's address, or the old host's address when the list's is loopback (`IPAddress.IsLoopback`).

- [ ] **Step 1: Write the failing tests** (memory transport; TCP where marked):
  - `Host_says_goodbye_and_the_lowest_machine_becomes_host` (host + three joiners with one player each): machine 2 drains `101 hostPlayer` then `102`; machines 3 and 4 drain `101 hostPlayer` and no 102 and no 200; afterwards a broadcast from 4 reaches 2 and 3; a message from 3 to 4's player arrives; a new machine can `Join` machine 2's `Port`.
  - `Player_ids_and_names_survive_migration`, and a player created after it on machine 3 gets the next `n` of block 3.
  - `Two_machine_game_host_dies_without_goodbye` (TCP; cut by `TestCutConnections` on the host and disposing its listener): the survivor drains 101 then 102, `IsHost`, `CreatePlayer` works, a third machine can join it. *(Review Focus 2)*
  - `Only_one_joiner_is_cut_off`: cut joiner 3's connection only; 3 drains 200 and is `Lost`; the host and 2 see 101 for 3's players and go on; 2 is not host.
  - `The_successor_alone_is_cut_off`: machine 2 drains 200, not 102.
  - `A_removed_machine_does_not_migrate`: after `Removed` it drains 200.
  - `An_early_rejoin_is_held_until_the_successor_notices`: cut the host from machine 3 first (and make the probe fail by disposing the host's listener), from machine 2 only 300 ms later: 3 is accepted.
  - `A_rejoin_to_a_successor_whose_host_lives_is_refused_NotHost` after the holding time (raw peer with a valid secret).
  - `A_rejoin_with_a_wrong_secret_or_as_another_machine_is_refused` (raw peer that was a real member using machine 3's number with its own secret): `BadSecret`; the real machine 3 then rejoins fine.
  - `A_machine_that_does_not_rejoin_in_the_window_is_dropped_with_101`, and its late rejoin is refused and it drains 200.
  - `The_successor_died_with_the_host_everyone_gets_200`.
  - `Messages_sent_during_migration_arrive_after_it`.
  - `A_second_migration_works` (the new host leaves too).
  - `Dispose_during_migration_leaves_no_thread`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~MigrationTests`: fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter three times, then all `NetGame` tests: pass. Build: 0 warnings.
- [ ] **Step 5: Commit** `Multiplayer: host migration`.

---

### Task 6: Finding games

**Files:**
- Create: `GameSearch.cs`; modify `NetSession.Host.cs` and `NetSession.Migration.cs` (start and stop the answerer)
- Test: `tests/Bolt.Blitz.Tests/NetGame/GameSearchTests.cs`

**Interfaces:**
- Consumes: `NetSession.GameName`, `GameId`, `Port`, `PlayerCount`, `IsHost`.
- Produces:

```csharp
readonly record struct FoundGame(IPAddress Address, int Port, int Players, byte[] GameId);
static class GameSearch
{
    public const int MaxAnswersPerSecond = 20;
    // Sends the query to the targets (options.SearchTargets, or the broadcast address of every up IPv4 interface plus loopback, on PortCount ports from options.Port), collects for options.SearchTime.
    public static IReadOnlyList<FoundGame> Find(string gameName, NetGameOptions options);
    // The query to one address (PortCount ports from options.Port, or just `port` when given); first answer wins. Null when none in SearchTime.
    public static FoundGame? Ask(string gameName, IPAddress address, int? port, NetGameOptions options);
    public static bool TryParseAddress(string text, out string host, out int? port);   // "1.2.3.4", "1.2.3.4:47701", "name", "name:47701", "[::1]:47701"; false for "" and bad ports
}
sealed class SearchAnswerer : IDisposable   // owned by a hosting NetSession
{
    public static SearchAnswerer? Start(NetSession session, IPAddress bind, int preferredPort, NetGameOptions options);  // UDP on preferredPort; when taken (or after migration) the first free of the PortCount ports from options.Port; null when none binds (the game still runs)
    public int Port { get; }
}
// NetSession gains: public int SearchPort { get; }   // 0 when there is no answerer
```

Wire: query = mark, version, kind byte, name, 12 bytes of zero padding; answer = mark, version, kind byte, name, game id (8), TCP port (2), players (2). Both parsed with full checks; anything else is ignored silently. A query with another version or another name gets no answer. `Find` deduplicates by game id, keeping a loopback address when one answered, else the first; orders by address bytes then port. The answerer counts answers per second and stays silent beyond `MaxAnswersPerSecond`. Sockets set `EnableBroadcast` only when `SearchTargets` is null. When `options.Port` is 0 the answerer binds port 0.

- [ ] **Step 1: Write the failing tests** (all with `SearchTargets` on loopback):
  - `No_game_gives_an_empty_list_after_about_SearchTime`.
  - `A_hosted_game_is_found_with_its_tcp_port_and_player_count`.
  - `A_game_of_another_name_or_case_is_not_found`.
  - `Two_games_of_one_name_are_both_found_ordered`.
  - `One_game_reached_by_two_routes_is_listed_once`: targets list the same answerer twice (`127.0.0.1` and `::1` if bound, else the same endpoint twice).
  - `Garbage_and_wrong_version_queries_get_no_answer_and_do_no_harm`: 100 random datagrams, then a real search still succeeds.
  - `Garbage_answers_are_ignored`: a fake answerer among the targets sends junk and an oversized datagram.
  - `More_than_20_queries_a_second_get_at_most_20_answers`.
  - `Ask_returns_the_tcp_port`, and `null` in time when nothing answers.
  - `After_migration_the_new_host_answers_searches_with_its_port`.
  - `Dispose_of_the_session_closes_the_udp_socket` (the same UDP port binds again).
  - `TryParseAddress_cases` (theory with the forms above, plus `":5"`, `"a:b"`, `"a:70000"` false).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~GameSearchTests`: fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run**: pass. Build: 0 warnings.
- [ ] **Step 5: Commit** `Multiplayer: finding games on the local network`.

---

### Task 7: The 14 commands, StartNetGame and the CLI flags

**Files:**
- Create: `src/Bolt.Blitz/Runtime/Commands/NetGameCommands.cs`
- Modify: `tools/Bolt.Cli/CliArguments.cs`, `tools/Bolt.Cli/Program.cs` (and the CLI help text and its tests under `tests/Bolt.Blitz.Tests/Cli/`); whatever gives the runtime the program's file name; `tests/Bolt.Blitz.Tests/Commands/BuiltInSignatureTests.cs` only if it lists implemented commands
- Test: `tests/Bolt.Blitz.Tests/NetGame/NetGameCommandsTests.cs`

**Interfaces:**
- Consumes: `NetSession`, `GameSearch`, `NetGameOptions`, `TcpTransport`.
- Produces:

```csharp
namespace Bolt.Blitz;
public sealed class NetGameState : IDisposable   // runtime.State<NetGameState>(); Dispose stops the game
{
    internal NetSession? Session;
    internal int MsgType, MsgFrom = -1, MsgTo; internal string MsgData = "";
    internal INetTransport Transport = TcpTransport.Instance;   // tests replace it
}
[BlitzCommands] public static class NetGameCommands
{
    [BlitzCommand] public static int StartNetGame(BlitzRuntime runtime);
    [BlitzCommand] public static int HostNetGame(BlitzRuntime runtime, string game_name);
    [BlitzCommand] public static int JoinNetGame(BlitzRuntime runtime, string game_name, string ip_address);
    [BlitzCommand] public static void StopNetGame(BlitzRuntime runtime);
    [BlitzCommand] public static int CreateNetPlayer(BlitzRuntime runtime, string name);
    [BlitzCommand] public static void DeleteNetPlayer(BlitzRuntime runtime, int player);
    [BlitzCommand] public static string NetPlayerName(BlitzRuntime runtime, int player);
    [BlitzCommand] public static int NetPlayerLocal(BlitzRuntime runtime, int player);
    [BlitzCommand] public static int SendNetMsg(BlitzRuntime runtime, int type, string msg, int from_player, int to_player = 0, int reliable = 1);
    [BlitzCommand] public static int RecvNetMsg(BlitzRuntime runtime);
    [BlitzCommand] public static int NetMsgType(BlitzRuntime runtime);
    [BlitzCommand] public static int NetMsgFrom(BlitzRuntime runtime);
    [BlitzCommand] public static int NetMsgTo(BlitzRuntime runtime);
    [BlitzCommand] public static string NetMsgData(BlitzRuntime runtime);
}
```

Decisions:
- Follow the command-class conventions of `BankCommands.cs` for how the runtime parameter and attributes are declared; check `CommandRegistry.cs` for how classes are found.
- `StartNetGame`: name = `AppTitle` text when not blank (see `SystemCommands.cs` for where it is kept), else the program's file name without extension, else `NetLimits.DefaultGameName` (a named constant, "Bolt"). By `options.Start`: `Host` hosts; `Join` joins `JoinAddress` (as `JoinNetGame`); `Search` runs `GameSearch.Find`: none hosts (return 2 or 0), one joins, several ask. The question, through `runtime.Host`: `WriteLine("Network games named \"" + name + "\":")`, one `WriteLine` per game `"{n}: {address} ({k} player|players)"` (the port is added as `:{port}` when two entries share an address), then `ReadLine("Game number: ")`; a trimmed integer in 1..count joins that game, anything else returns 0. The texts are named constants.
- `JoinNetGame`: empty (or blank) address: search and join as above, 0 when none. Otherwise `TryParseAddress` (false returns 0); the host part is an IP or is resolved with `Dns.GetHostAddresses` (failure returns 0; IPv4 preferred); with a port, join it; without, `GameSearch.Ask` then join its port, and when it gives nothing try `NetSession.Join` on each of the `PortCount` ports until one is not refused with `NameDiffers` and not null. In debug mode (`runtime.Debug`) a refusal reason goes to `runtime.Host.DebugLog` (wording free).
- `RecvNetMsg` resets the four values first (0, -1, 0, ""), raises when not started, and after `Receive` stores `Latin1.GetString(data)`.
- `NetMsg...`, `NetPlayerName` (`<all>`, `<unknown>`), `NetPlayerLocal` never raise and must not create a session; reading them with no game uses the state's values.
- Starting commands raise `Multiplayer game already started` when `Session` is not null (also after 200, until `StopNetGame`).
- CLI: `--net-host` (Start = Host), `--net-join <address>` (Start = Join, JoinAddress; missing value is an error `--net-join needs an address`), `--net-port <n>` (1..65535 else `--net-port needs a port from 1 to 65535`); `run` only; added to the usage text beside the other flags.

- [ ] **Step 1: Write the failing tests.** Two or three `BlitzRuntime`s in one process, each `new BlitzRuntime(new TestHost(...), options)` with `NetTestKit.Options()` copied into `options.NetGame` (give `NetGameOptions` an internal `CopyFrom` or build the run options in the kit), calling the static commands as `BankCommandsTests` does:
  - `Commands_before_a_game_raise_not_started` for the four that raise; the other six answer `0`, `-1`, `0`, `""`, `<unknown>`/`<all>`, `0` and create no thread.
  - `Starting_twice_raises_already_started` for each of the three starters, also after a 200.
  - `Host_returns_2_join_returns_1_failure_returns_0` (join a wrong name, a free port, an unparsable address `"a:b"`).
  - `JoinNetGame_with_a_port_in_the_address_and_without`: without uses `Ask` (set `SearchTargets`/`Port` so the host's search port is asked); with `ip:port` goes straight.
  - `JoinNetGame_with_an_empty_address_finds_the_game`; none found returns 0.
  - `StartNetGame_hosts_when_none_joins_when_one` with `AppTitle` set to the name on both runtimes; and with no `AppTitle` the file name is used (load two programs from text with `BlitzProgram.LoadFromText("tanks.bb", ...)` and run them, see below).
  - `StartNetGame_with_several_games_asks_and_joins_the_chosen`: `TestHost("2")`; the output seen by the host contains the heading and two numbered lines; returns 1 and the joined game is the second. With input `"x"`, `""` and `"3"` it returns 0.
  - `StartNetGame_follows_the_options_Host_and_Join`.
  - `The_whole_message_path_through_commands`: create players, send with defaults (`to` 0, reliable 1), `RecvNetMsg` on the other, the four accessors; then after a `RecvNetMsg` that returns 0 they read `0`, `-1`, `0`, `""`.
  - `Odd_strings_round_trip`: empty name, empty data, data `"a\0b"`, data with `Ж` arriving as `?`. *(Review Focus 5)*
  - `StopNetGame_then_HostNetGame_again_works_and_the_run_end_stops_the_game`: `runtime.Dispose()` with a game open frees the port and leaves no net thread. *(Review Focus 3)*
  - `A_program_without_net_commands_creates_no_state`: run a small Blitz program; assert the runtime never created `NetGameState` (add an internal `bool HasState<T>()` to `BlitzRuntime` if none exists) and `AssertNoNetThreads()`.
  - `Two_Blitz_programs_play`: two programs loaded with `BlitzProgram.LoadFromText` and run on two threads with `TestHost`s; the host program hosts, creates a player, waits (loop with `Delay 5`, giving up after 10 s by `MilliSecs`) for a 100, sends "ping" to it, waits for "pong", prints `ok`; the joiner does the mirror image. Assert both outputs end with `ok`. The port travels through `options.NetGame.Port` chosen by binding and releasing a loopback port in the test.
  - CLI: `--net-host`, `--net-join 1.2.3.4:5`, `--net-port 47800` parse into the options; the two error messages; the flags are refused for `check`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~NetGameCommandsTests` and the CLI tests: fail.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** all `NetGame` and `Cli` tests: pass. Build: 0 warnings.
- [ ] **Step 5: Commit** `Multiplayer: the 14 net game commands, StartNetGame search and CLI flags`.

---

### Task 8: Sample, documents, coverage, full run

**Files:**
- Create: `samples/blitz/netgame.bb`, `docs/reports/multiplayer.md`
- Modify: `docs/blitz-differences.md`, `docs/reports/command-coverage.md` (through the generator), any test that pins the number of missing commands or lists them (search the tests for `StartNetGame`, `Networking` and the count 489)
- Test: a sample test beside the others (see `tests/Bolt.Blitz.SmokeTests/DemoTests.cs` for how samples are run; if a windowed two-instance run does not fit there, a compile-and-`CommandsMissing`-is-empty test in `tests/Bolt.Blitz.Tests` is enough)

- [ ] **Step 1: Sample.** `netgame.bb`: `AppTitle "Bolt net game"`, `Graphics 640,480,0,2`, `StartNetGame()` (0 ends with a message), one local player named from `MilliSecs`, a square moved with the arrow keys, its position sent unreliable to all (type 1, `"x,y"`) when it changes and reliable once whenever a 100 arrives; squares of remote players drawn with their names; 101 removes one; 102 shows "You are the host now"; 200 shows "Session lost" and ends on a key; Esc stops the game and ends. Header comment: run it twice on one machine (the first hosts, the second joins after its one-second search; started in the same second, both would host), and `bolt run samples/blitz/netgame.bb --net-join <address>` for another network. Plain Blitz3D syntax only.
- [ ] **Step 2: Sample test**: the sample compiles with no missing command; and if practical, two instances on `TestHost`/window hosts for a few frames with the options on loopback.
- [ ] **Step 3: `docs/blitz-differences.md`.** Remove "networking" from the "Not implemented" sentence only as far as it concerns these 14 commands (the socket commands are another session's; word it so both edits merge: say "the TCP and UDP socket commands" where it said "networking"). Add a section `## Multiplayer (net game commands)` of about 25 lines after "Not implemented": no DirectPlay and no talking to Blitz3D programs; what `StartNetGame` does instead of the dialog and the three flags; `JoinNetGame` with an empty address, with `ip:port` and with a host name; ports 47700 to 47707 and the firewall prompt on host and joiners; TCP: `reliable=0` messages arrive in order and are dropped only under overload; the limits table; player ids; host migration and what it loses (messages in flight; one candidate; a machine cut off alone gets 200); the inbox rule; broadcast handed out once per machine (DirectPlay may do it per local player); no modem or serial.
- [ ] **Step 4: Coverage.** Run the generator (`BOLT_WRITE_CORPUS_REPORT=1`, see `CommandCoverageReport.cs` for the exact test to run), check the diff: Networking 34 commands, 14 implemented, 20 missing; implemented total 503. Restore the hand-written Milestone 5 note the generator removes. Update tests that pin the old numbers.
- [ ] **Step 5: Report** `docs/reports/multiplayer.md` (short): what was built, the decisions and who made them, the limits, test counts, what was not verified (no oracle; no real two-machine or cross-system run; firewall prompts not exercised), follow-ups (joining with the sockets session's layer at the seam `Transport.cs`).
- [ ] **Step 6: Full run.** `dotnet build` (0 warnings, 0 errors), then `dotnet test --no-build --blame-hang --blame-hang-timeout 10m` in the background; all green. Paste the summary lines into the report.
- [ ] **Step 7: Commit** `Multiplayer: sample, documents, coverage and report`.

---

## Not in this plan

A true unreliable (UDP) path; NAT traversal; encryption; a second migration candidate; talking to DirectPlay; joining with the sockets session's layer (the seam is `Transport.cs`).
