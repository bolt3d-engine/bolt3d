# Bolt3D

**Run Blitz3D programs on today's computers, and write new ones.** Bolt3D is a free, open-source Blitz BASIC compiler, a
modern 2D and 3D engine, and an editor, built on .NET 10.

**Website and online help: [bolt3d-engine.github.io/bolt3d](https://bolt3d-engine.github.io/bolt3d/)**

![A tour of a tropical island, rendered by a Blitz BASIC program in Bolt3D](docs/images/island.webp)

*The [island demo](samples/blitz/island/main.bb): one Blitz BASIC program.*

- **Your old `.bb` files run.** 534 of Blitz3D's 536 commands are in. All 25 basic tutorials and all 21 of the 3D samples
  that come with Blitz3D run unchanged.
- **Checked against the real thing.** The same test programs run on Blitz3D 1.98 and on Bolt, and what they print and the
  2D pixels they draw are compared.
- **175 new commands.** 3D and 2D physics, a GUI for menus and HUDs, shadows, water and mirrors, glow, depth of field, normal maps, your own GLSL
  effects, and more.
- **An editor with everything in it.** Completion, errors as you type, examples that open with a click, and a help page
  for every command.

## Install it

One line gets everything that is needed, builds Bolt3D and installs it for you, without administrator rights.

macOS and Linux, in a terminal:

```
curl -fsSL https://raw.githubusercontent.com/bolt3d-engine/bolt3d/main/install.sh | bash
```

Windows, in PowerShell:

```
irm https://raw.githubusercontent.com/bolt3d-engine/bolt3d/main/install.ps1 | iex
```

Then open **Bolt3D** from Spotlight, the Start menu or your applications menu. Run the same line again to update. If you
would rather read the script first, or want the options or the way to uninstall: [`docs/install.md`](docs/install.md).

## Try it from source

You need git and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
git clone https://github.com/bolt3d-engine/bolt3d.git
cd bolt3d
dotnet run --project tools/Bolt.Ide
```

That opens the editor. Double-click anything under **Examples** and press **F5**.

To run a program without the editor:

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/island/main.bb
```

Put the path of your own `.bb` file there to run it. [`docs/bolt-cli.md`](docs/bolt-cli.md) has the tool's options,
including unattended runs (`--headless`, `--frames`, `--fixed-time`, PNG screenshots, scripted input, `--json`) for
tests and for AI coding agents, and `bolt help <Command>`.

To start a game of your own, `bolt new game mygame` makes one with a main menu, settings, credits and a test mode,
in the same layout as the games below.

## A first program

A spinning cube with a shadow. `LightShadows` is one of Bolt's own commands; the rest is plain Blitz3D.

```blitzbasic
Graphics3D 800,600,0,2
SetBuffer BackBuffer()

camera = CreateCamera()
PositionEntity camera,0,3,-6
RotateEntity camera,20,0,0

light = CreateLight()
RotateEntity light,50,30,0
LightShadows light,1

ground = CreateCube()
ScaleEntity ground,6,0.1,6
PositionEntity ground,0,-1.5,0

cube = CreateCube()
EntityColor cube,255,140,0

While Not KeyHit(1)          ; until Esc
	TurnEntity cube,0.5,1,0
	UpdateWorld
	RenderWorld
	Flip
Wend
End
```

## Menus, settings and tuning

Bolt's own commands cover the parts of a game around the gameplay:

- **Menus and HUDs.** The `Gui…` commands draw a title menu, an options screen, a pause menu or a HUD over the game,
  every frame between `GuiBegin` and `GuiEnd`. The mouse, the keys and a gamepad all work, and a `theme.txt` sets the
  look. The guide is [`docs/help/guides/menus-and-settings.md`](docs/help/guides/menus-and-settings.md); the example is
  [`samples/blitz/gui`](samples/blitz/gui/main.bb).
- **Preferences.** `SetPref "volume", 0.8` saves a setting, and `Pref$`, `PrefInt` and `PrefFloat` read it back, also in
  the next run. No file code is needed.
- **Tweaks.** A number read with `Tweak("player/jump", 7.5, 2, 15)` can be changed without editing the program: with
  `bolt run --tweak player/jump=9` for one run, in a `tweaks.cfg` beside the program for good, or with a slider in the
  panel that **F1** opens in a running program. The recipe is
  [`docs/help/cookbook/tuning.md`](docs/help/cookbook/tuning.md); the example is
  [`samples/blitz/tweaks`](samples/blitz/tweaks/main.bb).
- **Physics.** 3D bodies and joints (`EntityBody`, `CreateHingeJoint`…) and 2D bodies in pixels (`CreateBody`,
  `UpdateBodies`…). A program plays physics the same way on every run of the same build on the same computer (with
  `--fixed-time` and the same input). Another build, another processor or another system can differ, so do not build
  multiplayer that simulates from the inputs alone. The rules are in
  [`docs/blitz-differences.md`](docs/blitz-differences.md).

## The editor

![The Bolt3D editor: examples on the left, a program in the middle, help on the right](docs/images/ide.png)

Press F5 to run and F1 for help on the word at the cursor. The help, eight tutorials and the examples are built in and work
offline. The guide is [`docs/ide.md`](docs/ide.md).

## Games made with it

Each one is a complete Blitz BASIC program with its source here, and each opens from the editor under **Games**.

| | |
|---|---|
| ![Nimbus Roll](docs/images/nimbus-roll.jpg) | ![Emberwall](docs/images/emberwall.jpg) |
| **[Nimbus Roll](samples/blitz/games/nimbus-roll/README.md)**: roll a ball through ten labyrinths above the clouds | **[Emberwall](samples/blitz/games/emberwall/README.md)**: a fire mage defends the wall in ten battles |
| ![TENSILE](docs/images/tensile.jpg) | ![Cargo Hill](docs/images/cargo-hill.jpg) |
| **[TENSILE](samples/blitz/games/tensile/README.md)**: first-person physics puzzles with a tether | **[Cargo Hill](samples/blitz/games/cargo-hill/README.md)**: deliver fragile cargo over 2D hills |
| ![Dustline](docs/images/feature-dustline.jpg) | ![Fuse Alley](docs/images/fuse-alley.jpg) |
| **[Dustline](samples/blitz/games/dustline/README.md)**: build and supply a colony on a random planet | **[Fuse Alley](samples/blitz/games/fuse-alley/README.md)**: a bomb maze for 2 to 4 players over the local network |

Fuse Alley is the demo of multiplayer: Blitz's net game commands, played between a Mac, a Windows PC and a Linux PC.
All six use Bolt's own commands for their menus (`Gui…`) and their settings (`SetPref`), and the first five their tuning (`Tweak`) too, so they are the place to see those in a whole game.

To give a game to players who do not have Bolt, `bolt export game/main.bb` makes an app of it for the
system it runs on: a Mac app on macOS, a folder with an `.exe` on Windows, and a folder with the program and a
`.desktop` file on Linux. The app is native by default; `--dotnet-inside` makes one with .NET inside. In the editor it
is File > Export…. See
[`docs/bolt-cli.md`](docs/bolt-cli.md) and the guide [`docs/help/guides/export.md`](docs/help/guides/export.md).

For one idea at a time, see the short programs in [`samples/blitz`](samples/blitz): `lake` (water), `shadows`,
`mirror`, `effects`, `physics3d`, `physics2d` and more. Each is a folder with its `main.bb` and the media it loads.

## Will my program run?

Very likely, if it doesn't call a DLL. To find out without running it:

```
dotnet run --project tools/Bolt.Cli -- check path/to/game.bb
```

That reports errors and lists any command Bolt doesn't have.

**What doesn't work:**

- `CallDLL`, and `RuntimeStats`. A program that uses them compiles, and stops with a clear message at the first call.
- Tracker music (MOD, XM, S3M, IT), MIDI and CD audio: silent.
- Multiplayer with real Blitz3D: the net game commands only connect Bolt programs to each other.

Models load from `.x`, `.3ds`, `.b3d`, `.md2`, Quake 3 `.bsp` and, new in Bolt, `.obj` and glTF. Sound is WAV, MP3 and
OGG. Every known difference is in [`docs/blitz-differences.md`](docs/blitz-differences.md).

**Where it runs:**

| System | State |
|---|---|
| Windows | Where Bolt is developed, and compared with real Blitz3D |
| macOS (Apple silicon) | Works; the test suite passes |
| Linux (x64) | Early. The language, 2D and 3D basics and exported apps were tested on Fedora; the editor, networking and the newer graphics commands have not been tried yet |

If a program that works in Blitz3D doesn't work here, please [open an issue](https://github.com/bolt3d-engine/bolt3d/issues)
with the smallest `.bb` file that shows it.

## Writing programs with an AI coding agent

[`AGENTS.md`](AGENTS.md) is a guide for agents that write Bolt programs: the loop of `bolt check` and `bolt run`, the
exit codes, and the facts that cost time when they are wrong. [`skills/bolt3d/SKILL.md`](skills/bolt3d/SKILL.md) puts
the same loop in a skill that agents load by themselves, and `bolt new game` copies it into each new game.

An agent cannot watch the window, so `bolt run` can run a program unattended and leave what it can read: `--headless`
(no window on the screen), `--frames N`, `--fixed-time` (runs that repeat exactly), `--shot` (PNG screenshots),
`--input` (keys, mouse and typing from a script), `--dump-scene` (every entity at one frame), `--timeout` and `--json`.

## Using the engine from C#

You don't need Blitz BASIC to use Bolt, the engine underneath:

```csharp
using Bolt;

using var window = new Window(1280, 720, "Hello");

while (window.IsOpen)
{
    if (window.Keyboard.WasPressed(Key.Escape)) window.Close();

    using var frame = window.BeginFrame(new Color(100, 149, 237));   // cornflower blue
}
```

The engine can be packed as NuGet packages ([`docs/nuget.md`](docs/nuget.md)); until they are on nuget.org,
reference `src/Bolt` from your project. [`docs/engine.md`](docs/engine.md) is the
reference, and `samples/` has small programs such as `Shapes` and `World3D`.

## Documentation

| | |
|---|---|
| [`docs/help`](docs/help/index.md) | The language, the tutorials, the guides, recipes and a page for every command (the editor's help) |
| [`docs/blitz-differences.md`](docs/blitz-differences.md) | What differs from Blitz3D, and the full rules of Bolt's own commands |
| [`docs/install.md`](docs/install.md) | Installing, updating and uninstalling |
| [`docs/ide.md`](docs/ide.md), [`docs/bolt-cli.md`](docs/bolt-cli.md) | The editor and the command-line tool |
| [`docs/engine.md`](docs/engine.md) | The engine from C# |
| [`docs/nuget.md`](docs/nuget.md) | The NuGet packages: building, versions and publishing |
| [`docs/testing.md`](docs/testing.md) | Building, testing, and comparing with real Blitz3D |
| [`AGENTS.md`](AGENTS.md), [`skills/bolt3d`](skills/bolt3d/SKILL.md) | A guide and a skill for AI coding agents that write Bolt programs |

## How it is made

Bolt3D is made by Sviatoslav Kolesnyk together with Claude, Anthropic's AI model, which wrote much of the code. That is
why so much here is checked by tests and against real Blitz3D. What was built and measured is in
[`docs/reports`](docs/reports).

## Thanks

To Mark Sibly and Blitz Research, who made Blitz3D and then opened its source, parts of which Bolt3D ports to C#. Bolt3D
is an independent project, not connected with Blitz Research.

## Licence

Bolt3D is under the Apache License 2.0: see [`LICENSE`](LICENSE) and [`NOTICE`](NOTICE). The software it is built on keeps
its own licences, listed in [`docs/third-party.md`](docs/third-party.md).

The media in the samples and games, also seen in the pictures above, belongs to its authors and is **not** under the
Apache licence. Each work has a folder with its `LICENSE.txt` and `AUTHOR.txt`, and `CREDITS.md` lists them;
[`samples/blitz/MEDIA-LICENCE.md`](samples/blitz/MEDIA-LICENCE.md) explains. The Quake 3 level in `samples/blitz/level/media/oa_dm1` is
under the GPL, version 2 or later.
