# Multiplayer (net game commands)

Branch `claude/multiplayer-233dc3`, 2026-12-06 to 2026-12-10. Design:
[`../superpowers/specs/2026-12-06-multiplayer-design.md`](../superpowers/specs/2026-12-06-multiplayer-design.md).

Blitz3D's 14 multiplayer commands (`bbruntime/multiplay.cpp`) now run in Bolt, between Bolt programs, on Bolt's own
protocol over TCP instead of DirectPlay. With the socket commands this completes networking (coverage: networking 34
of 34, 532 Blitz3D commands implemented in all). The differences a program can see are listed in
[`../blitz-differences.md`](../blitz-differences.md#multiplayer-net-game-commands).

## What was built

- **The protocol** (`src/Bolt.Blitz/Runtime/NetGame/`): frames with a length, a kind and a body, read and written with
  every check the design names (`FrameCodec.cs`, `Frames.cs`); every number in `NetLimits.cs`. Anything from the
  network that breaks a rule closes that one connection.
- **The seam** (`Transport.cs`): a listener and connections that carry bytes, with one implementation on
  `System.Net.Sockets` and one in memory for the tests.
- **The session** (`NetSession*.cs`): host and joiners, the host relaying, players and their ids, the inbox and the
  order `RecvNetMsg` hands messages out in, bounded queues, pings, leaving, and host migration with rejoin secrets.
- **Finding games** (`GameSearch.cs`): a UDP query to the eight ports by broadcast and loopback, answers by game
  name, a rate limit on answers.
- **The 14 commands** (`src/Bolt.Blitz/Runtime/Commands/NetGameCommands.cs`), thin over the session.
  `StartNetGame` searches, hosts or joins, and asks for a choice through the console when several games answer.
- **Run options and flags**: `BlitzRunOptions.NetGame` (start mode, address, port, bind address, search targets,
  timeouts) and `bolt run --net-host`, `--net-join <address>`, `--net-port <n>`.
- **The sample** `samples/blitz/netgame.bb`: each player moves a square that the others see.

A program that uses none of the commands creates no socket, no thread and no net game state.

## Decisions and who made them

| Decision | Who |
|---|---|
| No DirectPlay: same commands and meaning, between Bolt programs on any system | owner |
| The host migrates when it leaves or is lost; the new host receives 102 | owner |
| `StartNetGame` opens no dialog: it finds games of the same name, and the player chooses the address when there are several | owner |
| The design as a whole ("Approve, build it", 2026-12-06) | owner |
| TCP with the host relaying; built on `System.Net.Sockets` behind a seam, not on the sockets layer | builder |
| Game name from `AppTitle`, else the file name; no game found hosts, one found joins | builder |
| `reliable=0` accepted, dropped only under overload | builder |
| Port 47700 to 47707, the limits and the timeouts below | builder |
| One migration candidate, no second try | builder |
| A double fault may split the game in two (see below) | builder, accepted in review |

## Limits

| Limit | Value | Beyond it |
|---|---|---|
| Machines in a game | 32 | the join is refused |
| Live players per machine | 64 | `CreateNetPlayer` returns 0 |
| Players ever created per machine | 65535 | `CreateNetPlayer` returns 0 |
| Player name, game name | 255 bytes | 0 from the command |
| Message data | 1 MiB | `SendNetMsg` returns 0 |
| Inbox of a machine | 4096 messages and 16 MiB | unreliable dropped; a reliable or system message that does not fit: 200 |
| Waiting to send, per connection | 4 MiB plus one message | unreliable dropped; reliable: the host removes that machine |
| Connections not past the hello | 16, each for 5 seconds | closed at once |
| Connect | 5 seconds per address | the join returns 0 |
| Keeping alive | a ping after 2 seconds of quiet; 10 seconds of silence is a lost link | |
| Migration | 2 seconds to probe the old host, 5 seconds to rejoin, 15 to wait for an answer | 200 |

## Known limits

- **Double fault.** A joiner loses its link, the host tells the others it left, and the host then dies before that
  joiner's probe: the game splits into two games, each with a host. Nobody crashes or hangs. Preventing it needs a
  quorum, which the design does not have.
- **101 then 100.** After a host change one machine can read 101 and then 100 for the same player, when the old host
  died while passing that player on. The tables agree in the end.
- **No authentication.** Anyone on the network who knows the game name can take the join places (31 joiners, and the
  16 connections not yet past the hello), so honest joins then fail. Such a peer cannot crash anyone or use up their
  memory.
- **Same second, two hosts.** `StartNetGame` started twice on one machine within the same second gives two hosts,
  as neither search finds the other.
- **Firewall.** Host and joiners listen on every interface, so Windows may ask about its firewall on each.
- **`JoinNetGame` can wait long**: a host name is resolved by the system with no limit of Bolt's; an IP without a port
  whose host is silent takes up to about 43 seconds.
- **Migration loses** the messages that were on their way through the old host, reliable ones too.

## Tests

`tests/Bolt.Blitz.Tests/NetGame/`, 276 tests, all on loopback with system-chosen ports and short timeouts:
frames and their checks (93), transport (17), session (33), hostile peers written as raw sockets (46), migration (30),
search (37), the commands (14), and compiled Blitz programs against a runtime driven by the test (6, among them the
sample compiling with no missing command and `SendNetMsg` with three arguments going to everyone).
`DemoTests.Netgame_hosts_draws_a_visitor_and_Esc_ends_it` runs the sample in a window as host on loopback, with a
second machine driven by the test: the sample sends its player and its moving square, and draws the visitor's
square and name. Only one compiled program can run per process, so no test runs two copies of the sample.

Full run on Windows: FULL-RUN SUMMARY PLACEHOLDER (to be filled in by the controller).

## Not verified

- **No oracle.** DirectPlay sessions cannot run in the oracle; behaviour rests on `multiplay.cpp` and the help.
- **Not run on Linux or macOS yet.** The NetGame tests are to run on the daleq nodes.
- **No real two-machine run**, and no run of two sample windows side by side (the builder did not do one).
- **Firewall prompts not exercised**: every test binds loopback.
- **Broadcast once per machine.** DirectPlay may hand a broadcast out once per local player of a machine; the source
  does not settle it. It matters only for a machine with several local players.

## Follow-ups

- Join with the sockets layer (`src/Bolt.Blitz/Runtime/Net/`) at the seam `Transport.cs`.
- A connect that can be cancelled, so a migration thread does not outlive `StopNetGame` by up to the connect timeout.
- A second migration candidate, or a quorum, so that losing host and successor together, or a double fault, does not
  end or split the game.
- List the sample in the IDE's examples (`docs/help/examples.md`; its tests count the entries).
