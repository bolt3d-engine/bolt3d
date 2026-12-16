# Nimbus Roll

A ball rolls through labyrinths floating high above the clouds. Ten levels, from a gentle first island to the Sky
Citadel: narrow bridges, ramps and jumps, drifting platforms, turning bridges and sweeping arms, teleporters, bumpers
and pistons, crumbling tiles, switches and gates, fans, and a light and a heavy ball.

A game by Sviatoslav Kolesnyk, written in Blitz BASIC for Bolt3D. The ball is a real physics body (Bolt's
`EntityBody`, `ForceEntity`, `WorldGravity` and friends), and so are the platforms, gates and bumpers.

## Running it

From the repository root:

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/nimbus-roll/main.bb
```

Add `--release` for a faster build without debug checks, `--mute` for silence. The game opens in a window;
Alt+Enter (Option+Return on a Mac) switches to the full screen and back. The window size is chosen in Settings.

## Controls

| Key | What it does |
|---|---|
| W A S D or the arrow keys | Roll (relative to the camera) |
| Mouse | Turn the camera (left/right) and tilt it (up/down); can be switched off in Settings |
| Q / E | Turn the camera |
| Space | Jump |
| R | Back to the last checkpoint (costs a life) |
| Esc or P | Pause menu |
| F12 | Save a screenshot (`screenshot<time>.png` beside the game; in an exported game, in its save folder) |

Every key but the arrows, Esc, P and F12 can be changed in Settings > Controls. The menus are Bolt's GUI: Up/Down (or
Tab) move between choices, Enter or a click picks, Left/Right move a slider, Esc goes back. The gamepad works there too.
Each menu opens on its first choice, so Enter alone picks it; the level select opens on the next level to play and
shows the blurb of the level chosen.

## The game

- **Lives and checkpoints.** Falling off costs a life and puts the ball back at the last checkpoint flag it touched.
  With no lives left the level is lost (Game over: try again or go to the menu).
- **Score.** 1000 for finishing, 100 a gem, 250 for each life left, and 20 a second under the level's par time.
  The best time, score and gems of each level are kept.
- **Progress.** Finishing a level unlocks the next; Level select plays any unlocked level. After level 10 comes the
  ending and the credits.
- **Settings:** music and sound volume, mouse camera on/off, mouse sensitivity, invert, camera that follows the ball,
  timer on/off, window size (800 x 600 to 1920 x 1080), graphics quality (Low: no shadows; Medium: shadows; High:
  shadows, glow and antialiasing), the keys, and resetting the progress.
- Settings and progress are Bolt's preferences (`SetPref`, `PrefInt`, `PrefFloat`): saved as you change them, in the
  file `.prefs` beside the game, or in the player's save folder in a game made with `bolt export`.

## The look of the menus and the numbers to tune

- The menus (main menu, level select, settings, controls, pause, level complete, game over) are Bolt's `Gui` commands.
  Their look, deep sky-blue panels with sunny yellow accents, is the theme file `theme.txt`, read by `GuiTheme`.
- The gameplay numbers are tweaks: the ball's acceleration, top speeds and jumps, gravity, the bumpers' kick and the
  camera's distance, turn speed and follow. `bolt check main.bb --tweaks` lists them; `bolt run main.bb --tweak
  ball/jump=8` tries a value for one run, a `tweaks.cfg` beside the game keeps it, and F1 opens the tweaks panel. `Watch` shows the ball's speed.

## The levels

| # | Name | What is new |
|---|---|---|
| 1 | First Steps | Rolling, the camera, jumping, gems, checkpoints |
| 2 | Narrow Ways | Narrow bridges and a walled maze |
| 3 | Up and Over | Ramps, terraces and jumps over gaps |
| 4 | Drifting Isles | Moving platforms and an elevator |
| 5 | Turning Tides | Rotating bridges, sweeping arms, pistons |
| 6 | Warp Gardens | Teleporters and ice |
| 7 | Bumper Bay | Bumpers, pistons and an ice slide |
| 8 | Crumbling Keep | Tiles that fall away under the ball |
| 9 | Gates of the Wind | Switches and gates, fans, the light and the heavy ball |
| 10 | The Sky Citadel | Everything, in one long climb |

The levels are plain text files in `levels/`, described in [`levels/FORMAT.md`](levels/FORMAT.md): a map of cells,
the moving parts, and the route the autopilot rolls along.

## Self-test and screenshots

Words after `--` choose how it runs:

| Words | What happens |
|---|---|
| `autotest` | Goes through every screen by itself, plays every level with the autopilot, shows the ending, prints one line per level and ends. Reads and writes no preferences. |
| `autotest brief` | The same, but each level only for three seconds |
| `autotest level N` | Only level N (`level 99` is `levels/testbed.txt`, every mechanic in a row) |
| `fast` | With `autotest`: draws one frame in eight, so the levels run faster than real time |
| `ending` | With `autotest`: only the ending, then it ends |
| `trace` | With `autotest`: writes where the ball is every half second (debug log, standard error) |
| `shots` | With `autotest`: saves pictures of the screens and levels into `shots/` |
| `level N` | Without `autotest`: starts the game at level N |

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/nimbus-roll/main.bb --mute -- autotest fast
```

The smoke test `tests/Bolt.Blitz.SmokeTests/NimbusRollTests.cs` runs `autotest brief fast` (and, with
`BOLT_LONG_TESTS=1`, the whole game with `autotest fast`).

## Files

- `main.bb`: start-up, the flow from screen to screen, playing a level, the self-test.
- `src/globals.bb` constants and shared state; `settings.bb` settings, keys, saved progress (as preferences); `audio.bb` sound and
  music; `gfx.bb` the textures, meshes, sky, clouds and sparks the game makes itself; `ui.bb` the display, fonts,
  text and the menus' helpers; `level.bb` reading and building levels and their moving parts; `play.bb` the ball, the camera,
  what the ball meets, the HUD and the autopilot; `screens.bb` every screen.
- `theme.txt`: the menus' look.
- `levels/`: the ten levels, the testbed and the format.
- `media/`: music, sound effects and textures from OpenGameArt.org (credited in [`CREDITS.md`](CREDITS.md) and in
  the game's Credits screen, `credits.txt`).

## Licence

The program and the levels are under the repository's Apache 2.0 licence. The media keep the licences of their
authors (CC0 and CC-BY), listed in [`CREDITS.md`](CREDITS.md).
