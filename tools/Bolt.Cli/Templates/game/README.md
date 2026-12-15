# {{TITLE}}

Collect every coin before the time runs out. Started from Bolt's game template (`bolt new game`).

- Arrow keys or WASD: roll. Esc: pause, and back one screen in the menus.
- Settings (window size, fullscreen, difficulty) and the best time are Bolt preferences: they are saved to the file `.prefs` beside `main.bb`.
- Numbers to tune (`player/speed`, `coin/reach`, `camera/back`, `camera/height`) are tweaks: `bolt run main.bb --tweak player/speed=0.25`, or a line in `tweaks.cfg` beside `main.bb`.

## Layout

| | |
|---|---|
| `main.bb` | The main loop: one `Select State` per frame, each state with its own update. |
| `src/globals.bb` | Constants, the states, shared variables, small helpers. |
| `src/settings.bb` | The settings and the best time as preferences (`PrefInt`, `SetPref`); opening the window. |
| `src/world.bb` | The 3D world, built from code: floor, player, coins, the autotest's bot; the tweaks. |
| `src/screens.bb` | Logo, loading, menu, settings, credits, play, pause, won and lost; the menus are Bolt's GUI (`GuiPanel`, `GuiButton`...). |
| `theme.txt` | The look of the GUI (colours, accent), loaded with `GuiTheme`. |
| `tests/menu.txt` | A scripted walk through the menus for `--input`. |
| `CREDITS.md` | Every third-party asset (and the credits screen in `src/screens.bb`). |

## Running it

```bash
bolt run main.bb
```

`bolt export main.bb` makes an app of it for players who do not have Bolt (macOS for now; `bolt help export`).

## Checking it

These run without taking the screen, with time fixed to 1/60 s per frame, so every run is the same:

```bash
bolt check main.bb
bolt run main.bb --headless --mute --fixed-time --frames 3000 --timeout 60 -- autotest
bolt run main.bb --headless --mute --fixed-time --frames 300 --shot 50,100,210,290 --input tests/menu.txt
```

- `bolt check` prints `ok`, or the error with a hint, and warnings about likely mistakes.
- `-- autotest` plays by itself: it prints `coin taken at frame N` and `won at frame N`, then ends with exit code 0, or
  3 when the time runs out. It never writes `.prefs`.
- `bolt check main.bb --tweaks` lists the tweaks with their ranges.
- `--shot` saves `frame-000025.png` and so on beside `main.bb`: open them and look.
- `--input tests/menu.txt` presses keys at chosen frames (it changes the difficulty, so `.prefs` appears; delete it after); `--dump-scene 150` prints where every entity is.

Keep the autotest passing as the game grows: a new level or rule gets a line it prints and a check in the bot.
`bolt help <Command>` prints any command's page; `bolt help agents` is the guide for coding agents.
