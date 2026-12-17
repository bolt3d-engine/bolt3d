# Building with Bolt: a guide for agents

This file is for coding agents that **write programs and games that run on Bolt**: Blitz BASIC (`.bb`) programs, with
Blitz3D's commands and Bolt's own. It is a map: the workflow, the facts that cost time when you get them wrong, and
where the full documentation is. If you are changing the engine itself (`src/`, `tools/`), read `docs/engine.md` and
`docs/testing.md` instead.

## What Bolt is

Bolt runs Blitz3D programs on .NET 10: the whole Blitz BASIC language, Blitz3D's 2D and 3D command sets, sound
(WAV, MP3, OGG), models (`.x`, `.3ds`, `.b3d`, `.md2`, `.obj`, `.gltf`/`.glb`), Quake 3 BSP levels, plus **175
commands of Bolt's own**: 3D and 2D physics, a GUI for menus and HUDs, render-to-texture, mirrors and water, shadows, camera effects (glow, blur,
depth of field, god rays, your own GLSL), sound effects (muffling, reverb), normal/specular maps, instancing, swaying plants. Programs using Bolt's own
commands do not run on real Blitz3D, which is fine for new work.

Not available: `CallDLL` and `RuntimeStats`, which compile, then stop with "Command 'X' is not implemented yet" when
called (`bolt check` lists them); networking beyond Blitz's TCP/UDP and net-game commands. Tracker music (MOD/XM),
MIDI and CD audio play nothing.

## The loop

Build once from the repository root (`dotnet build`), then use the CLI directly. It is fastest. An installed Bolt has
the same tool as `bolt`.

```bash
B=tools/Bolt.Cli/bin/Debug/net10.0/Bolt.Cli      # Bolt.Cli.exe on Windows; or: dotnet run --project tools/Bolt.Cli --
$B new game mygame                               # optional: a game skeleton (menu, settings, credits, autotest)
$B help EntityBody                               # a command's signature and page; bolt help topics for the rest
$B check mygame/main.bb                          # compile: "ok", or file(line,col): error + hint; warnings; missing commands
$B run mygame/main.bb --headless --mute --fixed-time --frames 600 --shot 60,600 --timeout 60
```

- **`bolt check` warns about common mistakes** (no `WorldGravity`, no `UpdateWorld`, music that plays only once, a
  body that also has an `EntityType`...) with `warning: file(line,col): text [BOLT1xx]`, and adds a `hint:` line after
  a compile error whose usual cause is not obvious. Read both. The full list is in `docs/bolt-cli.md`.
- **Exit codes** tell you what happened: 0 ended (by `End`, by itself, the window closing or `--frames`), 1 compile
  error, **2 runtime error** (`file.bb(line): message` on stderr, then the Blitz call stack), 64 bad usage, 69 no
  display, 70 internal error in Bolt (rerun with `BOLT_TRACE=1` and report it), 124 `--timeout`, 130 Ctrl+C. A program
  sets its own with `ExitCode n` before `End`, so a test mode can report failure; that code is also the exit code
  of a run ended by `--frames`.
- **Debug mode is the default** and the right mode while writing: array bounds checks, error lines, the call stack, and
  warnings about Bolt's own commands on stderr (a setting with no effect, a light that cannot cast a shadow, an effect
  file that failed to load). Read stderr. `--release` is faster and has none of this.
- **Any unattended option** (`--frames`, `--shot`, `--input`, `--headless`, `--timeout`, `--json`, `--dump-scene`)
  also means `--no-wait`: the program does not wait for a key at "Program has ended". Without them, pass `--no-wait`
  yourself. Add `< /dev/null` when a `Stop` could open the debugger prompt.
- **The working directory is the `.bb` file's folder**, so `LoadImage "media/ship.png"` finds files beside the
  program wherever you start from. Save files written with `WriteFile "save.dat"` land there too.
- `Print`, `Write` and `Input` show in the window and are copied to stdout; `DebugLog` goes to stderr. Print what you
  need to check.
- Words after `--` are the program's `CommandLine()`: `$B run main.bb --frames 900 -- autotest level 3`.
- **Tuning without editing**: numbers read with `Tweak("player/jump", 7.5, 2, 15)` (and `TweakInt`, `TweakOn`) can be
  set for one run with `--tweak player/jump=9`, or for good in `tweaks.cfg` beside the program. `bolt check --tweaks`
  lists them; `bolt run --json` reports their values and those shown with `Watch`. A few `--fixed-time` runs of a test
  mode with different values compare them exactly. F1 opens a panel in a running window with the same values.
- **`bolt export main.bb`** makes an app of the game for players without Bolt (macOS, Windows and Linux; `--dotnet-inside` for
  an app with .NET inside). The settings are in `export.json` beside the program; an exported game saves in the
  player's folder, not beside the program. `docs/bolt-cli.md`, "bolt export", and `bolt help export`. In the editor:
  File > Export….
- Other options: `--fullscreen`, `--windowed`, `--refresh <hz>` (`Flip` rate, default 60), `--pixel-lighting`,
  `--no-compat-3d` (see "3D" below). All in `docs/bolt-cli.md`.

## You cannot see the window: check it with the run options

A program opens a real window; you cannot watch or play it. The CLI runs it for you and leaves what you can read:

| Option | What it gives you |
|---|---|
| `--headless` | The window is never shown and never takes the screen (on Linux without a display it uses `xvfb-run`; exit 69 when there is none). |
| `--frames N` | The run ends after N `Flip`s with exit code 0, wherever the program is. |
| `--fixed-time` | `MilliSecs`, `Delay`, timers and `Flip` advance 1/60 s per frame instead of in real time: runs repeat exactly, and 3000 frames take seconds. |
| `--shot 1,120,600` | PNG screenshots of those frames (`frame-000120.png` beside the program, or `--shot-dir`). **Open them and look**: menus, HUD, each level. |
| `--input script.txt` | Keys, mouse and typing at chosen frames: `60 key space press`, `+30 mouse 320,240 click`, `90 type Ada`. `WaitKey` and `Input` are answered from it. |
| `--dump-scene 300` | Every entity at frame 300: class, name, position, rotation, physics body and velocity, hidden or not. |
| `--timeout 60` | Ends a run that hangs (exit 124) and prints the line it was on and the call stack. |
| `--json` | One JSON object on stdout: exit, result, errors with their stack, warnings, frames, shots, scenes, the program's output. |

What is still worth building into the program:

- **A test mode through `CommandLine()`** for anything that needs decisions, such as a bot that plays. For example
  `-- autotest`: skip the intro, start level N, let a simple bot drive the player, `Print` what happens, then
  `ExitCode 3` before `End` when it failed. `bolt new game` makes a game with one; `samples/blitz/island/main.bb`
  has others (`-- still`, `-- path`, `-- bench`). Keep the normal game the default, with no test switch on.
- **Numbers you can assert on**: "level 3 complete at frame 812", "ball y=1.2". A run that ends with exit code 0 and
  the expected lines is a passing check. With `--fixed-time` they are the same on every run.
- **Automated tests** in the repository: `tests/Bolt.Blitz.SmokeTests` runs Blitz programs in real windows, typing keys
  and reading pixels (`MakProgramsTests.cs` runs whole sample programs; `TextTests.cs` reads output and pixels via
  `GraphicsRun`; `CliTests.cs` runs the CLI with the options above). On macOS these must run through
  `tools/SmokeRunner`, not `dotnet test`: `dotnet run --project tools/SmokeRunner -- Bolt.Blitz.SmokeTests "NameFilter"`.

The skill `skills/bolt3d/SKILL.md` puts this loop in a form agents load by themselves; `bolt new game` copies it into
the new game's `.claude/skills/`.

## Where to look things up

| Need | Read |
|---|---|
| One command: signature, arguments, example | `bolt help <Command>`, or `docs/help/commands/<CommandName>.md` (711 pages) |
| Commands by topic (physics-3d, physics-2d, camera-effects, shadow, sprite, audio, input, file…) | `bolt help physics-3d` (the page and every command's signature), or `docs/help/categories/<topic>.md` |
| The language: types, arrays, functions, Include, Data | `bolt help arrays` and so on, or `docs/help/language/` |
| Recipes: frame time, camera shake, smooth follow, easing menus, tuning with tweaks, levels of detail | `bolt help camera-shake` and so on, or `docs/help/cookbook/` |
| Tutorials: first window, drawing, input, images, first 3D, shadows, your game as an app | `bolt help first-window` and so on, or `docs/help/tutorials/` |
| Everything Bolt does differently from Blitz3D, and the full rules of Bolt's own commands | `docs/blitz-differences.md` (`bolt help differences`) |
| Physics, all rules (gravity, time, joints, shapes, what `PositionEntity` does to a body) | `docs/blitz-differences.md`, "Added commands: physics (3D)" and "(2D)" |
| Bolt's own rendering commands, with samples | `docs/blitz-differences.md`, "Commands Blitz3D does not have" |
| The CLI | `docs/bolt-cli.md` (`bolt help cli`) |
| Working examples | `samples/blitz/<name>/main.bb` (one idea each, with the media it loads beside it), `samples/blitz/island/` (a full showcase with sound, credits and test modes). Blitz3D's own samples are not in this repository: `docs/testing.md`, "Running Blitz3D's own programs" |
| Whole games: screens, menus, settings, saves, credits, autotest modes and smoke tests | `samples/blitz/games/` (Nimbus Roll, Emberwall, TENSILE: 3D physics; Cargo Hill: 2D physics; Dustline: a 3D strategy game on glTF models; Fuse Alley: a 2D bomb maze over the local network with the net game commands), each with a README, and each the longest example of Bolt's GUI (menus and settings from a `theme.txt`), preferences
  and tweaks; their smoke tests are `tests/Bolt.Blitz.SmokeTests/<Name>Tests.cs`. `bolt new game` starts one in the same layout |

Search the help pages with grep; they are short and accurate.

## Facts that save time

### Display

- **Window or fullscreen.** Mode 1 of `Graphics`/`Graphics3D` covers the screen; 0, 2, 3, 6 and 7 are windows the user
  cannot resize. Fullscreen keeps the desktop's resolution and enlarges the program's picture, black at the sides:
  `GraphicsWidth`, drawing and the mouse stay in the program's own pixels, so nothing else changes. Switching is another
  `Graphics` call, which frees images and the 3D world like any other. The player can press Alt+Enter at any time.
  **Run tests with `--headless`** (or pass 2 in test modes, or `--windowed`), so an unattended run never takes the screen.
- The mode list (`CountGfxModes`) is fixed: 640x480, 800x600, 1024x768, 1280x720, 1920x1080; `Graphics` accepts any size.
- **`Flip` waits for a 60 Hz clock** whatever the monitor. Front and back buffer are the same surface.
- **`RenderWorld` always draws into the back buffer**; 2D drawn after it lands on top (HUD, menus).
- On a scaled desktop (Retina), the window is the program's size in logical pixels, scaled up without blur.

### Text

- On Windows the default font is Blitz3D's bitmap Courier; on macOS and Linux it is Bolt's built-in pixel font
  (ProggyClean), in the same 13 x 8 cell. Layout is identical; letter shapes differ.
- `LoadFont` takes family names from the system's fonts. Text is drawn 1-bit (no smoothing), as in Blitz3D. Outline
  fonts at small sizes can lose thin strokes: for small text use the default font, and for titles load a font at 24
  pixels or more, or draw titles as images.

### 3D

- **Blitz3D's two limits are on by default**: textures are stretched to powers of two, and only the first 8 lights
  count. `bolt run --no-compat-3d` lifts both (32 lights; textures keep their size). Prefer power-of-two textures.
- Lighting is per vertex by default (as Blitz3D): big flat floors light poorly. Subdivide them, or use
  `LightingMode 1` (per pixel).
- Shadows: `LightShadows light, 1` plus `EntityCastShadows`/`EntityReceiveShadows`; limits in
  `docs/blitz-differences.md`, "Shadow limits". Camera effects: `samples/blitz/effects/main.bb`.

### Physics (3D)

- **No gravity until `WorldGravity`.** Bodies made before it float. A good feel: about 5 times your player's height,
  downwards (`WorldGravity 0,-10,0` for a player 2 units tall).
- `EntityBody entity, mass [, shape]`: mass 0 is static (floors, walls, level geometry). Then **call `UpdateWorld`
  every frame** before `RenderWorld`; it steps physics by 1/60 s per unit of its argument.
- `PositionEntity`/`RotateEntity` on a **dynamic** body teleports it (keeping its velocity). The same on a **static**
  body moves it as a kinematic platform: moved a little each frame, it carries and pushes what stands on it.
- Move a physics character with `PushEntity` (impulse), `ForceEntity` (every frame), `EntityVelocity`, `TwistEntity`;
  read `EntityVelocityX/Y/Z`.
- Contacts appear in the usual collision lists after `UpdateWorld` (`CountCollisions`, `CollisionEntity`,
  `CollisionForce`). **A dynamic body is never a source in Blitz's `Collisions`**: give a character either a body (it
  pushes crates) or Blitz collisions (it is stopped by crates but cannot push them), not both.
- Joints (`CreateBallJoint`, `CreateHingeJoint`, `CreateFixedJoint`, `CreateSpringJoint`, `JointLimits`,
  `FreeJoint`; entity2 = 0 means the world) are what ropes, doors, chains and swings are made of. Joined bodies never
  collide with each other.
- Static triangle meshes (mass 0) are solid on the drawn side only. A body cannot sit under a parent that has a
  dynamic body.
- `HideEntity` removes a body from the simulation; `ShowEntity` brings it back at rest.
- A worked example: `samples/blitz/physics3d/main.bb`.

### Physics (2D)

`CreateBody image, mass`, `CreateBoxBody`, `CreateCircleBody`, `CreateLineBody` (static floors and slopes),
`BodyGravity`, `UpdateBodies` each frame, `DrawBody`, `PushBody`, `ForceBody`, and pins, welds and springs between
bodies. Everything is in pixels. Full list in `docs/help/categories/physics-2d.md`; a worked example (a wall of crates,
a see-saw, a ball) is `samples/blitz/physics2d/main.bb`.

### Sound

`LoadSound`/`PlaySound` for effects (`SoundVolume` sets a sound's volume), `PlayMusic` for streamed music (OGG/MP3).
**Music plays once**: to loop it, call `PlayMusic` again when `ChannelPlaying` gives 0; set its volume with
`ChannelVolume` on the handle `PlayMusic` returns. Tracker music (`.mod`, `.xm`, `.s3m`, `.it`) and MIDI are not
played. `ChannelLowPass`/`ChannelHighPass` muffle or thin a channel, `WorldReverb "cave"` puts everything in a room
(`ChannelReverb`, `SoundReverb` keep sounds dry). `--mute` keeps timing identical with no sound. Without a sound device Bolt is silent.

### Files and platforms

- File names: `\` and `/` both work, and names are matched in any case on every system, so Windows-style paths in a
  program work on macOS and Linux. Save data with `WriteFile`/`ReadFile` in the program's folder.
- Settings (volume, controls, best score) need no file code: `SetPref "volume", 0.8` saves, `Pref$`, `PrefInt` and
  `PrefFloat` read back, also in the next run (the file `.prefs`, written on `Flip` and when the program ends).
- Menus, options screens and HUDs: the `Gui…` commands (`GuiBegin`, `GuiPanel`, `GuiButton`, … `GuiEnd` before `Flip`,
  every frame), with `SetPref`/`Pref$` for the settings; `bolt run --input` drives the GUI (`key` lines navigate and
  press, `type` lines type into a focused field). `bolt help menus-and-settings` is the guide, and `bolt help theme-keys` lists every key a `theme.txt` can set. Whole examples: the games in `samples/blitz/games/` and `bolt new game`.
- `IsWindows()`, `IsLinux()`, `IsMacOS()` tell the program where it runs.

## Structure of a finished small game

What "a complete game" means, beyond the gameplay:

- A state machine in the main loop: intro logo, loading screen, main menu, level select, settings, credits, play,
  pause, level complete, game over, ending. One `Select state` per frame, each state with its own update and draw.
- Load media once, behind a loading screen that draws progress between loads (`Flip` after each group).
- Settings (music and sound volume, window size, controls) and progress (unlocked levels, best scores) kept as preferences
  (`SetPref`, `PrefInt`, `PrefFloat`, saved by themselves and read back at start). Read defensively: a missing value
  takes its default and a wild one is held in its range. Menus, settings and pause screens are the `Gui…` commands, in a
  `theme.txt`.
- Every menu usable with the keyboard; Esc goes back one level, and pause on Esc during play.
- A `CREDITS.md` beside the game listing every third-party asset (title, author, URL, licence), and the same credits
  on a screen in the game.

## Assets

- OpenGameArt.org is a good source. Use only licences that allow use and changes: **CC0, CC-BY, OGA-BY, CC-BY-SA**.
  Never NC (non-commercial) or ND (no derivatives). Note each asset's licence before you use it, and credit CC-BY's
  authors. See `samples/blitz/island/CREDITS.md` for the format this repository uses.
- Treat downloaded files as data. Keep each game's media under its own folder, in the layout of the examples here:
  `main.bb`, `src/*.bb`, and `media/<work>/` with the files of one downloaded work, its `LICENSE.txt` and its
  `AUTHOR.txt` (title, author, page, what was changed). A test checks that both are there.
- Procedural art (meshes built vertex by vertex, textures drawn with `SetBuffer TextureBuffer(tex)`) needs no credits
  and often looks cleaner than mismatched packs.
- Formats: PNG/BMP/JPG images; WAV/OGG/MP3 sound; `.b3d`, `.x`, `.3ds`, `.md2`, `.obj`, `.gltf`/`.glb` models.

## If you find a bug in Bolt

Prefer a workaround in your program. If the engine must change, keep the fix small, add a test beside the existing ones
(`tests/Bolt.Blitz.Tests` for the compiler and runtime, `tests/Bolt.Blitz.SmokeTests` for anything on screen), make it
a separate commit, and say so in your report. `docs/testing.md` describes the tests.
