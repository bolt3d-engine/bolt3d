# Cargo Hill

A side-view delivery game for Bolt, and the demo of its 2D side: a little red cart on springy swing arms carries loose
crates, barrels and a fragile glass box over hills, jumps, a sagging plank bridge, a see-saw and rolling logs, by day,
at sunset and at night. Everything that moves is Bolt's 2D physics: the wheels are pinned to swing arms
(`CreateBodyPin`, with `BodyJointLimits`), springs from the wheels up to the cab and the tail board are the suspension
(`CreateBodySpring`), the cab and tail board are welded to the floor (`CreateBodyWeld`), the ground is a chain of
`CreateLineBody` segments, and the engine turns the wheels with pairs of opposite forces (`ForceBody` at a point).
No 3D at all: `Graphics`, images, `DrawBody` and 2D drawing.

A game by Sviatoslav Kolesnyk. Music, sounds and some pictures from OpenGameArt.org (all CC0), credited in
[`CREDITS.md`](CREDITS.md) and in the game. The cart, the level pieces, the hills and the night are drawn by the program.

## Running it

From the repository root (the .NET 10 SDK is needed):

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/cargo-hill/main.bb --release
```

Add `--mute` for silence. The window is 1280 x 720; Settings offers 1024 x 576, 1600 x 900 and 1920 x 1080 for the
next start. Alt+Enter (Option+Return on a Mac) switches to the full screen and back. A bigger window shows more of the
road.

## Controls

| Key | What it does |
|---|---|
| Right or D | Drive. In the air: lift the nose |
| Left or A | Brake, then reverse. In the air: lower the nose |
| Up or W | Boost (the blue bar; it refills while you do not use it) |
| R | Restart the level |
| Esc or P | Pause (resume, restart, settings, quit to the menu) |
| Up/Down (or Tab), Enter, Esc | Menus: choose, select, go back. Each menu opens on its first choice (play, resume, retry; the level select on the next level to play, a question on No), so Enter alone takes it |
| Left/Right | Settings: move a volume slider |

The menus are Bolt's GUI, so the mouse and a gamepad work in them too.

On the ground the engine's torque turns the body the other way, as a real one does: full throttle on a steep climb
lifts the nose and can flip the cart over backwards; braking hard dips it.

## Rules

Bring the cargo past the chequered flag. Cargo that falls out of the bed, or the glass box broken by a hard jolt, is
lost. Losing all of it, landing upside down or falling into a gorge fails the level.

Medals: **gold** for all the cargo within the gold time, **silver** for at most one piece lost within the silver time,
**bronze** for any delivery. Coins: 10 for each crate or barrel delivered, 25 for the glass box, 1 for each coin picked
up on the road, and a one-time bonus for a better medal than before (bronze 10, silver 25, gold 50).

## The garage

Three upgrades of three steps each (60, 140 and 260 coins). Each changes the physics:

- **Wheels**: the tyres' friction (`BodyFriction` 0.9, 1.3, 1.8, 2.5): steeper climbs without spinning.
- **Suspension**: the springs' frequency and damping (`CreateBodySpring`): the cart springs back less after a landing,
  so cargo stays in the bed.
- **Engine**: torque and top speed (425 up to about 620 pixels per second).

## The levels

1. **Gentle Hills**: driving and braking over rolling hills.
2. **Hop and Skip**: ramps and gaps; tilting in the air, landing on both wheels.
3. **Old Plank Bridge**: bridges of planks pinned end to end, sagging under the cart.
4. **The See-saw**: a plank on a post that tips over as the cart crosses it.
5. **Log Slide**: logs that roll down a climb towards the cart, and logs lying across the road.
6. **Goat Pass**: steep climbs and drops: throttle and brake control.
7. **Night Run**: the headlight shows the way; a jump, a bridge and logs in the dark.
8. **The Long Haul**: everything at sunset, the longest run.

## Screens

Engine logo, author card, a loading screen with a progress bar, the main menu over a live level, level select with
medals and best times, the garage, settings, credits, pause, level complete (medal, times, cargo, coins), level
failed (with the reason), and an ending after the first delivery of level 8.

The menus, the garage's upgrades, settings, pause and the result screens are Bolt's GUI (`GuiPanel`, `GuiButton`,
`GuiSlider`, `GuiGrid`, `GuiImage`...), in the game's own look: `theme.txt` beside the game gives the panels their
navy and amber (`GuiTheme "theme.txt"`). The logo cards, loading, credits, the ending and the HUD are drawn by the
game itself.

## Saved settings and progress

Bolt's preferences (`SetPref`, `PrefInt`, `PrefFloat`), in the file `.prefs` in this folder (an exported game keeps it
in the player's own folder): music and sound volume, window size, levels unlocked, medals, best times and cargo,
coins, upgrades. Read defensively: a missing value takes its default and a wild one is held in its range. Delete
`.prefs` to start over; Settings also has "Reset progress".

## Tuning

The numbers that make the cart feel as it does are tweaks (`Tweak`): `world/gravity`, `cargo/glass-break` (the jolt
that breaks the glass box), and the cart's `engine-torque`, `boost-force`, `boost-seconds`, `refill-seconds` and
`air-tilt`. Try a value for one run, or keep it in a `tweaks.cfg` beside the game, or press F1 for the tweaks panel:

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/cargo-hill/main.bb --tweak cart/boost-force=4000
dotnet run --project tools/Bolt.Cli -- check samples/blitz/games/cargo-hill/main.bb --tweaks
```

The self-test with a tweak changed tells at once what it does to all eight levels (`-- autotest`). `bolt run --json`
also gives the cart's speed and boost at the end (`Watch`).

## For testing

Words after `--` change how the game runs:

| Word | Effect |
|---|---|
| `autotest` | Every screen for a moment, then a bot drives all eight levels with fixed time steps, printing one line per level (delivered or failed, cargo kept, time, medal, frames), the level complete or failed screen after each, the ending, and an upgrade bench: each upgrade step measured on a test track (drag strip time and speed, how far up a steepening hill, the glass box's jolt and the floor's rebound after a drop). Never reads or writes the saved settings and progress. About 5 seconds. |
| `quick` | With `autotest`: each level only driven for 4 seconds (`level N opened`); no bench |
| `shots` | Saves screenshots (BMP) of every screen and level into `samples/blitz/games/cargo-hill/shots/` |
| `level N` | Starts level N at once (with `autotest`: only that level) |
| `nosave` | Never read or write the saved settings and progress |

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/cargo-hill/main.bb --mute --no-wait -- autotest
```

The smoke test `CargoHillTests` in `tests/Bolt.Blitz.SmokeTests` runs `autotest quick` and `autotest`, and checks that
every level is delivered and that every upgrade step changes the bench's numbers the right way. On macOS run it through
the runner: `dotnet run --project tools/SmokeRunner -- Bolt.Blitz.SmokeTests CargoHill`.

## Files

- `main.bb`: start-up, the command line, the main loop and the self-test.
- `src/globals.bb`: constants, types, shared state. `src/save.bb`: the settings and progress, as preferences.
- `src/gfx.bb`: the pictures (and the night's dithered darkness). `src/audio.bb`: sounds, the engine hum, music.
- `src/cart.bb`: the cart's bodies, joints and springs, the engine, the brakes, tilting.
- `src/world.bb`: building the ground and its pieces (jumps, bridges, see-saws, logs, coins), the scenery, drawing.
- `src/levels.bb`: the eight levels and the bench's test track. `src/play.bb`: one frame of play, cargo, coins,
  camera, HUD, medals, the bot and the upgrade bench.
- `src/ui.bb`, `src/screens.bb`: fonts, the GUI's look and helpers, and every screen. `theme.txt`: the GUI's look.
- `devtest.bb`: a harness for tuning: `-- <level> <frames> <shot every> <upgrade>` plays one level with the bot and
  traces position, speed, angle and cargo to stderr; level 50 runs the upgrade bench.
