# TCP and UDP sockets

Branch `claude/sockets-a7fa52`, 2026-12-06. Design: [`../superpowers/specs/2026-12-06-sockets-design.md`](../superpowers/specs/2026-12-06-sockets-design.md).

Blitz3D's 20 TCP and UDP commands (`bbruntime/bbsockets.cpp`) now run in Bolt on Windows, Linux and macOS. Only the
14 DirectPlay multiplayer commands remain unimplemented in networking (coverage: networking 20 of 34, 509 Blitz3D
commands implemented in all). The differences a program can see are listed in
[`../blitz-differences.md`](../blitz-differences.md#networking-tcp-and-udp).

## What was built

- **Three-state `Eof`.** `BlitzStream.Eof` is an integer with Blitz3D's values -1 (error), 0 (not at the end) and 1
  (at the end); files give 0 or 1 as before, and `CopyStream` goes on while both streams give 0, as `bbstream.cpp`.
- **The socket layer** (`src/Bolt.Blitz/Runtime/Net/`), with no command code in it, so the multiplayer commands or
  any other part of the runtime can use it:
  - `BlitzTcpStream`: connect (21 s limit), reads that wait for the read timeout, writes that give up once no byte
    has gone out for the write limit, `ReadAvail`, the `Eof` rules of `bbsockets.cpp`; a failed stream closes without
    lingering (`SO_DONTLINGER`, as Blitz3D: a gentle close in the background, not a reset).
  - `BlitzTcpServer`: listen with the system's backlog, accept with the accept timeout, the list of accepted streams
    (closing the server closes them).
  - `BlitzUdpStream`: an out buffer sent as one datagram by `SendUDPMsg`, an in buffer replaced by each received
    datagram, the receive timeout, the sender's address.
  - `SocketTimeouts` (read, accept and receive timeouts; the write limit), `SocketState` (per run, made on the first
    socket command only), `Ipv4` (integer and dotted forms, `inet_addr` parsing, IPv4 lookups, ports cut to 16 bits).
- **The 20 commands** (`src/Bolt.Blitz/Runtime/Commands/SocketCommands.cs`), thin over the layer. Bad handles stop
  the program with Blitz3D's debug texts in both modes. Streams, servers and UDP streams still open at the end of a
  run, including one that ended with an error, are closed with the run's handles.
- **One run option**, `BlitzRunOptions.SocketBindAddress` (default all interfaces), which tests set to loopback so that
  no test can raise a firewall prompt. The CLI and the IDE do not set it.

Every wait is one `Socket.Poll` where Blitz3D calls `select`, on the program's thread, measured in real time. TCP
writes and UDP sends share one limit, `SocketTimeouts.WriteLimitMillis`: the read timeout when it is above 0, else
10000 ms. It counts time with no progress: a TCP write fails only when no byte has gone out for that long (so a slow
but steady reader never fails it), a UDP send when its datagram (all or nothing) has found no room for that long.

## Decisions taken with the owner

- Blocking sockets on the program's thread, waiting with `Socket.Poll` exactly where Blitz3D calls `select`.
- `SendUDPMsg` without a port sends to the stream's own port, as the help says (Blitz3D's code byte-swaps it: 8080
  goes to 36895). Listed in the differences.
- TCP writes wait at most a limit with no byte going out and then fail the stream (`Eof` -1); Blitz3D can wait
  forever on a peer that stops reading. After the final review the limit counts only time with no progress, so a
  write to a slow but steady reader is never cut off. After a review during the build, UDP sends got the same limit:
  without it a full send buffer on Linux or macOS would fail the stream at once.
- Oracle runs never make real Blitz3D listen or bind; it only connects out to a loopback peer in the test's process.

## Calls made in the design (for the owner to check)

| Call | What came of it |
|---|---|
| Connect limit 21 s on every system | as designed; a refused loopback port still takes about 2 s on Windows (the system tries again) and returns at once elsewhere, as in Blitz3D |
| Write limit = read timeout, or 10 s when that is 0 or less | as designed; shared by TCP writes and UDP sends; since the final review it counts time with no byte going out |
| Negative accept timeout acts as 0 | as designed (Blitz3D's `select` fails and the server is dead for good) |
| Sending to 0.0.0.0 fails on every system | as designed |
| Timeouts in real time, not the host's clock | as designed |
| `AcceptTCPStream` serves the window first (`Host.Delay(0)`) | as designed |
| One bind-address option, set only by tests; commands report the address really bound | as designed; under the test option `UDPStreamIP` gives 127.0.0.1 (2130706433) instead of 0 |
| A reset seen only through `Eof` follows the source (1) unless the oracle says otherwise; a read that meets it is -1 | the oracle confirmed 1 (below) |
| A skipped failed UDP receive leaves the previous message intact | as designed; Blitz3D has already cut and rewound its buffer there, an accident no valid program relies on |

Rulings made while building, none visible to a valid program:

- A failed stream closes with linger off (`SO_DONTLINGER`, as the design and the source), not with a reset.
- The listener is non-blocking: a client that resets between the wait and the accept makes `AcceptTCPStream` return 0
  without failing the server, so no accept can wait without limit.
- Re-binding the port of a server closed a moment ago works on Windows and macOS without adding `SO_REUSEADDR` (.NET
  sets it for listeners on Unix).

## Oracle comparisons

`tests/Bolt.Blitz.Tests/Oracle/SocketOracleTests.cs`: the test listens on 127.0.0.1 (port chosen by the system), a
scripted peer runs on a background task, and the same console program runs in real Blitz3D 1.98 and in Bolt. Output
and the bytes the peer received must be equal; each case also pins Blitz3D's output. 12 cases, all equal:

| Case | Blitz3D 1.98 printed |
|---|---|
| Every read command (byte, short, int, float, string, `ReadBytes`, `ReadLine` with CR LF and bare LF, then close) | 200 / 65534 / -5 / 1.5 / hi / 3 / 1 2 3 / a / b / c / `Eof` 1 |
| Every write command (each `Write`, `WriteLine`, `WriteBytes`) | 5; the peer's bytes equal, `WriteLine` ends with CR LF |
| `ReadAvail` before and after data | 0 / 4 / 7 / 0 |
| `Eof` while data waits after the peer closed | 0 / 7 / 1 |
| `Eof` after a clean close | 1 / 0 / 1 |
| `Eof` after a reset | **1** |
| A read after a reset | `ReadInt` 0 / `Eof` -1 |
| Read timeout (`TCPTimeouts 300,0`, silent peer) | 0 / -1 / 0 |
| Read timeout 0 (4 bytes waiting, then silence) | 7 / 0 / -1 |
| `OpenTCPStream` with `localhost` and with `127.0.0.1` | 1 / 2130706433 / the peer's port, both forms |
| `OpenTCPStream` to a closed port | 0 |
| Names: `CountHostIPs("localhost")`, `HostIP`, `DottedIP` of 0, -1, 2130706433, -939524096; `OpenTCPStream("127.1")` | 1 / 127.0.0.1 / 0.0.0.0 / 255.255.255.255 / 127.0.0.1 / 200.0.0.0 / 1 / 2130706433 / 1 |

**`Eof` after a reset.** Real Blitz3D gives 1: to its `Eof` a reset looks like a close (readable, 0 bytes waiting).
Bolt follows the source rule and gives 1 too; a read that meets the reset fails the stream, and `Eof` is then -1.
The design's test list had expected -1 here; the oracle settled it.

The cases bite: with `Eof` changed to give -1 for "readable, 0 bytes waiting", the two `Eof` cases after a close and a
reset fail with "Blitz3D printed: [1] Bolt printed: [-1]".

## What rests on the source alone

Real Blitz3D never listened or bound in any oracle run (owner's rule: no firewall prompts). These are therefore taken
from `bbsockets.cpp` and `bbstream.cpp` and checked only by Bolt's own tests (unit tests of the layer and Blitz programs
against loopback):

- **Servers:** `CreateTCPServer`, `AcceptTCPStream` and its timeout, `CloseTCPServer` closing the accepted streams.
- **UDP:** every UDP command; the buffers, the receive timeout, the sender's address, the skipped "port unreachable"
  echo on Windows. The no-port `SendUDPMsg` cannot be compared anyway (a decided difference).
- **Local ports:** `OpenTCPStream` with a `local_port`.
- **Debug-only checks:** the texts `TCP Stream does not exist`, `UDP Stream does not exist`, `TCP Server does not
  exist` and `Host index out of range` come from Blitz3D's debug checks, which Bolt applies in release mode too; real
  Blitz3D's release build was not compared on bad handles.

## Tests

- Layer (`tests/Bolt.Blitz.Tests/Net/`): `Ipv4Tests` with the timeouts (22), `BlitzTcpStreamTests` (17),
  `BlitzTcpServerTests` (8), `BlitzUdpStreamTests` (18).
- Commands (`tests/Bolt.Blitz.Tests/Commands/SocketCommandsTests.cs`): every command, every stream command over TCP
  and UDP, each error in debug and release mode, programs that are server and client in one, nothing left listening
  or bound after a run that ended or failed.
- Oracle: 12 cases above (skipped where Blitz3D is not installed).

## Results on each system

- **Windows 11** (this machine): `dotnet build` 0 warnings, 0 errors. Full `dotnet test --no-build --blame-hang
  --blame-hang-timeout 10m`:

  | Project | Passed | Failed | Skipped |
  |---|---:|---:|---:|
  | Bolt.Physics.Tests | 390 | 0 | 0 |
  | Bolt.Audio.Tests | 217 | 0 | 3 |
  | Bolt.Tests | 2276 | 2 | 2 |
  | Bolt.SmokeTests | 631 | 0 | 3 |
  | Bolt.Ide.Tests | 504 | 0 | 0 |
  | Bolt.Blitz.Tests | 2630 | 0 | 30 |
  | Bolt.Blitz.SmokeTests | 1406 | 3 | 4 |

  Of the five failures one came from this work and is fixed: `BundledExamplesTests` counts the bundled examples that
  call commands still missing; 10 of them called only socket commands, so the count went from 28 to 18 (checked by
  listing the examples). The other four are not about sockets: `Flip_paces_at_60_Hz` and the two "allocates nothing
  once warm" tests of Bolt.Tests pass when run alone (timing and allocation counts under the load of the full run);
  `RequestPause_pauses_a_program_running_in_a_window` passes in a run of its whole project but fails when run alone,
  the same way on `main` at 8f5debc, where this branch starts. After the fix both projects were run again:
  Bolt.Tests 2278 passed, 0 failed, 2 skipped; Bolt.Blitz.SmokeTests 1409 passed, 0 failed, 4 skipped. The 30
  skipped Blitz tests are the oracle tests, which run only with `BOLT_ORACLE=1`; the 12 socket oracle cases passed
  in such a run (Task 7).
- **macOS** (daleq node `mac`, darwin/arm64): the socket tests (`Bolt.Blitz.Tests.Net` and `SocketCommandsTests`)
  135 passed, 0 failed, at commit 9cdf849 (the code of this branch; the job also carried these documents, uncommitted).
  Earlier runs there passed after Tasks 3, 4 and 6, including the re-binding of a just-closed server port.
- **Linux**: not run. The daleq node `fedora` was offline for the whole of this work (it is not in `daleq nodes`), and
  no other Linux machine is available. Sending to 0.0.0.0 and re-binding a just-closed server's port, where Linux
  differs from Windows, have tests that will run there once the node is back; the wait for room in a full UDP send
  buffer has no test of its own on any system.
