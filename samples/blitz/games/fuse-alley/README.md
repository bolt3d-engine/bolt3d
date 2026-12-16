# Fuse Alley

A bomb maze for 2 to 4 players, and the demo of Bolt's network game. Walk a maze of walls and crates, drop bombs that
go off in a cross, break crates for power-ups, and be the last one standing. Play against three bots on one machine,
or with friends on the same network: one machine hosts, the others join by the host's address or by searching the
network, and bots fill the empty places.

The network side is Blitz's own net game commands (`HostNetGame`, `JoinNetGame`, `CreateNetPlayer`, `SendNetMsg`,
`RecvNetMsg`), which Bolt runs between Windows, macOS and Linux: a match was played between all three (see "Checked"
below). The mazes are `Data` lines in [`src/mazes.bb`](src/mazes.bb), checked when the game starts. No physics: a
grid, a few arrays and the rules in [`src/match.bb`](src/match.bb).

Characters, tiles, bombs and flames from Bomb Party (CC-BY 3.0), music and sounds from OpenGameArt.org (CC0), credited
in [`CREDITS.md`](CREDITS.md) and in the game.

## Running it

From the repository root (the .NET 10 SDK is needed):

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/fuse-alley/main.bb
```

Add `--mute` for silence. The window is 640 x 480; Settings has the whole screen (Alt+Enter, Option+Return on a Mac,
switches too), your name and the volumes.

## Playing on the network

1. On one machine choose **Host a network game**. The lobby shows the addresses others can join with
   (`Others join with: 192.168.1.20`).
2. On the others choose **Join a network game**, type that address and press Join. Leave the address empty to search
   the network for a game of Fuse Alley.
3. The host adds bots to fill places if they like, picks the maze and the wins needed, and starts the match.

The host runs the match; the others send only their keys, so every screen shows the same match. If the host leaves,
the match ends for everyone. The host listens on TCP port 47700 (or the next free one up to 47707) and answers
searches on the UDP port of the same number: Windows may ask whether Bolt may use the network, and a firewall on the
host must let those ports in. `bolt run main.bb --net-port 47750` hosts on another port; then join with
`address:47750`.

## Controls

| Key | What it does |
|---|---|
| Arrow keys or WASD | Walk (a gamepad's stick too) |
| Space | Drop a bomb (a gamepad's first button too) |
| Esc | Practice: pause. Network game: ask to leave (the match goes on meanwhile) |
| Up/Down, Enter, Esc | Menus: choose, select, go back. The mouse works too |

## Rules

- A bomb goes off 2.5 seconds after it is dropped, in a cross as long as its owner's flame. Walls stop the flames;
  the first crate they meet breaks; other bombs they reach go off at once.
- A player standing in a flame is out of the round. A player can walk off the bomb they just dropped, but not onto
  another one.
- Crates can hide power-ups: **red**, one more bomb at a time (up to 8); **orange**, a longer flame (up to 8);
  **blue**, faster (up to twice as fast).
- The last player standing takes the round; when the last two go in the same bang, or after two minutes, nobody does.
  The first to the wins needed takes the match; after 2 x wins + 1 rounds the most wins takes it, unless two share
  the most.
- Each round is in the next maze, so a match visits them all.

## The mazes

Four mazes, each 15 x 13 tiles, written as text in `src/mazes.bb`:

```
Data "Crossroads"
Data "###############"
Data "#1.????.????.2#"
...
```

`#` is a wall, `+` a crate that is always there, `?` a crate in four rounds of five (the round's seed decides), `.`
floor that stays clear, and `1` to `4` the starts. Add a maze by adding its name and 13 rows before the `"-"` line:
`LoadMazes` checks every row's length, the characters, the walls round the edge and the four starts, and stops with a
message that names the maze and the row.

## The bots

A bot sees only what every machine sees (`src/bots.bb`): it marks the tiles a bomb will reach, walks out of danger by
the shortest safe way, drops a bomb next to a crate or in line with another player only when it can still walk out of
that bomb's way in time, and otherwise walks to the nearest power-up, crate or player. The self-tests let a bot play
for this machine too.

## How the network game works

`src/net.bb` has it all, about 300 lines:

- **Lobby**: the host keeps the four places. A machine that joins (message 100) takes a free place; the host sends
  everyone `M_LOBBY` (who plays where, the maze, the wins needed), reliably.
- **Keys**: each frame a guest sends `M_INPUT`, "direction,bomb presses so far", to the host, unreliably. Counting the
  presses means a message that is late or dropped never loses a bomb.
- **Snapshots**: each frame the host steps the match (`StepMatch`) and sends everyone `M_SNAP`, the whole match as
  text (the phase, the four players, 195 tile characters, 195 flame characters and the bombs), about 600 bytes,
  unreliably: a newer one follows a frame later. A guest reads it into the same arrays the host uses and draws them.
- **Results**: at the end of a round the host sends `M_ROUND` with the scores and `MatchHash()`, a number that sums up
  the maze and the players, reliably; a guest checks it against its own copy.
- **Sounds** come from what changed between two frames (a new bomb, more flames, a player fewer), so a guest hears
  the same as the host without being told.

## Test modes

```
bolt run main.bb --headless --mute --fixed-time --frames 30000 -- autotest
```

shows every screen, checks the mazes, then four bots play a practice match to two wins on a fixed clock: the same
result on every run. It prints a line per round (`round 1: winner Bot Moss (place 3), scores 0-0-1-0, 2251 frames,
64 crates, hash 7827322`) and ends with exit code 0, or 3 when something failed. `wins N` sets the wins needed.

The network self-tests play a real match, a bot for each machine:

```
bolt run main.bb --headless --mute -- autotest host players 3 bots 1 wins 2 name Mac
bolt run main.bb --headless --mute -- autotest join address 192.168.1.20 name Windows
```

The host waits for `players - 1` machines to join (`wait S` seconds, 120 by default), adds `bots` bots and plays; a
guest keeps trying to join for as long. Both print the same round lines, and a guest prints
`this machine's copy differs` and fails if its copy of the match ever disagrees with the host's at the end of a round.
In real time, so the matches differ from run to run.

The smoke tests are `tests/Bolt.Blitz.SmokeTests/FuseAlleyTests.cs`: the practice self-test, and a host and a guest
as two processes on one machine.

## Checked

On 2026-12-16, matches to two wins between three machines on one home network: an Apple silicon Mac hosting
(`autotest host players 3 bots 1`) with one bot, a Windows 11 PC and a Fedora Linux PC joining
(`autotest join address <the Mac's address>`), each played by its bot. In the last run all three printed the same
four round lines and the same result (Bot Fern, 1-0-1-2), both guests received all 8,427 of the host's snapshots, and
their copies of the match agreed with the host's at the end of every round.

## Files

| File | What is in it |
|---|---|
| `main.bb` | The main loop and the self-test driver |
| `src/globals.bb` | Constants, states, small helpers |
| `src/settings.bb` | The name, volumes and screen, kept as preferences |
| `src/mazes.bb` | The mazes as Data lines, and their check |
| `src/match.bb` | The rules: moving, bombs, flames, power-ups, rounds |
| `src/bots.bb` | The bots |
| `src/net.bb` | The network game |
| `src/media.bb` | Loading the media, music, and the sounds of a frame |
| `src/draw.bb` | Drawing the match |
| `src/screens.bb` | The screens: menu, settings, help, credits, join, lobby, play |
| `theme.txt` | The look of the menus (`GuiTheme`) |
