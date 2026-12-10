# Multiplayer (net game) commands: design

Date: 2026-12-06. Status: **approved by the owner 2026-12-06; built on branch `claude/multiplayer-233dc3`**. Builds on `main` at `8f5debc`. Things marked
**(decided)** are the owner's; **(my call)** are mine and open to correction. Reference for behaviour:
`bbruntime/multiplay.cpp` and `multiplay_setup.cpp` of the Blitz3D source in the corpus, and the Blitz3D help pages.
No oracle runs: DirectPlay sessions are not suitable for it.

## Intent

Blitz3D's 14 multiplayer commands work between Bolt programs on Windows, Linux and macOS:
`StartNetGame`, `HostNetGame`, `JoinNetGame`, `StopNetGame`, `CreateNetPlayer`, `DeleteNetPlayer`, `NetPlayerName`,
`NetPlayerLocal`, `SendNetMsg`, `RecvNetMsg`, `NetMsgType`, `NetMsgFrom`, `NetMsgTo`, `NetMsgData`.

Blitz3D builds them on DirectPlay, which exists only on Windows. The owner: "The multiplayer should not be on direct
play because it shouldn't be tied to Windows." So the commands keep their meaning for the Blitz program, and the
network underneath is Bolt's own. A Blitz multiplayer program runs unchanged against other Bolt programs.

## Goals, non-goals, anti-goals

Goals:
- What a Blitz program sees (return values, ids, message types, order) matches `multiplay.cpp` and the help pages.
- The same on all three systems, with no new package.
- A hostile or broken peer can lose its own connection, and never crashes, hangs or exhausts the memory of others.
- A program that uses none of the commands behaves exactly as today and creates no socket and no thread.

Non-goals:
- Talking to real Blitz3D programs over DirectPlay.
- Modem and serial connections (the Blitz3D dialog offered them).
- Encryption or authentication of players. A net game is as open as a DirectPlay game was.
- Getting through home routers (NAT traversal). A host on the internet needs its port forwarded, as with DirectPlay.

Anti-goals:
- A window or dialog of the operating system.
- A firewall or other system setting changed by Bolt or by its tests.

## Decisions so far

| Decision | Who |
|---|---|
| No DirectPlay; same commands, same meaning, between Bolt programs on any system | decided |
| When the host leaves, the host migrates as in Blitz3D: one remaining machine becomes host and receives message 102 | decided |
| `StartNetGame` opens no dialog. A simple layer finds games with the same name; when more than one is found the player chooses the IP address | decided |
| Transport is TCP from `System.Net.Sockets`, the host relays, no package | proposed to the owner earlier, not objected to; my call |
| Built directly on `System.Net.Sockets` behind a small seam, not on the sockets session's branch (it has no commits yet) | my call |
| `StartNetGame` takes the game name from `AppTitle`, else from the program's file name | my call |
| `StartNetGame` with no game found hosts one; with one found joins it | my call, from the owner's description |
| The choice of address is asked with the host's existing `Write`/`ReadLine` (the `Input` line editor in the window, the console elsewhere) | my call |
| `reliable=0` is accepted; such messages may be dropped under overload, and are otherwise delivered in order | my call |
| Limits and timeouts in "Limits" below | my call |

## Approaches

1. **Host relays over TCP (chosen).** Every joiner holds one TCP connection to the host; the host forwards. One
   listener matters for play, order is free, and reliability comes from TCP. Costs: a message between two joiners
   takes two hops, and the unreliable path has TCP's head-of-line delay.
2. **Full mesh over TCP**, every machine connected to every other, as DirectPlay did. Host migration is then free,
   but every machine must be reachable from every other at all times, and the number of connections grows with the
   square of the machines. Rejected: more to go wrong for no gain a Blitz program can see.
3. **UDP with our own reliability** (or LiteNetLib). A true fast unreliable path. Rejected: a package needs approval,
   and our own reliable UDP is a project of its own; Blitz3D promises nothing about loss that TCP does not satisfy.

Migration is added to approach 1 by letting every joiner also listen (below), used only when the host is lost.

## What the Blitz program sees

All of this is from `multiplay.cpp` unless marked.

**Starting and stopping**
- `StartNetGame()`, `HostNetGame(name$)`, `JoinNetGame(name$, ip$)` return 0 for failure, 1 for joined, 2 for
  hosting. Called while a game is running, they raise `Multiplayer game already started`.
- `StopNetGame` leaves the game and forgets all players. With no game running it does nothing. The end of the run
  does the same.
- `CreateNetPlayer`, `DeleteNetPlayer`, `SendNetMsg` and `RecvNetMsg` with no game running raise
  `Multiplayer game not started`. `NetPlayerName`, `NetPlayerLocal` and the four `NetMsg...` functions never raise.

**Players**
- `CreateNetPlayer(name$)` returns the new local player's id (never 0), or 0 on failure. Other machines learn of it
  as message 100.
- `DeleteNetPlayer id`: a local player leaves the game and the other machines receive 101. An id of a remote
  player is only forgotten on this machine (Blitz3D deletes its own record even though DirectPlay refuses). An
  unknown id does nothing.
- `NetPlayerName(id)`: the name; `<all>` for 0; `<unknown>` for an id this machine does not know.
- `NetPlayerLocal(id)`: 1 for a player created on this machine, else 0.
- Player ids are non-zero positive integers, unique in the session and never reused in it. (DirectPlay's ids are
  arbitrary numbers; programs treat them as opaque.)

**Messages**
- `SendNetMsg(type, data$, from, to=0, reliable=1)` returns 1 when the message was accepted for sending, else 0.
  It returns 0 when `from` is not a local player, when `to` is neither 0 nor a known player, or when the data is
  over the size limit. `to` 0 is every player. The type travels as one signed byte, as in Blitz3D's `bbMsg`: 200
  arrives as -56. The data travels as bytes, one per character, by the conversion `WriteString` uses (Latin-1).
- `RecvNetMsg()` returns 1 and sets the current message, or returns 0 when nothing is waiting. It first resets the
  current message to type 0, data `""`, from -1 (DirectPlay's "unknown") and to 0, and those values stay after a 0.
  Order: all pending "new player" messages first, then everything else in the order it arrived.
- A message whose sender is a player local to this machine is never handed out, so a broadcast does not come back
  to its sender's machine, and a message from one local player to another is never seen.
- A message of type 0 is swallowed by `RecvNetMsg` (its loop goes on to the next message), as in Blitz3D.
- System messages, which the program sees with `NetMsgTo()` 0 and `NetMsgData()` `""`:

| Type | When | `NetMsgFrom()` |
|---|---|---|
| 100 | a player was created on another machine; also once for each player already in the game when this machine joins | the new player's id |
| 101 | a remote player was deleted, or its machine left or was lost | that player's id |
| 102 | the host left and this machine is now the host; only the new host receives it | -1 |
| 200 | the session is lost; the program should leave the game | -1 |

- The player table the program sees changes only inside `RecvNetMsg` (and the local player commands), as in the
  source. The players already in the game at joining are in the table at once, with their 100s pending. A player
  created later enters the table when `RecvNetMsg` reaches its record in arrival order, and its 100 is handed out
  by that same call or the next. A player leaves the table when its 101 is handed out. `NetPlayerName` and
  `NetPlayerLocal` answer from this table. `SendNetMsg` checks `to` against what has arrived from the network
  (DirectPlay's own knowledge), so a player whose 100 is still waiting can already be sent to.
- After 200 the game is still "started" for the commands (sends return 0, receives return 0) until `StopNetGame`.

**Open point of fidelity (my call, please check):** a broadcast is handed out once on each other machine that has
at least one local player. DirectPlay may hand it out once per local player of the receiving machine; I could not
settle that from the source, and the oracle cannot run it. It only matters for a machine with several local players.
A message to one player is handed out once on that player's machine. A machine with no local player receives no
user messages (the help says a player must be created first) but does receive the system messages.

## StartNetGame without a dialog (decided)

`StartNetGame()` does this:

1. The game name is the `AppTitle` text when the program has set one that is not blank, else the program's file name
   without its extension.
2. It searches for games with exactly that name for one second (see "Finding games").
3. None found: it hosts a game of that name and returns 2 (0 when hosting fails).
4. One found: it joins it and returns 1 (0 when joining fails).
5. Several found: it lists them and asks which, through the host's `WriteLine` and `ReadLine`. In a window that is
   the `Input` line editor at the text cursor; in a console it is the terminal.

```
Network games named "Tanks":
1: 192.168.1.20 (2 players)
2: 192.168.1.37 (1 player)
Game number: _
```

   A number from the list joins that game. Anything else returns 0.

`JoinNetGame(name$, "")` with an empty address does steps 2, 4 and 5 for the given name and returns 0 when none is
found. DirectPlay also searched the local network when the address was empty. An address may carry a port:
`192.168.1.20:47701`. A host name is accepted where an IP is.

For unattended runs and for hosts beyond the local network, `bolt run` takes (my call):

| Flag | Effect on `StartNetGame` |
|---|---|
| `--net-host` | hosts without searching |
| `--net-join <address>` | joins the game of the program's name at that address without searching |
| `--net-port <n>` | the first port used by all three starting commands instead of the default |

They set a `NetGame` options object on `BlitzRunOptions` (start mode, address, port, bind address, search targets,
timeouts), which the tests also use to stay on loopback with system-chosen ports.

## The network underneath

**Ports.** The default port is 47700 (my call; not 47624, which DirectPlay uses). A host listens on TCP there; if
the port is taken it tries the next, up to 47707, so several games can be hosted on one machine. It answers
searches on the UDP port of the same number. How a joiner given no port finds the right one is under "Finding games". The host binds all interfaces, so Windows may show its firewall prompt once,
as it did for DirectPlay.

**Session.** The host gives every machine a number (host 1, then 2, 3, ... in joining order, never reused) and its
own random 16-byte rejoin secret; the machine list carries the SHA-256 of each machine's secret, so the next host
can check a rejoin and no machine can rejoin as another. The game also has a random 8-byte public id. A player id is `machine * 65536 + n`, with `n` counting from 1 on that machine, so
`CreateNetPlayer` needs no answer from the host. Every machine holds the full list of machines (number, address as
the host sees it, listening port, hash of its secret) and of players (id, name), kept current by the host.

**Joining.** The joiner connects and sends a hello: a fixed 4-byte mark, the protocol version (a 16-bit number,
starting at 1), the game name and its own migration port. The host answers with a welcome (machine number, rejoin
secret, game id, the machine list, the player list) or a refusal carrying a reason code (version differs, name differs, game
full), then closes. Game names compare exactly, case included, as Blitz3D's `!=` does. A refused or
unanswered join returns 0; in debug mode the reason is written with `DebugLog`. Builds with different protocol
versions therefore refuse each other before anything else is exchanged.

**Frames.** After the hello every frame is a 4-byte length, a kind byte and a body: player created, player
deleted, machine joined, machine left, message (from, to, type, reliable flag, data), ping, goodbye, removed,
rejoin and its answer. A
length over the limit, an unknown kind or a body that does not parse ends that connection.

**Relaying.** The host forwards a message with `to` 0 to every other machine, and one with a player id to the
machine that owns it. Messages from one machine keep their order.

**Checking (everything from the network is hostile).** The host accepts from a connection only: player ids in that
machine's block; messages whose `from` is one of that machine's live players; names, data and counts within the
limits. A joiner checks the host the same way (a player the host announces may not lie in the joiner's own block; the
lists stay within the limits). A violation closes that connection: on the host the others receive 101 for that
machine's players; on a joiner it counts as losing the host.

**Never blocking the program, never blocking the network.** Sockets are served by background threads, which
always keep reading and (on the host) relaying; nothing the program does or fails to do stops them. `SendNetMsg` and
`RecvNetMsg` only touch queues. The queues are bounded (see "Limits"), and system records count against them:
- A machine's inbox is full: unreliable messages are dropped. A reliable message or a system record that does not
  fit means this machine has fallen too far behind: it leaves the game and its program receives 200. Nobody else is
  affected beyond the 101s. So a program paused in the debugger, or one that skips `RecvNetMsg` during a long load,
  stays in the game for as long as its inbox holds what arrives.
- An outgoing queue on the host is full (the other side's network is not taking data): unreliable messages are
  dropped; a reliable one makes the host remove that machine. The host first sends it a "removed" frame when it can.
- Only `StartNetGame`, `JoinNetGame` (search and connect, with timeouts) and `StopNetGame` (up to one second to
  flush) wait on the network.

A member of the game that floods it with reliable messages can in this way push out machines that do not keep up.
That is accepted (my call): it costs them the game, not a crash, a hang or their memory, and DirectPlay had no
defence either.

**Keeping alive.** Each side sends a ping when it has sent nothing for 2 seconds, and treats 10 seconds of silence as
a lost connection. The pings come from the background threads, so a paused program does not look dead.

**Host migration (decided).** Every joiner also opens a TCP listener when it joins (system-chosen port, sent in its
hello). The successor is the remaining machine with the lowest number.

A joiner loses the host in one of four ways, and only two start a migration:

| How | What the joiner does |
|---|---|
| The host said goodbye (`StopNetGame`, end of its run) | migrates |
| The connection closed or went silent, and a new TCP connection to the old host's address fails within 2 seconds | migrates |
| The connection closed or went silent, but the old host still accepts a TCP connection: only this machine was cut off | queues 200 |
| The host sent "removed", or the host broke the protocol | queues 200 |

Migrating:
- The machine queues 101 for each of the old host's players.
- The successor becomes host at once and queues 102 (so the survivor of a two-machine game becomes host). It accepts
  rejoins on its listener for 5 seconds from that moment; machines that have not rejoined by then are lost to it
  (101 for their players), and later rejoins are refused.
- Every other machine connects to the successor's address and port from the machine list and sends a rejoin: its
  machine number, its rejoin secret and its players. Where the list says loopback, it uses the address it reached
  the old host at. The successor accepts a rejoin only with a machine number from its list, the secret matching
  that machine's hash, and players in that machine's block.
- A rejoin that reaches the successor before it has itself lost the host is held, for up to 15 seconds: accepted
  if the successor becomes host in that time, refused otherwise. So machines may notice the loss at different times.
- A machine whose rejoin is refused, or unanswered after 15 seconds, or that cannot connect within 5 seconds, queues
  200. No machine tries a second candidate: that avoids two halves each electing a host. It follows that when the
  successor went down together with the host, everyone receives 200. (My call; say if a second candidate is wanted.)
- Messages sent while this happens are held and sent after the rejoin, within the queue bounds; messages that were
  on their way through the old host are lost, reliable or not. Player ids and names stay.
- The new host also answers searches: it binds a free UDP port among the eight and gives its real TCP port in the
  answers, so later joiners on the local network find the game as before.
- The joiner's listener binds all interfaces, so a Windows joiner may see the firewall prompt too. If the prompt is
  refused, that machine still plays, but cannot become host: the others then receive 200 when it is the successor.

## Finding games (decided)

A searcher sends a small UDP query (mark, version, wanted game name, padding) to the eight ports at the broadcast
address of each network interface and at loopback, then listens for one second. A host whose game name matches
answers the sender with its mark, version, name, game id, TCP port and player count. The same game answers once per
route it was reached by, so answers are deduplicated by game id; the loopback address is kept when there is one,
else the first to arrive. The list is ordered by address. The query is padded to the size of its answer and a host
answers at most 20 queries a second, so the layer cannot be used to flood a third party. Malformed queries and
answers are ignored.

A join to an address without a port first sends the query to that address alone and connects to the TCP port in
the answer; without an answer in one second it tries TCP on the eight ports in order.

## Limits (my call)

| Limit | Value | What happens beyond it |
|---|---|---|
| Machines in a session | 32 | a join is refused ("game full") |
| Live players per machine | 64 | `CreateNetPlayer` returns 0 |
| Players ever created per machine in a session | 65535 | `CreateNetPlayer` returns 0 |
| Player name | 255 bytes | `CreateNetPlayer` returns 0 |
| Game name | 255 bytes | the starting command returns 0 |
| Message data | 1 MiB | `SendNetMsg` returns 0 |
| Inbox of a machine | 4096 messages and 16 MiB | see "Never blocking the program" |
| Outgoing queue per connection | 4 MiB plus one message | see "Never blocking the program" |
| Connections not yet past the hello, on a listener | 16, each for at most 5 seconds | further ones are closed at once |
| Connect timeout | 5 seconds per address | the join returns 0 |

## Code shape

- `src/Bolt.Blitz/Runtime/NetGame/`: the session (players, inbox, relaying, migration), the protocol (frames,
  reading and writing with the checks), the search layer, and the seam: a small internal interface for "a listener
  and connections that carry byte streams", with one implementation on `System.Net.Sockets` and one in memory for
  tests. The seam is where the sockets session's layer can be joined later.
- `src/Bolt.Blitz/Runtime/Commands/NetGameCommands.cs`: the 14 commands, thin, on a per-run state from
  `BlitzRuntime.State<T>()` that is `IDisposable` (so the end of the run stops the game and its threads).
- `BlitzRunOptions.NetGame` and the three `bolt run` flags in `tools/Bolt.Cli`.
- Errors are `BlitzRuntimeException` with the two messages above. No string is used as a code: reasons and kinds
  are enums.
- The runtime does not know the program's file name today if no field holds it; the builder adds what step 1 of
  `StartNetGame` needs.

## Testing

Loopback only, system-chosen ports, listeners bound to loopback through the options, no outside host, no firewall
prompt, several players in one test process.
- Session logic on the in-memory transport: every row of "What the Blitz program sees", including the order of
  `RecvNetMsg`, the dropped local senders, type 0 and the signed type byte.
- Real loopback sockets with several runtimes in one process running Blitz programs: host and join, players coming
  and going, broadcast, one-to-one, joiner to joiner through the host, `StopNetGame`, end of run.
- Migration: host stops; host process gone; only one joiner cut off (it gets 200, the game goes on); two-machine
  game; early rejoin held; rejoin with a wrong secret or as another machine refused; a late machine gets 200; the
  new host receives 102, relays and is found by a search.
- Search: none, one and several games on loopback; the choice through `ReadLine`; a wrong answer returns 0.
- Hostile peers written as raw sockets: wrong mark, wrong version, oversized length, unknown kind, foreign player
  ids, forged `from`, too many players, long names, a peer that never reads, a peer that never finishes the hello,
  more than 16 half-open connections, a hostile host. Each ends only its own connection, within a time bound, and
  the others go on.
- A program without net commands creates no socket and no thread (the state is never created).
- The important tests must fail when the feature is switched off; the plan names the mutation each would catch.

## Deliverables

- The 14 commands, removed from the "not implemented" list.
- `samples/blitz/netgame.bb`: run it twice on one machine; the first hosts, the second finds and joins it; each
  moves a square the other sees.
- `docs/blitz-differences.md`: a short section on how Bolt's multiplayer differs from DirectPlay (no dialog, how
  games are found, TCP, the limits, what migration loses, the fidelity point above). Edits kept small; the file is
  shared.
- `docs/reports/command-coverage.md` through its generator; a short report `docs/reports/multiplayer.md`.
- Build with 0 warnings; `dotnet build`, then `dotnet test --no-build --blame-hang --blame-hang-timeout 10m` green.

## Left to the builder

Thread model inside the session (dedicated threads or async), the exact byte layout of each frame, class names,
how the tests cut a connection, and the wording of the `DebugLog` reasons.

## Changes while building

- **A later player's 100 comes in arrival order.** A player created after a message arrived is announced after that
  message, as multiplay.cpp's loop does. Only the players already in the game when this machine joined come first.
- **The double-fault split is accepted.** A joiner loses its link, the host tells the others, and the host then dies
  before that joiner's probe: the game splits into two, each with a host. Nobody crashes or hangs. The owner's review
  accepted this as a known limit.
- **A watchdog bounds every connection.** Silence, the deadline for a first frame, a write that makes no progress, and
  the close after a last frame are kept by a timer per connection, not by its writer thread, which may be stuck in a
  write the other side never reads. A joiner whose queue to the host overflows treats the link as lost (probe, then
  migrate or 200).
- **Names are compared as Latin-1 bytes.** Game and player names travel and are compared as the Latin-1 bytes the
  stream commands use, so a character beyond Latin-1 counts as `?`.
- **Rejoins are checked before they are held.** A machine that may still become host checks a rejoin's machine number,
  secret and players before holding it, so only members of the game can hold a place.
- **A new host rewrites the addresses.** At take-over it replaces loopback and empty entries of its list with the
  address it reached the old host at, and it records the address each machine rejoins from.
