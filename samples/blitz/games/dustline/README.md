# Dustline

A rocket lands on a barren planet every day. It brings colonists and takes away whatever cargo you have hauled to
the pad. You lay monorail lines from the landing pad to outposts near ice, ore and crystal, house colonists there,
put them to work, and send the cargo back before the rocket leaves. Every colonist costs a wage each day: take in
more people than you can put to work and the wages push you into debt.

A game by Sviatoslav Kolesnyk, written in Blitz BASIC for Bolt3D, with the 3D models of Kenney's Space Kit. One
random map per game, on one of four kinds of planet, about 20 to 40 minutes.

## Running it

From the repository root:

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/dustline/main.bb
```

Add `--release` for a faster build without debug checks, `--mute` for silence. The game opens in a window;
Alt+Enter (Option+Return on a Mac) switches to the full screen and back. The window size is chosen in Settings and
applies the next time the game starts.

## Controls

| Key | What it does |
|---|---|
| W A S D or the arrow keys | Move the view |
| Mouse wheel, or + and - | Zoom |
| Q / E | Turn the view a quarter turn |
| 1 to 6 | Pick a tool: Station, Dome, Extractor, Line, Train, Demolish (or click it in the toolbar) |
| Left click | Use the tool on the tile under the mouse |
| Right click | Cancel the tool's current step |
| Mouse over a building, a train or a deposit (no tool in hand) | A card says what it is doing, and what to do when it has stopped |
| Space | Pause / resume (at the speed you had before the pause) |
| `[` and `]` | Slower / faster (pause, 1x, 2x, 3x; the speed buttons at the top work too) |
| Esc | Cancel the tool step; with nothing to cancel, the pause menu |

When the rocket lands a panel asks how many colonists to take (Left/Right or the buttons, Enter or the Take
button). The game waits for you. In menus: Up/Down (or Tab) or the mouse choose, Enter, Space or a click picks,
Left/Right move a volume slider, Esc goes back. Each menu opens on its first choice, so Enter alone picks it.

## The game

- **A day** is 120 seconds at normal speed. The rocket lands at the start of the day, waits until three quarters
  of it have passed, then lifts off and sells everything on the pad. Payday is at the end of the day.
- **Colonists.** The rocket offers 4 on day 1, rising by about one every two days. You choose how many to take,
  up to the free beds; the panel shows the beds, the open jobs and the wage. Each costs $15 a day from the moment
  they land; the top bar shows what the coming payday will cost (red when you cannot pay it). Colonists who lose
  their home (a dome or station demolished) move into the next free bed by themselves.
- **Building.** Station $300 (anywhere free). Dome $200 (within 2 tiles of a station, houses 6). Extractor $250
  (on a deposit within 3 tiles of a station, up to 4 workers, makes one resource). Line $25 per tile, with its
  first train: click one station, then another, and the track lays itself along the cheapest way. Two stations
  have one line between them; for more seats buy an extra train, $400 ($20 a day each). Demolish gives half the
  price back; a station goes with its domes, extractors, lines and trains (the tip lists them). The landing pad is a station with a base camp of 6 beds.
- **Resources.** A worker makes 3 ice ($10 each), 2 ore ($20) or 1 crystal ($45) a day. Ice is common near the pad,
  crystal is rare and far away.
- **Stations** hold 30 crates. When a station is full its extractors stop until a train takes some away: buy a second
  train or shorten the way. The landing pad has no limit.
- **Trains** run back and forth at 2 tiles a second, carrying 6 colonists or 10 cargo. Colonists go out to
  stations with room, cargo comes back to the pad; with several hops it finds its own way.
- **Debt.** At payday the wages are charged even if money goes below zero. Then 20% of the colonists leave at once
  (idle ones first), and the event log says why. Two paydays in a row below zero lose the game.
- **Target.** 100 colonists by day 30. Reaching it on any day wins; day 30 passing loses. The best win (fewest
  days) is shown on the title screen.

**Strategy hint.** House colonists where there is work: build the dome and the extractor together, and take only as
many colonists as you have jobs and beds for. New arrivals fill outposts with open jobs first and the base camp
last, so a full base camp is a sign that you need more outposts, not more people. Ore and crystal pay more per
worker than ice, but they are farther away: a long line is paid back by the trains carrying it.

## What you see

Everything that moves in the numbers moves on the screen.

- An extractor that works drills, smokes and shows a green lamp; its workers stand around it, and a rover carries each
  finished crate along a road to the station. One that has stopped has a red or orange lamp and a sign: no workers,
  or the station is full. A station with no line to the pad has a sign too.
- Every crate at a station, on a train and on the pad is one unit: blue ice, orange ore, violet crystal. The rocket
  takes the pad's crates aboard just before lift-off. Labels over the stations count crates and waiting people.
- Every colonist is a figure: at work, at home or waiting on a platform. Riders sit on the train's first car, up to 6,
  crates on the second, up to 10. A lamp on a dome is a bed in use.
- The day passes: long shadows in the morning, night after the rocket has left.

## Settings and the best result

Settings: sound volume, music volume, window size (640 x 480 to 1920 x 1080), shadows (off is faster on a slow
computer). They are kept with the best result as Bolt's preferences (`SetPref`, `PrefFloat`, `PrefInt`): in the file
`.prefs` in the game's folder, or in the player's save folder in a game made with `bolt export`. A missing value, or one
out of range, gives the default. The file is not kept in git. The test modes neither read nor write it.

The menus are Bolt's GUI (`GuiBegin` ... `GuiEnd`); their look, the navy frames and the Kenney Future lettering of the
interface art, is the theme file `theme.txt`.

## Tuning

The economy's numbers (prices, costs, wages, production, train speed, the rocket's first offer) are tweaks: change
one for a single run without editing the code, and let the bots tell what it does to the balance:

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/dustline/main.bb --headless --fixed-time --tweak cost/wage=20 -- autotest
```

`bolt check main.bb --tweaks` lists them with their defaults and ranges; a `tweaks.cfg` beside the game keeps values
for good, and F1 opens the tweaks panel.

## Self-test, bots and screenshots

Words after `--` choose how it runs:

| Words | What happens |
|---|---|
| `selftest` | Runs the checks on the rules, settings, paths and trains, prints "passed / failed" and ends |
| `autotest` | Bots play whole games headless, with time driven by a frame counter: the careful bot on seeds 1 to 5, the greedy bot on seeds 1 to 3, the idle bot on seed 1. Prints a line a day and each result, and ends. Saves no screenshots |
| `autotest quick` | The careful bot plays two days on seed 1, then every screen is shown once and saved into `shots/` (`auto_*` files) and the music is toured |
| `shots` | Builds a colony by script and saves pictures of the screens and views into `shots/` |
| `shots small` / `shots tiny` | The same in an 800 x 600 or 640 x 480 window (files get an `s800_` or `s640_` prefix) |
| `seed N` | A normal game on the map of seed N. With `autotest`, the careful, greedy and idle bots play that one map instead of the fixed seeds; with `autotest quick`, the careful bot plays it |
| `trace` | Prints a line at each change of screen and each rocket panel (used by the keyboard smoke test) |

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/dustline/main.bb --no-wait --mute -- selftest
```

The smoke tests in `tests/Bolt.Blitz.SmokeTests/DustlineTests.cs` run these and also type keys into the game. On
macOS run them through the runner:

```
dotnet run --project tools/SmokeRunner -- Bolt.Blitz.SmokeTests "Dustline"
```

## Files

- `main.bb`: start-up, command line, the main loop, the screenshot script.
- `src/globals.bb` the numbers and shared state; `map.bb` the random map; `path.bb` track routes; `build.bb`
  building and demolishing; `network.bb` where colonists and cargo go; `trains.bb` the trains; `economy.bb` the
  day, the rocket, production, payday and the end; `play.bb` tools and input; `hud.bb` the interface;
  `view.bb` the scene and the camera, `models.bb` the kit's models,
  `scenery.bb` the land, `structures.bb` buildings, rocket, crates and rovers, `railway.bb` track and trains,
  `people.bb` the colonists, `fx.bb` light, shadows, smoke and the time of day; `screens.bb` menus, settings, credits, pause, win and lose;
  `save.bb` settings and best result; `audio.bb` sound and music; `selftest.bb` and `autotest.bb` the checks and
  the bot.
- `theme.txt`: the menus' look.
- `media/`: models, interface art, sounds and music (credited in [`CREDITS.md`](CREDITS.md) and in the game's Credits screen).

## Licence

The program is under the repository's Apache 2.0 licence. The media keep the licences of their authors (CC0 and
CC-BY), listed in [`CREDITS.md`](CREDITS.md).
