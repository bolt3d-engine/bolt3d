# Emberwall: Siege of the Witch King

A small tower-defence game for Bolt3D, by Sviatoslav Kolesnyk, written in Blitz BASIC.

You are the fire mage on the tower above the castle gate. The Witch King's army comes across the field in ten
battles: goblins, rams, trolls, ladder crews and bomb carriers, and at the end the Witch King himself. You aim and
cast every spell yourself; archers, pikemen and catapults hired for the wall fight beside you. Between battles you
spend gold on the wall, the gate and your defenders, and skill points on your spells. The castle is lost when the wall
or the gate falls.

Every enemy is a physics body (Bolt's `EntityBody`): a boulder rolls on after it lands and bowls goblins over,
explosions and gusts throw them about, a body flying fast knocks down whoever it hits, ladders lean on the wall and
fall when they are struck, and the wall's battlements break off and tumble into the field as it is hurt.

## Running it

From the repository root:

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/emberwall/main.bb --release
```

`--release` runs faster; the game also runs without it. Progress is saved in `samples/blitz/games/emberwall/save.dat`
after every battle and before each one, and the settings are Bolt's preferences, in `samples/blitz/games/emberwall/.prefs`
(both are created when needed and are not part of the repository). Delete `save.dat` to start the campaign from
nothing.

## Controls

| Input | Action |
|---|---|
| Left click | Cast the chosen spell where you point |
| Right click | Hurl a boulder (once learned) |
| 1 to 4, mouse wheel, Q, E, Tab | Choose a spell |
| Esc or P | Pause (resume, settings, restart the level, quit to the menu) |
| Enter | Press the chosen button: the shop opens on "To the walls!", each menu on its first choice |

The menus and the shop are Bolt's GUI (`Gui...` commands): the mouse works, and so do the keys, Up and Down or Tab to
move between the buttons, Enter or Space to press, Esc to go back. Each menu opens with its first button chosen, so
Enter alone takes it; a question ("Start a new game?") opens on No. Their look, dark wood and brass like the game's own
panels, is the theme file `theme.txt`. Settings: music and sound volume, swapped mouse buttons, screen shake, damage
numbers, health bars, and the window size (1280 x 720, 1600 x 900 or 1920 x 1080, used from the next start).
Alt+Enter (Option+Return on a Mac) switches to the full screen and back.

## What is in it

**Spells** (learned and empowered with skill points, one per mage level; four ranks each):

| Spell | Mana | What it does |
|---|---|---|
| Fireball | 10 | An arcing ball of fire that bursts where it lands: damage, a small push, and burning |
| Boulder | 22 | A real physics stone thrown from the tower: it lands, bounces and rolls on, crushing and knocking over what it hits, ladders too (mage level 2) |
| Gale | 30 | A gust that blows light enemies back from the wall, knocks ladders down and throws climbers off the walkway (mage level 3) |
| Meteor | 55 | A star falls after a warning ring: a huge burst that scatters whole regiments and sets them burning (mage level 5, 2 points) |
| Mana Well | - | Not a spell: each rank gives more mana and faster refilling |

**Defenders** (six places on the wall, hired and trained with gold, three ranks):

| Defender | Hire | What it does |
|---|---|---|
| Archer | 60 | Shoots the nearest enemy, climbers first |
| Pikeman | 80 | Pushes ladders off the wall (the climber falls), fights climbers on the walkway, drops stones on those hacking at the wall |
| Catapult | 160 | Throws a physics stone into the thickest crowd: it bursts on landing and rolls on |

**The castle:** repair the wall and the gate (one gold mends three points), build the wall higher (+250) and bind the
gate with iron (+200), four times each.

**Enemies:**

| Enemy | First seen | |
|---|---|---|
| Goblin | 1 | Quick and weak; hacks at the wall |
| Battering Ram | 2 | Very heavy, slow, batters the gate; resists fire |
| Troll | 3 | Heavy, hard to knock down, hits the wall hard |
| Ladder Crew | 4 | Carries a ladder, leans it on the wall and climbs; on the walkway it hurts the wall until it is killed |
| Bomb Carrier | 5 | Runs at the wall with a powder keg; killed early, the keg blows up among its friends |
| Goblin Warrior | 6 | An armoured goblin, slower to burn |
| The Witch King | 10 | The boss: floats over the field, hurls green fire at the wall (and curses defenders), raises goblins, warriors and trolls, and at half and a quarter of his life shields himself and hurls his own army at the wall |

**The levels:** 1 goblins; 2 adds rams; 3 trolls; 4 ladders; 5 bomb carriers; 6 goblin warriors; 7 a great host at
dusk; 8 troll packs by night; 9 everything; 10 the Witch King. Each level's enemies are a little tougher and more
numerous than the last, and the light changes from morning to night and a storm.

**Screens:** the Bolt3D logo, the author, loading, the title, the main menu (Continue, New Game, Settings, Credits,
Quit), the shop between battles (Defenders, Castle, Spells), the pause menu, victory and defeat, and an ending with the
credits after level 10.

## Switches for testing

Words after `--` (none are needed to play):

| Words | What they do |
|---|---|
| `cheats` | In battle: F2 gives 500 gold, F3 a mage level, F4 god mode (the wall takes no damage), F5 wins the level. F1 is Bolt's tweaks panel |
| `level N` | Skips the intro and menus and starts level N with what a player would have by then |
| `ai` | The mage casts by himself (with `level N`, the game ends after the level and prints the result) |
| `nodef` | No defenders on the wall |
| `autotest` | Plays the whole game by itself, fast, in god mode: menus, settings, credits, all ten levels, the ending; then ends. It writes `save.dat` as a normal game does |
| `balance` | Like `autotest`, but the wall can fall: prints how much of the wall and gate is left after each level |
| `quick` | With `autotest`: after level 1, straight on to level 10 (the boss) and the ending |
| `seed N` | Fixed random numbers: two runs with the same seed play the same battles (for comparing two runs of the same build; an exported app can end a battle differently from `bolt run`, because the enemies are 3D physics bodies) |
| `shots` | Saves pictures of the screens into `shots/` (BMP) as it plays |

For example `dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/emberwall/main.bb --release -- level 10 cheats`.

**Tuning.** The numbers a designer would change are tweaks (`Tweak`, `TweakInt`): the mage's mana and its refilling
(`mage/...`), each spell's cost (`spell/...`), the enemies' speed (`enemy/speed`), how many more and how much tougher
each level's enemies are (`level/more-enemies`, `level/tougher-enemies`), the king's reward (`level/reward...`) and
the gravity (`world/gravity`). `bolt check main.bb --tweaks` lists them; `bolt run main.bb --tweak enemy/speed=1.3`
tries a value for one run, and a `tweaks.cfg` beside the program keeps it; F1 opens the tweaks panel. Runs of
`bolt run main.bb --fixed-time --tweak ... -- balance seed 7` with different values compare exactly.
The smoke test `EmberwallTests` in `tests/Bolt.Blitz.SmokeTests` runs `autotest quick` on a copy of this folder
(on macOS: `dotnet run --project tools/SmokeRunner -- Bolt.Blitz.SmokeTests Emberwall`).

## Files

- `main.bb`: the start, the main loop, the test switches.
- `src/core.bb`: settings (Bolt's preferences), sound and music, fonts, the GUI's look and buttons, panels and the
  other drawing helpers.
- `theme.txt`: the look of the menus (Bolt's GUI theme file).
- `src/progress.bb`: the campaign's state, prices, the save file, the levels' texts.
- `src/models.bb`: every figure, built from Blitz3D's primitives; textures painted when there is no file.
- `src/world.bb`: the field, the wall, the towers, the town, the light of each level.
- `src/battle.bb`: enemies, ladders, spells, stones, defenders, the Witch King, particles and the battle's display.
- `src/screens.bb`: the intro, menus, settings, credits, shop, pause, victory, defeat and ending. The menus are Bolt's
  GUI; the shop's cards are drawn by the game and their buttons are the GUI's, laid over them.
- `media/`: music, sounds, the title font and textures from OpenGameArt.org, credited in
  [`CREDITS.md`](CREDITS.md) (and shown in the game's credits, from `credits.txt`).

The models are made in the program from cubes, spheres, cylinders and cones; the particle glows, the puffs of smoke
and the scorch marks are painted by the program too. The body text and the menus use an installed system font
(Georgia).

## Licences

The code is part of the Bolt3D repository (Apache 2.0). The media keep their own licences: CC0, CC-BY 3.0 and 4.0,
and one sound under CC-BY-SA 3.0 (`media/bow-and-arrow/arrow.ogg`), all listed in [`CREDITS.md`](CREDITS.md).
