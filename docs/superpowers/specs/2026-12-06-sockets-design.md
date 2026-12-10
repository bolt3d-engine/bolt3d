# TCP and UDP socket commands: design

Status: draft for the owner's approval, 2026-12-06. Branch `claude/sockets-a7fa52`, cut from `main` at 8f5debc.

## Intent

Blitz3D's 20 TCP and UDP commands (from `bbruntime/bbsockets.cpp`) work in Bolt on Windows, Linux and macOS, and a
valid Blitz program that talks over the network behaves as it does in Blitz3D 1.98:

`OpenTCPStream`, `CloseTCPStream`, `CreateTCPServer`, `CloseTCPServer`, `AcceptTCPStream`, `TCPStreamIP`,
`TCPStreamPort`, `TCPTimeouts`, `CreateUDPStream`, `CloseUDPStream`, `SendUDPMsg`, `RecvUDPMsg`, `UDPStreamIP`,
`UDPStreamPort`, `UDPMsgIP`, `UDPMsgPort`, `UDPTimeouts`, `CountHostIPs`, `HostIP`, `DottedIP`.

Today they compile and stop with `Command '<name>' is not implemented yet`. Afterwards only the 14 DirectPlay
multiplayer commands remain unimplemented in networking. Those are designed separately
(`2026-12-06-multiplayer-design.md`, branch of the multiplayer session); the socket layer built here is kept free of
command code so that they, or anything else in the runtime, can use it.

## Goals

- The 20 commands, with the return values, blocking, timeouts and failure results of `bbsockets.cpp`.
- TCP and UDP streams are Blitz streams: every stream command (`Eof`, `ReadAvail`, `ReadByte`/`Short`/`Int`/`Float`,
  `ReadString`, `ReadLine`, `ReadBytes`, the `Write` ones, `WriteBytes`, `CopyStream`) works on them exactly as in
  Blitz3D (the rules of `bbstream.cpp` on top of each stream's `read`/`write`/`avail`/`eof`).
- Bad handles and use after close are Bolt runtime errors with Blitz3D's debug texts, in debug and release mode.
- No wait is longer than a Blitz timeout, or (where Blitz3D has none) a fixed limit stated here.
- The same behaviour on all three systems.

## Non-goals

- The multiplayer commands.
- IPv6. The commands carry addresses as one 32-bit integer; IPv6 cannot be expressed (see Names).
- Help pages for the commands (not required).
- Any new NuGet package: `System.Net.Sockets` and `System.Net.Dns` only.

## Anti-goals

- Tests or tools that contact any host but loopback, raise a firewall prompt, or change firewall or system settings.
- A program that uses none of the 20 commands creating a socket, a thread or the socket state.
- Imitating real Blitz3D's memory accidents (streams deleted by `CloseTCPServer` left in its handle set).

## Decisions taken with the owner

| Decision | Status |
|---|---|
| Approach 1: blocking sockets on the program's thread, waiting with `Socket.Poll` exactly where Blitz3D calls `select` | owner, 2026-12-06 |
| `SendUDPMsg` with no port sends to the stream's own port, as the help says (Blitz3D's code byte-swaps it: 8080 goes to 36895); listed in `blitz-differences.md` | owner, 2026-12-06 |
| TCP writes wait at most a limit and then fail the stream (`Eof` -1); Blitz3D can wait forever on a peer that stops reading | owner, 2026-12-06 |
| Oracle runs never make real Blitz3D listen or bind ("same as multiplayer": no firewall prompts at all). Real Blitz3D only connects out with `OpenTCPStream` (no local port) to a loopback peer the test runs in its own process | owner, 2026-12-06 |

## Approaches considered

1. **Blocking sockets that wait with `Socket.Poll`, one to one with Blitz3D's `select` calls (chosen).** Every wait
   in `bbsockets.cpp` (TCP read, `AcceptTCPStream`, `RecvUDPMsg`, `Eof`) becomes one `Poll` with the same timeout,
   `ReadAvail` is `Socket.Available`. Everything happens on the program's thread at the moment Blitz3D does it, so
   what `ReadAvail` and `Eof` see matches step by step.
2. **Async I/O with background receive threads filling buffers.** Changes when data "arrives" compared with Blitz3D,
   adds threads to a single-threaded runtime, and nothing a program can see improves. Rejected.
3. **`TcpClient` / `TcpListener` / `UdpClient` wrappers.** They hide what must be matched (the `Eof` rules, binding
   port 0, datagram sizing), so the code would reach through them to the `Socket` anyway. Rejected.

## Behaviour

All rules below are `bbsockets.cpp` and `bbstream.cpp` unless marked otherwise. "Fails the stream" means: the stream
records error -1; from then on reads return 0 bytes, writes write nothing, `ReadAvail` is 0 (UDP) and `Eof` is -1.

### Addresses

- An IP is a 32-bit integer in host order of the dotted form: `127.0.0.1` is `$7F000001` = 2130706433. Addresses
  with a first byte of 128 or more are negative integers, as in Blitz3D.
- `DottedIP$(ip)` is `(ip shr 24) and 255` "." ... "." `ip and 255`; it accepts any integer.

### Names

- `CountHostIPs(host$)` looks the name up and keeps the IPv4 addresses (in the order the system gives them) in a
  per-run list it replaces each time; it returns their number, 0 when the lookup fails or finds no IPv4 address.
  `CountHostIPs("")` lists the addresses of this machine (Blitz3D's `gethostbyname("")` does that, and programs use
  it to learn their own IP): `Dns.GetHostAddresses(Dns.GetHostName())`, IPv4 only.
- `HostIP(index)` is entry `index` (from 1) of that list. Outside 1 to the count (or before any `CountHostIPs`):
  `Host index out of range`.
- `OpenTCPStream` with a dotted address uses it as is (the forms `inet_addr` accepts); otherwise it looks the name up
  and takes the first IPv4 address. **IPv6-only names:** a name with no IPv4 address counts 0 in `CountHostIPs` and
  makes `OpenTCPStream` return 0, as Blitz3D's `gethostbyname` (IPv4 only) does. `localhost` is 127.0.0.1 even where
  the system lists `::1` first.
- Lookups take as long as the system takes (Blitz3D has no limit either); no extra limit (builder may not add one).

### TCP

- `OpenTCPStream(server$, server_port, local_port=0)`: resolves, makes an IPv4 TCP socket, binds it to `local_port`
  if not 0 (failure: returns 0), connects. Returns the stream handle, or 0 on any failure. **Connect limit (my call):**
  Blitz3D blocks for the system's connect timeout (about 21 s on Windows, 75 s or more elsewhere); Bolt stops after
  21 s on every system and returns 0, so a program behaves alike everywhere. A refused port returns 0 at once.
- `TCPStreamIP`/`TCPStreamPort`: the peer's address and port, read once when the stream is made (0, 0 if unreadable).
  For an opened stream that is the server; for an accepted one the client.
- `CreateTCPServer(port)`: socket, bind to `port` (0: the system picks), listen with the system's maximum backlog.
  Returns the server handle or 0. A port taken by another socket returns 0. A port of a server closed a moment ago
  must bind again on all three systems as it does on Windows (on Unix that needs `SO_REUSEADDR`, which .NET sets for
  listeners; the builder verifies with a test).
- `AcceptTCPStream(server)`: first lets the host handle its events, as Blitz3D's `gx_runtime->idle()` does (a closed
  window ends the program there; Bolt: `runtime.Host.Delay(0)`). Then waits up to the accept timeout for a waiting
  connection: none → 0; one → a new stream handle. An error while waiting or accepting marks the server failed: every
  later `AcceptTCPStream` on it returns 0.
- `CloseTCPServer(server)` closes the server and **every stream it accepted that is still open**; their handles stop
  existing (later use: `TCP Stream does not exist`).
- `CloseTCPStream(stream)` closes it (an accepted stream also leaves its server's list). A stream whose error is -1 is
  closed without lingering (`SO_DONTLINGER` in Blitz3D; Bolt: linger off).
- `TCPTimeouts read_millis, accept_millis`: defaults 10000 and 0. They are read at each wait, so they apply to
  streams already open.
- **Reading** (`read`): loops until all bytes asked for arrived. The deadline is now + read timeout, computed once per
  read call; each round waits for the remaining time (at least 0). If the wait ends with nothing to read → fails the
  stream (-1). If the peer closed (receive gives 0) → error 1 (closed nicely). A receive error → -1. Returns the bytes
  read before stopping. Note the consequence Blitz3D has and Bolt keeps: with a read timeout of 0 (or less), a read
  of data not already there fails the stream at once.
- **Writing** (`write`): sends all bytes. With an error already recorded it writes nothing. **Write limit (owner's
  decision, my numbers):** a send that cannot complete within the read timeout (when it is above 0), or within 10000
  ms (when it is 0 or less), fails the stream (-1) and returns what was sent. A send error fails the stream. (changed
  after the final review: the limit counts time with no progress)
- `ReadAvail` is the number of bytes waiting (`Socket.Available`); an error in asking fails the stream and gives 0.
  It does not check the recorded error (Blitz3D does not).
- `Eof`: a recorded error is returned as is (1 or -1). Otherwise a zero-time poll: nothing readable → 0; readable
  with 0 bytes waiting → the peer closed: records 1 and returns 1; poll error → records -1. So `Eof` is 0 while
  unread data is waiting even after the peer closed, and becomes 1 once it is read.
- **Reset by the peer (my call: follow the source, oracle decides).** Seen only through `Eof`, a reset looks like a
  close to `bbsockets.cpp` (readable, 0 bytes waiting), so `Eof` gives 1; a read that meets the reset fails the
  stream (-1). Bolt does the same with no extra reset detection. The oracle case "reset, then `Eof`" fixes the
  expected value; if real Blitz3D gives -1 there, Bolt follows it and the report says why.

### UDP

- `CreateUDPStream(port=0)`: socket, bind to `port` (0: system picks). Handle or 0. The stream's own address is read
  from the bound socket: `UDPStreamIP` is 0 (bound to all interfaces, as in Blitz3D), `UDPStreamPort` the port.
- Writes (`WriteInt` and so on) append to an out buffer; nothing is sent until `SendUDPMsg`.
- `SendUDPMsg stream, dest_ip, dest_port=0`: sends the whole out buffer as one datagram to `dest_ip`, port
  `dest_port`, or the stream's own port when 0 (owner's decision above); on success empties the out buffer. A
  datagram not sent in full fails the stream (the buffer is kept, as in Blitz3D). With an error recorded it does
  nothing. Destination 0.0.0.0 fails as it does on Windows (Linux would deliver it locally) (my call: Blitz3D only
  ran on Windows). Broadcast is not enabled on the socket, as in Blitz3D.
- `RecvUDPMsg(stream)`: with an error recorded → 0. Waits up to the receive timeout (`UDPTimeouts`, default 0) for a
  datagram. None → returns 0 and leaves the in buffer, its read position and the message address as they were. One →
  replaces the in buffer with exactly that datagram (any unread rest of the previous one is dropped), read position 0,
  records the sender, returns the sender's IP. A failed receive of a datagram (on Windows, the "port unreachable"
  echo of an earlier send) is skipped and the wait goes on with the remaining time, as Blitz3D's `continue` does
  (my call: the skipped receive leaves the previous message intact; Blitz3D has already cut it to a new size and
  rewound it, an accident of its buffer handling that no valid program relies on; noted in the report). A
  failure of the wait itself fails the stream. A datagram from 0.0.0.0 cannot happen, so 0 means "no message".
- Reads take from the in buffer and return what is there (fewer bytes at its end). `ReadAvail` is what is left;
  `Eof` is the recorded error, else 1 when the in buffer is used up (a new stream is at `Eof` 1).
- `UDPMsgIP`/`UDPMsgPort`: the last message's sender. Before any message they are the stream's own address
  (0 and its port), as in Blitz3D.
- `UDPTimeouts recv_millis`: read at each receive.

### Negative timeouts (my call)

Blitz3D treats a negative read or receive timeout as 0 (its deadline is already past). A negative accept timeout
makes its `select` fail, which kills the server for good; that is not well-defined, so Bolt treats it as 0 too.

### Handles and errors

Handles come from the run's `HandleTable`. Checked in both modes, with Blitz3D's debug texts:

| Use | Error |
|---|---|
| a TCP stream command on a handle that is not an open TCP stream (closed, a UDP stream, a server, a file, 0) | `TCP Stream does not exist` |
| a UDP stream command on one that is not an open UDP stream | `UDP Stream does not exist` |
| `AcceptTCPStream`, `CloseTCPServer` on one that is not an open server | `TCP Server does not exist` |
| a stream command on a server or a closed stream | `Stream does not exist` (as today) |
| `HostIP` out of range | `Host index out of range` |
| `CloseFile` on a TCP or UDP stream | `File does not exist` (as today; Blitz3D's `CloseFile` checks its file set) |

Commands that return a handle return 0 on failure and never raise.

### Clock and the window

- Timeouts are measured in real time (a `Stopwatch`), as Blitz3D measures them with its own clock (my call: the
  host's `MilliSecs` does not move on the test host, and a socket wait is real time anyway).
- While a TCP read, an accept or a receive waits, the window is not served, as in Blitz3D. Only `AcceptTCPStream`
  serves it first.

### End of the run

The run's dispose closes every UDP stream, TCP stream and server still open (they live in the `HandleTable`, which
disposes its `IDisposable` items). Nothing is left listening after a run, including a run that ended with an error.

## Structure

- `src/Bolt.Blitz/Runtime/Net/` — the socket layer, no command code, internal to `Bolt.Blitz` (the multiplayer
  commands live in the same assembly):
  - `BlitzTcpStream : BlitzStream, IDisposable` — the TCP rules above; made by a static open method or by a server.
  - `BlitzTcpServer : IDisposable` — listen, accept with a timeout, the accepted set.
  - `BlitzUdpStream : BlitzStream, IDisposable` — the in and out buffers, send, receive.
  - `SocketState` — per-run state through `runtime.State<SocketState>()`: the three timeouts, the host IP list, the
    bind address. Created on first use of a socket command only.
  - A small IP helper: integer ⇄ `IPAddress`, the `inet_addr` parsing, the IPv4 lookup.
  The stream classes take their timeouts and bind address from values passed in (or a `SocketState`), not from
  commands, so another part of the runtime can open and use them.
- `src/Bolt.Blitz/Runtime/Commands/SocketCommands.cs` — the 20 `[BlitzCommand]`s, thin.
- `BlitzStream.Eof` becomes three-state: an `int` with Blitz3D's `EOF_ERROR=-1, EOF_NOT=0, EOF_OK=1`. `BlitzFile`
  gives 0 or 1 as today; the `Eof` command returns it; `CopyStream` continues while both are 0, as `bbstream.cpp`.
- `BlitzRunOptions` gets one option: the address that `CreateTCPServer`, `CreateUDPStream` and `OpenTCPStream`'s
  local bind use; default all interfaces (`IPAddress.Any`). Tests set loopback. Nothing in the CLI or IDE sets it.
  The commands report the address really bound (my call), so under the test option `UDPStreamIP` and `UDPMsgIP`
  before any message give 127.0.0.1 (2130706433) instead of 0; tests expect that, and one test without binding
  anything checks nothing else differs.
- **Reuse.** The multiplayer design chose its own seam directly on `System.Net.Sockets`, so nothing here has to line
  up with that branch. The layer is still shaped as an internal API (constructors and methods that take their
  timeouts and bind address as arguments, no `BlitzRuntime` inside), and it is unit-tested on its own, as the
  Testing section says.

## Testing

Rules: only 127.0.0.1 and `localhost`; ports chosen by the system wherever the command allows (`port` 0, or a peer
listener on port 0 whose number goes into the program); every Bolt test that listens or binds sets the loopback
bind option, so no test can raise a firewall prompt; no test sleeps for long (timeouts in tests are tens to hundreds
of milliseconds, except one test of the 10 s default that the builder may mark slow).

- **Unit tests of the layer** (`tests/Bolt.Blitz.Tests`): each rule under Behaviour, against a peer socket in the
  test: partial reads, read timeout → -1, peer close → `Eof` 0 while data waits then 1, reset (linger 0) → -1,
  `ReadAvail`, `Eof` after a reset (per the oracle) and a read after a reset (-1), write limit against a peer that never reads (a small send buffer makes it quick), accept 0 when
  nobody waits and with a timeout, server close closes accepted streams, UDP buffers (write collects, send empties,
  receive replaces, timeout keeps the old message, unread rest dropped), the no-port send, `UDPMsgIP` before any
  message, Windows' unreachable echo skipped, negative timeouts, re-binding a just-closed server port, dispose at
  the end of the run leaves no listener.
- **Command tests with Blitz programs** on the test host: each of the 20 commands; every stream command over TCP and
  over UDP; each error in the table; programs that are server and client in one.
- **Oracle comparisons** (`tests/Bolt.Blitz.Tests/Oracle`, skipped when Blitz3D is absent): the test opens a
  loopback listener in its own process on port 0, starts a scripted peer on a background task, and runs the same
  small console program (no `Graphics`, or a literal `Graphics w,h,0,2` within 640x480; ends by itself) in real
  Blitz3D through the oracle and in Bolt; output and the bytes the peer received must be equal. Cases: every read
  and write command both ways, `ReadLine` with CR LF and bare LF, `ReadString`, `ReadBytes`/`WriteBytes`, `ReadAvail`
  before and after data, `Eof` while data waits after the peer closed, after a clean close (1), after a reset (-1),
  after a read timeout with `TCPTimeouts` 300 (-1, values read as 0), a read with timeout 0, `OpenTCPStream` with
  `localhost` and with a dotted address, to a closed port (0), `TCPStreamIP`/`Port`, `CountHostIPs("localhost")`,
  `HostIP`, `DottedIP` of positive and negative values. Real Blitz3D never listens or binds: no `CreateTCPServer`,
  no `CreateUDPStream`, no `local_port`. Those rest on the source and the Bolt tests; the report says so.
- **Linux and macOS:** the socket tests also run on the owner's daleq nodes `fedora` and `mac`.
- Full run: `dotnet build` with 0 warnings, then `dotnet test --no-build --blame-hang --blame-hang-timeout 10m`.

## Documentation

- `docs/blitz-differences.md`: a short "Networking (TCP and UDP)" section (no-port `SendUDPMsg`, the write limit,
  the 21 s connect limit, IPv4 only, destination 0.0.0.0, negative accept timeout, errors checked in release mode);
  the "Not implemented" paragraph names the multiplayer commands instead of "networking"; one line in the errors
  table if that is where such lines live. Edits small: other branches touch this file.
- `docs/reports/command-coverage.md`: written again by the generator (`BOLT_WRITE_CORPUS_REPORT=1`), then its
  hand-written note put back with one added line about this change.
- `docs/reports/sockets.md`: what was built, the oracle cases and results, what rests on the source alone.

## Left to the builder

Class and member names beyond those above; how waits are written (`Poll` versus `Select`, non-blocking sends for the
write limit); the exact `inet_addr` forms accepted (settled by an oracle case if any is in doubt); how the oracle
tests share the peer code; the test split between files.

## Calls I made (for the owner to check)

- Connect limit 21 s on all systems.
- Write limit = read timeout, or 10 s when the read timeout is 0 or less.
- Negative accept timeout acts as 0.
- Destination 0.0.0.0 fails on all systems, as on Windows.
- Timeouts measured in real time, not the host's clock.
- `AcceptTCPStream` serves the window through `Host.Delay(0)`.
- One bind-address option in `BlitzRunOptions`, default all interfaces, set only by tests; the commands report the
  address really bound.
- A reset seen only through `Eof` follows the source (1), unless the oracle shows otherwise; a read that meets it is -1.
- A skipped failed UDP receive leaves the previous message intact.
