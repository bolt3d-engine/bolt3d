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
  Every connection has a watchdog timer for its time limits (silence, the first frame, a write that makes no
  progress, the close after a last frame), so none of them waits for a writer stuck on a peer that stopped reading.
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
| Waiting to send, per connection | 4 MiB plus one message | unreliable dropped; reliable: the host removes that machine, a joiner treats its link to the host as lost |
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
- **Machine numbers run out.** They are never reused and end at 32767, so about 32,000 joins and leaves make a game
  refuse further joins until it is hosted again.
- **Migration can be blocked.** The cap of 16 unanswered connections also applies to a joiner's migration listener, so
  an outsider can make a migration fail for the honest machines, which then receive 200.
- **Closing connections are bounded by time.** A connection that is closing after a goodbye is not counted by the cap
  of 16; it lasts one second at most, so their number is bounded by how fast machines join and leave.
- **Same second, two hosts.** `StartNetGame` started twice on one machine within the same second gives two hosts,
  as neither search finds the other.
- **Firewall.** Host and joiners listen on every interface, so Windows may ask about its firewall on each.
- **`JoinNetGame` can wait long**: a host name is resolved by the system with no limit of Bolt's. An IP without a port
  whose host does not answer costs one second of asking, then up to 5.25 seconds for each of the eight ports to refuse
  the connection: about 43 seconds. If something there accepts the connection but never answers, each port can cost
  up to another 5 seconds: about 83 seconds.
- **Migration loses** the messages that were on their way through the old host, reliable ones too.

## Tests

`tests/Bolt.Blitz.Tests/NetGame/`, 292 tests, all on loopback with system-chosen ports and short timeouts:
frames and their checks (93), transport (17), session (33), hostile peers written as raw sockets (49, among them a
peer that never reads and then says goodbye, five times over, one that never reads while messages flow to it, and
one that keeps pinging but never reads),
migration (32, among them a joiner whose host hangs while it sends), search (48), the commands (14), and compiled Blitz programs against a runtime driven by the test (6, among them the
sample compiling with no missing command and `SendNetMsg` with three arguments going to everyone).
`DemoTests.Netgame_hosts_draws_a_visitor_and_Esc_ends_it` runs the sample in a window as host on loopback, with a
second machine driven by the test: the sample sends its player and its moving square, and draws the visitor's
square and name. Only one compiled program can run per process, so no test runs two copies of the sample.

Full run at fc12f36 on Windows (2026-12-10): 8,298 passed, 13 failed, 46 skipped. Of the failures, 1 was this
branch's (the public-types structure test, fixed after it), 4 IDE tests used an implemented command as their example
of a missing one (fixed after it), 7 IDE help-content tests (the 14 net-command pages, written after it; the BSP,
socket and movie pages and the bsp category come from main and still fail), and 1 shadow allocation test unrelated
to this branch.

After the final review fixes (2026-12-10, Windows): `dotnet build` 0 warnings, 0 errors; `tests/Bolt.Blitz.Tests`
2,935 passed, 30 skipped, none failed; `tests/Bolt.Ide.Tests` 518 passed, 7 failed (the help-content tests, which
now name only the BSP, socket and movie pages and the missing bsp category, all from main); in
`tests/Bolt.Blitz.SmokeTests` the Demo, Cli and BundledExamples tests 54 passed. The NetGame tests ran three times in a
row: 291 passed each time, in 53, 52 and 53 seconds.

macOS (daleq node, darwin/arm64), net-game tests at cf175e1: 274 passed, 1 failed, then the test host crashed on an
oversized UDP datagram sent by a test helper; both were faults of the tests and were fixed after it.
Run again at 5dac07f: 292 passed, 0 failed.

## Not verified

- **No oracle.** DirectPlay sessions cannot run in the oracle; behaviour rests on `multiplay.cpp` and the help.
- **Not run on Linux**: the daleq node was offline.
- **No real two-machine run**, and no run of two sample windows side by side (the builder did not do one).
- **Firewall prompts not exercised**: every test binds loopback.
- **Broadcast once per machine.** DirectPlay may hand a broadcast out once per local player of a machine; the source
  does not settle it. It matters only for a machine with several local players.

## Follow-ups

- Join with the sockets layer (`src/Bolt.Blitz/Runtime/Net/`) at the seam `Transport.cs`.
- A connect that can be cancelled, so that `StopNetGame` during a migration returns within its second (a migration
  thread can outlive it by up to the connect timeout).
- A second migration candidate, or a quorum, so that losing host and successor together, or a double fault, does not
  end or split the game.
- The sample is not yet in the IDE's examples list (`docs/help/examples.md`; `ExamplesListTests` pins the count).
- The transport binds without address reuse: on Linux and macOS a host that closed a connection itself may not rebind
  the same port for about a minute, and then moves to the next port.
