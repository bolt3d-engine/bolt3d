# Building with Bolt: a guide for agents

This file is for coding agents that **write programs and games that run on Bolt**: Blitz BASIC (`.bb`) programs, with
Blitz3D's commands and Bolt's own. It is a map: the workflow, the facts that cost time when you get them wrong, and
where the full documentation is. If you are changing the engine itself (`src/`, `tools/`), read `docs/engine.md` and
`docs/testing.md` instead.

## What Bolt is

Bolt runs Blitz3D programs on .NET 10: the whole Blitz BASIC language, Blitz3D's 2D and 3D command sets, sound
(WAV, MP3, OGG), models (`.x`, `.3ds`, `.b3d`, `.md2`, `.obj`, `.gltf`/`.glb`), Quake 3 BSP levels, plus **120
commands of Bolt's own**: 3D and 2D physics, render-to-texture, mirrors and water, shadows, camera effects (glow, blur,
depth of field, god rays, your own GLSL), sound effects (muffling, reverb), normal/specular maps, instancing, swaying plants. Programs using Bolt's own
commands do not run on real Blitz3D, which is fine for new work.

Not available: networking beyond Blitz's TCP/UDP and net-game commands, `CallDLL`, tracker music (MOD/XM), MIDI, CD
audio. Those compile, then stop with "Command 'X' is not implemented yet" when called (`bolt check` lists them).

## The loop

Build once from the repository root (`dotnet build`), then use the CLI directly. It is fastest:

```bash
B=tools/Bolt.Cli/bin/Debug/net10.0/Bolt.Cli      # Bolt.Cli.exe on Windows; or: dotnet run --project tools/Bolt.Cli --
$B check game/main.bb                            # compile only: "ok", or file(line,col): error; lists missing commands
$B run game/main.bb --no-wait --mute < /dev/null # run; close at the end; no sound; never block on the debugger
```

- **Exit codes** tell you what happened: 0 ended (by `End`, by itself or the window closing), 1 compile error,
  **2 runtime error** (`file.bb(line): message` on stderr, then the Blitz call stack), 64 bad usage, 70 internal
  error in Bolt (rerun with `BOLT_TRACE=1` and report it), 130 Ctrl+C.
- **Debug mode is the default** and the right mode while writing: array bounds checks, error lines, the call stack, and
  warnings about Bolt's own commands on stderr (a setting with no effect, a light that cannot cast a shadow, an effect
  file that failed to load). Read stderr. `--release` is faster and has none of this.
- **`--no-wait`**: otherwise a program that ends waits for a key at "Program has ended". **`< /dev/null`**: a `Stop`
  or Ctrl+C opens a debugger prompt that waits on stdin.
- **The working directory is the `.bb` file's folder**, so `LoadImage "media/ship.png"` finds files beside the
  program wherever you start from. Save files written with `WriteFile "save.dat"` land there too.
- `Print`, `Write` and `Input` show in the window and are copied to stdout; `DebugLog` goes to stderr. Print what you
  need to check.
- Words after `--` are the program's `CommandLine()`: `$B run main.bb --no-wait -- autotest level 3`.
- Other options: `--fullscreen`, `--windowed`, `--refresh <hz>` (`Flip` rate, default 60), `--pixel-lighting`,
  `--no-compat-3d` (see "3D" below). All in `docs/bolt-cli.md`.

## You cannot see the window: make the program verifiable

A program opens a real window; you cannot watch or play it. Build ways to check it into the program:

- **Screenshots.** `SaveBuffer BackBuffer(), "shot.bmp"` after `RenderWorld` and your 2D overlay, then open the image
  (convert BMP to PNG if your image reader needs it). Look at every screen you build: menus, HUD, each level.
- **Test modes through `CommandLine()`.** For example `-- autotest`: skip the intro, start level N, drive the player
  with scripted input or a simple bot for a fixed number of frames, `Print` positions, scores and state, save
  screenshots at chosen frames, then `End`. `samples/blitz/island/main.bb` does this (`-- still`, `-- path`,
  `-- bench`): read it. Keep the normal game the default, with no test switch on.
- **Fixed time in tests.** Drive game time from a frame counter (or step physics by a fixed amount each frame) in test
  mode, so runs repeat exactly; `MilliSecs()` makes them vary.
- **Print numbers you can assert on**: "level 3 complete at frame 812", "ball y=1.2". A run that ends with exit code
  0 and the expected lines is a passing check.
- **Automated tests** in the repository: `tests/Bolt.Blitz.SmokeTests` runs Blitz programs in real windows, typing keys
  and reading pixels (`MakProgramsTests.cs` runs whole sample programs; `TextTests.cs` reads output and pixels via
  `GraphicsRun`). On macOS these must run through `tools/SmokeRunner`, not `dotnet test`:
  `dotnet run --project tools/SmokeRunner -- Bolt.Blitz.SmokeTests "NameFilter"`.

## Where to look things up

| Need | Read |
|---|---|
| One command: signature, arguments, example | `docs/help/commands/<CommandName>.md` (651 pages) |
| Commands by topic (physics-3d, physics-2d, camera-effects, shadow, sprite, audio, input, file…) | `docs/help/categories/<topic>.md` |
| The language: types, arrays, functions, Include, Data | `docs/help/language/` |
| Tutorials: first window, drawing, input, images, first 3D, shadows | `docs/help/tutorials/` |
| Everything Bolt does differently from Blitz3D, and the full rules of Bolt's own commands | `docs/blitz-differences.md` |
| Physics, all rules (gravity, time, joints, shapes, what `PositionEntity` does to a body) | `docs/blitz-differences.md`, "Added commands: physics (3D)" and "(2D)" |
| Bolt's own rendering commands, with samples | `docs/blitz-differences.md`, "Commands Blitz3D does not have" |
| The CLI | `docs/bolt-cli.md` |
| Working examples | `samples/blitz/<name>/main.bb` (one idea each, with the media it loads beside it), `samples/blitz/island/` (a full showcase with sound, credits and test modes). Blitz3D's own samples are not in this repository: `docs/testing.md`, "Running Blitz3D's own programs" |
| Whole games: screens, menus, settings, saves, credits, autotest modes and smoke tests | `samples/blitz/games/` (Nimbus Roll, Emberwall, TENSILE: 3D physics; Cargo Hill: 2D physics; Dustline: a 3D strategy game on glTF models), each with a README; their smoke tests are `tests/Bolt.Blitz.SmokeTests/<Name>Tests.cs` |

Search the help pages with grep; they are short and accurate.

## Facts that save time

### Display

- **Window or fullscreen.** Mode 1 of `Graphics`/`Graphics3D` covers the screen; 0, 2, 3, 6 and 7 are windows the user
  cannot resize. Fullscreen keeps the desktop's resolution and enlarges the program's picture, black at the sides:
  `GraphicsWidth`, drawing and the mouse stay in the program's own pixels, so nothing else changes. Switching is another
  `Graphics` call, which frees images and the 3D world like any other. The player can press Alt+Enter at any time.
  **Pass 2 in test modes, or run with `--windowed`**, so an unattended run never takes the screen.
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
- `IsWindows()`, `IsLinux()`, `IsMacOS()` tell the program where it runs.

## Structure of a finished small game

What "a complete game" means, beyond the gameplay:

- A state machine in the main loop: intro logo, loading screen, main menu, level select, settings, credits, play,
  pause, level complete, game over, ending. One `Select state` per frame, each state with its own update and draw.
- Load media once, behind a loading screen that draws progress between loads (`Flip` after each group).
- Settings (music and sound volume, window size, controls) and progress (unlocked levels, best scores) saved to a file
  and loaded at start. Read defensively: a missing or old file must not crash the game.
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
