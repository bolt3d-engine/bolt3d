# Nimbus Roll level files

One plain-text file per level: `level01.txt` ... `level10.txt` (and `testbed.txt`, level 99, a check of every
mechanic). Lines starting with `;` are comments. A file has header lines, a `map` block, then objects and the
autopilot route.

## Units

- The map is a grid of **cells**, 2 x 2 world units each. Column 1 is the left (west) of the map text, row 1 its top
  (north). Moving "north" = up in the map text = row number decreasing.
- **Heights** are in **steps** of 0.5 units, written as one character: `0`-`9`, then `a`-`z` for 10-35.
- The ball has a radius of 0.4 (it is 0.8 units across, a cell is 2). A maze wall is 1.6 units (3.2 steps) above
  its floor. A normal jump rises about 1.3 units (2.5 steps) and carries about 2 cells at full speed; the light ball
  jumps about 2.2 units; the heavy ball barely hops (0.4 units).
- Top speed is about 9 units/s (4.5 cells/s).

## Header

```
name Up and Over                 ; shown in menus and the HUD
intro Ramps lift you, jumps...   ; one line shown under the level in level select
par 60                           ; seconds; finishing faster gives a time bonus
music level2                     ; level1, level2 or level3 (their files: TuneFile in src/audio.bb)
sky 1                            ; 0 morning, 1 noon, 2 sunset, 3 twilight
camera 0                         ; starting camera yaw in degrees: 0 looks north, 90 east, -90 west, 180 south
lives 3                          ; lives for this level (default 3)
```

## Map

```
map
.. .. G1 .. ..
.. _1 _1 #1 ..
S0 n0 .. .. ..
end
```

Each cell is **two characters** (type, height), cells are separated by **one space** (so cell k starts at
character 3k-2 of the line). `..` is empty sky. Keep every row starting at the first character of the line.

| Type | Meaning |
|---|---|
| `_` | floor |
| `#` | maze wall: a block 1.6 units high on top of its floor height |
| `i` | ice floor (no grip: the ball slides) |
| `=` | narrow wooden bridge running east-west (0.8 wide) |
| `\|` | narrow bridge running north-south |
| `+` | narrow bridges crossing |
| `n` `s` `e` `w` | ramp: rises by 1 step toward north / south / east / west. Its low edge is at the cell's height, its high edge one step higher, so the next cell beyond should be one step higher |
| `^` `v` `>` `<` | steep ramp: rises 2 steps toward north / south / east / west (good for jumps) |
| `S` | start (floor). Exactly one |
| `G` | goal (floor with the golden ring). Exactly one |
| `C` | checkpoint (floor with a flag): falling returns you to the last one touched |
| `*` | gem on a floor (score +100) |
| `o` | bumper: a pink post on a floor that kicks the ball away |
| `x` | crumbling tile: starts to shake when the ball touches it and falls after 0.9 s. Tiles come back after a fall |
| `K` | switch: rolling over it opens every `D` door |
| `D` | door (orange block, as tall as a wall) opened by `K` |
| `J` | heavy switch: only the heavy ball presses it; opens every `F` door |
| `F` | door (purple) opened by `J` |
| `L` `H` `M` | ball changer pad: light / heavy / normal ball |
| `P` `Q` `U` | teleporter entry; sends the ball to `p` / `q` / `u` (exit pads) |

Falling below the lowest part of the level costs a life and returns the ball to the last checkpoint (as a normal
ball, with crumbling tiles restored).

## Objects (after `end`)

Positions are `col row height` like the map (fractions allowed). Directions: `n s e w`, and `u` (up) for fans.

```
mover  col row h   dcol drow dh   period phase  [wcells dcells]
```
A platform (1 x 1 cells unless `wcells dcells` say otherwise; top at height h) gliding smoothly back and forth
between (col,row,h) and (col+dcol, row+drow, h+dh), one round trip every `period` seconds, starting at `phase`
(0..1 of the trip; 0.5 = starts at the far end). The ball standing on it is carried. Vertical: `dcol drow` 0 and dh
non-zero (an elevator).

```
spinner col row h  length  speed  angle
```
A rotating wooden bridge, `length` cells long and 1.1 units wide, top at height h, turning about its centre at
`speed` degrees/s (negative turns the other way), starting at `angle` degrees (0 = lies north-south, 90 =
east-west). The ball on it turns with it.

```
sweeper col row h  length  speed  angle
```
A red bar at ball height sweeping round its post (on the floor at height h): it pushes the ball, maybe off the edge.

```
piston col row h  dir  period  phase
```
A block on the floor of cell (col,row) that shoots one cell out toward `dir` and slides back, every `period` s.

```
fan col row h  dir  length  strength
```
Wind from the cell (col,row) toward `dir` over `length` cells (1 cell wide, 2.5 units tall); `u` blows upward
(`length` cells high). Strength 20-40. The light ball feels it fully, the normal ball at 45 %, the heavy ball hardly.

```
hint col row radius  text...
```
A hint shown at the bottom of the screen while the ball is within `radius` cells of (col,row).

## The autopilot route (`wp` lines)

Every level has a route the autopilot rolls along: the self-test plays every level with it (and the menus show it
in the background), so **a level is only done when the autopilot finishes it**.

```
wp col row [flags...]
```

Waypoints are visited in order. The ball steers to each and slows for sharp turns by itself. Flags:

| Flag | Meaning |
|---|---|
| `j` | jump on reaching this waypoint (put it just before the edge, with `s8` or so, and the next waypoint across the gap) |
| `sN` | top speed toward this waypoint, units/s (default 7; at most 9) |
| `tN` | how close counts as reached (default 0.6 units) |
| `wN` | wait N seconds here |
| `a` | wait here until the way on is open: a mover has arrived at the next waypoint, or the mover this waypoint rides is at the end nearest the next waypoint, or a spinner near this or the next waypoint lies along the way |
| `m` | this waypoint rides a mover: it is wherever the mover nearest to (col,row) is. Use `m a` to wait on it |

The pattern for a mover: `wp <edge cell> a`, `wp <mover start cell> m a`, `wp <landing cell>`.
For a spinner: put the `a` waypoint just inside the spinner's reach (within `length*2/2 + 0.5` units of its centre,
for example `wp 10 11.6 a` for a 3-cell spinner centred on row 10), then the cell beyond it. The cell before
the gap is too far for a spinner longer than about 2 cells.

The `a` check compares horizontal positions only: it cannot tell an elevator at the top from one at the bottom.
For a lift, keep it in step with what comes before it and ride it with `m wN` (see level 4).

A jump waypoint goes about 0.1 before the edge, on the near side; route checking rounds a waypoint to the
nearest cell and flags one over an empty cell.
After a teleport the autopilot goes on from the waypoint nearest the exit pad (put one on the exit pad, then go on).
Put waypoints at cell centres, at every turn. Gems: route through them if the autopilot should collect them.

## Checking a level

From `samples/blitz/games/nimbus-roll`:

```
../../tools/Bolt.Cli/bin/Debug/net10.0/bolt run main.bb --mute --no-wait -- autotest level 3 fast trace shots
```

prints `level 3 finished: time ..., gems a/b, falls n` or `NOT finished` with where the ball is; `trace` logs the
ball every half second (cells, height, what it stands on, the next waypoint) on standard error, and warns about
waypoints over empty cells; `shots` saves `shots/11-level3.png` (8 s in) and `shots/12-complete-3.png`. A level is
good when the autopilot finishes it with **0 falls**. `level 99` is the testbed.
