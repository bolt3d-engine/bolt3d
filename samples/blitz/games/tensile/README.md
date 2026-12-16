# TENSILE

A first-person physics puzzle demo for Bolt3D: three clean white test chambers, one amber tether. Carry and stack
crates into staircases, hold buttons down, break glass with a charged pulse, climb a rope, swing over pits, pull
crates off shelves and knock down towers of blocks. Everything moves by Bolt's physics (`EntityBody`, `PushEntity`,
`ForceEntity`, `EntityVelocity`), and the chambers are lit with Bolt's shadows, glow and edge smoothing.

A game by Sviatoslav Kolesnyk. Music and sounds from OpenGameArt.org (CC0 and CC-BY 3.0), credited in
[`CREDITS.md`](CREDITS.md) and in the game. Every texture and model is drawn by the program itself.

## Running it

From the repository root (the .NET 10 SDK is needed):

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/tensile/main.bb --release
```

Add `--mute` for silence. The game opens a 1280 x 720 window (Settings can change it to 1024 x 576, 1600 x 900 or
1920 x 1080 for the next start); Alt+Enter (Option+Return on a Mac) switches to the full screen and back.

## Controls

| Key | What it does |
|---|---|
| W A S D (or arrows) | Move |
| Mouse | Look |
| Space | Jump; on the rope, hold to climb |
| Left mouse button | Fire the tether at an amber anchor plate or at an object; again to let go. While carrying: throw |
| Right mouse button (hold, then let go) | Pulse: a charged push. A full charge breaks glass |
| E | Carry or put down a crate (heavy crates can only be pushed) |
| Ctrl or C | On the rope: lower yourself |
| Q or mouse wheel up | On the rope: climb (like Space) |
| R | On the rope: let go with a jump |
| Esc | Pause menu (resume, restart the chamber, settings, quit to the menu) |

## The chambers

1. **Calibration** teaches moving and jumping (a hurdle), carrying and stacking (three crates make a staircase up a
   2.5-unit ledge), buttons (a crate must stay on one to hold a door open), the pulse (a glass wall), and jumping
   over two pits.
2. **Tension** teaches the tether: climb a rope up a 6-unit wall, swing over two pits from anchors on hanging beams,
   then pull a crate down from a high shelf with the tether and use it as a step to the exit.
3. **Synthesis** combines them: two buttons (a crate pulled off a shelf, and a heavy crate pushed down a channel), a
   glass wall to pulse away from across a pit before swinging over it, a tower of blocks in a doorway to knock down,
   and a rope climb to the exit platform.

Each chamber shows hints the first time you reach a new idea (Settings can switch hints off), keeps checkpoints
(falling into a pit puts you back at the last one), and objects that fall into a pit come back to where they started.

## Screens

Studio, engine and author cards (any key skips), a title splash while loading, the main menu over a live chamber
(Play or Continue, Level select, Settings, Credits, Quit), a loading screen per chamber, the pause menu, a chamber
complete screen with the time and the best time, and a "thank you for playing" ending followed by the credits.

The menus, the settings, the pause menu and the chamber-complete screen are Bolt's GUI (`GuiPanel`, `GuiButton`,
`GuiSlider`, `GuiCheckBox`), in the game's own look from `theme.txt`: graphite and white with the tether's amber. Up
and Down (or Tab) choose, Enter or Space press, Left and Right move a slider, Esc goes back one page; the mouse works
too. Each page opens on its first choice; on the chamber-complete screen Enter goes on to the next chamber (after a
moment, so a jump held at the finish does not). Intro cards, the loading screens, the credits
and the HUD are drawn by the game itself.

## Saved settings and progress

Mouse sensitivity, invert Y, field of view, music and sound volume, hints, window size, the chambers unlocked and the
best times are Bolt's preferences (`SetPref`, `PrefFloat`, `PrefInt`). Run from this folder, they are in the file
`.prefs` beside `main.bb`; in the game made with `bolt export`, in the player's own save folder. Delete the file to
start over.

## Tuning

The numbers that decide how the player feels are tweaks: `player/speed`, `player/jump`, `rope/climb`, `pulse/range`
and `world/gravity` (in `src/player.bb`). Try a value for one run, or keep it in `tweaks.cfg` beside `main.bb`, or press F1 for the tweaks panel:

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/tensile/main.bb --tweak player/jump=8.5
```

`bolt check main.bb --tweaks` lists them with their ranges. The autopilot's routes are made for the defaults.

## For testing

Words after `--` change how the game runs (any order):

| Word | Effect |
|---|---|
| `autotest` | Short intro, then the autopilot plays all three chambers with the real input and physics, shows the ending and the credits, and ends. A chamber it cannot finish stops the program with an error naming the step. Neither reads nor writes the saved settings. Its clock steps exactly 1/60 s per `Flip` and its random numbers start from a fixed seed, so the printed result is the same in every run, however fast the machine is. Normal play uses real time. |
| `shots` | Saves screenshots (BMP) into `samples/blitz/games/tensile/shots/` on the way (with `autotest`: every menu page too) |
| `beauty` | Saves framed pictures of each chamber into `shots/` and ends |
| `level N` | Starts chamber N at once (with `autotest`: from chamber N to the end) |
| `debug` | F4 free flight, F5 jump to the exit, F9 start the autopilot in this chamber, F12 a screenshot |
| `quick` | Short intro screens |
| `nosave` | Neither read nor write the saved settings |

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/tensile/main.bb --mute -- autotest
```

The smoke test `TensileTests` in `tests/Bolt.Blitz.SmokeTests` runs exactly that (about two and a half minutes); on
macOS through the runner: `dotnet run --project tools/SmokeRunner -- Bolt.Blitz.SmokeTests TensileTests`.

## Files

- `main.bb`: start-up and the main loop (menu, chambers, ending).
- `src/globals.bb`: constants, types and shared state. `src/save.bb`: the settings, kept as preferences.
- `src/textures.bb`: the procedural textures. `src/audio.bb`: sounds, music and the room hum.
- `src/ui.bb`: fonts, text, screen quads and the menus' look. `src/screens.bb`: intro, menus, credits, loading, ending.
- `theme.txt`: the look of the menus for Bolt's GUI.
- `src/world.bb`: building blocks of a chamber (panels, props, glass, anchors, buttons, doors, the exit).
- `src/player.bb`: the physics capsule, the camera and the tether device (tether, pulse, carrying), and the tweaks.
- `src/levels.bb`: the three chambers. `src/autopilot.bb`: the autopilot and its route through each chamber.
- `src/game.bb`: playing a chamber (input, HUD, pause, falls, the chamber's end, beauty shots).
- `media/`: music and sounds (see `CREDITS.md`), `credits.txt`: the credits the game shows.
