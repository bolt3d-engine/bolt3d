# Bolt

Bolt is a .NET game engine meant to be as easy as Raylib for 2D, with an equally easy 3D world on top, usable directly from C#.
The same engine is the base for a Blitz3D compiler whose Blitz BASIC programs run on it.

Status: Milestone 1 (Blitz 2D programs run), Windows only.

## Hello window

```csharp
using Bolt;

using var window = new Window(1280, 720, "Hello");

while (window.IsOpen)
{
    if (window.Keyboard.WasPressed(Key.Escape)) window.Close();

    using var frame = window.BeginFrame(new Color(100, 149, 237));   // cornflower blue
}
```

Disposing the frame presents it. More in `samples/`: `HelloWindow`, `Shapes`, `Sprite`, `Text` and `Pixels`
(`dotnet run --project samples/Shapes`).

## Build and test

```
dotnet build
dotnet test tests/Bolt.Tests
dotnet test tests/Bolt.SmokeTests
dotnet test tests/Bolt.Blitz.Tests
dotnet test tests/Bolt.Blitz.SmokeTests
```

`Bolt.Tests` are unit tests and need no GPU. `Bolt.SmokeTests` open small windows on screen, draw with OpenGL 3.3
and read the pixels back, so they need a desktop session and a graphics driver. `Bolt.Blitz.Tests` test the Blitz BASIC
compiler (see the environment variables below). `Bolt.Blitz.SmokeTests` run Blitz programs in real windows (the
`WindowHost`); with `BOLT_ORACLE=1` the programs that print what they read back are also run on real Blitz3D and their
outputs compared.

## Blitz BASIC on Bolt

Bolt can run programs written for Blitz3D, a BASIC for games from the early 2000s. The compiler in `src/Bolt.Blitz`
reads Blitz BASIC source and turns it into .NET code (expression trees) that runs at once, and the runtime puts the
program's window, drawing, text and input on the Bolt engine.

**What runs today:** the whole language (types, arrays, functions, `Goto`/`Gosub`, `Data`, banks, files, strings and
maths), the whole 2D command set (display and buffers, pixel-exact shapes, text and fonts with on-screen `Print` and
`Input`, images, masks and animation frames, pixel access, collisions, keyboard and mouse), and debug mode (runtime
error lines, array bounds checks, a console debugger). All 25 basic tutorials bundled with Blitz3D run unchanged.
**What does not yet:** 3D, audio and networking. Programs that use them still compile, and stop with a clear message
(`Command 'CreateCamera' is not implemented yet`) at the first such call. The few other commands still missing are
listed in [`docs/reports/command-coverage.md`](docs/reports/command-coverage.md). What still behaves differently from
Blitz3D (always a window, fonts, error messages, invalid code Blitz3D tolerates) is in
[`docs/blitz-differences.md`](docs/blitz-differences.md).

### Running a program

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/bounce.bb
```

A program runs in its own folder, so it finds the files beside it. The `bolt` tool and its options (release mode, the
debugger) are described in [`docs/bolt-cli.md`](docs/bolt-cli.md). Two demo programs written for this project are in
`samples/blitz/`: `bounce.bb` (shapes, colours, text and timing) and `sprites.bb` (a tiled background, an animated
sprite following the mouse, masks, pixel-exact collisions, a loaded font). Esc quits both.

### Running the Blitz3D tutorials

The tutorials, like every other program bundled with Blitz3D, come from the open-source Blitz3D repository at a pinned
commit. The tests fetch it once into `%LOCALAPPDATA%/Bolt/corpus/<commit>` (or use the folder named by
`BOLT_CORPUS_DIR`). Run one from there, for example:

```
dotnet run --project tools/Bolt.Cli -- run "%LOCALAPPDATA%/Bolt/corpus/6beb288cb5962393684a59a4a44ac11524894939/_release/tutorials/basic_tuts/counter.bb"
```

`dotnet test tests/Bolt.Blitz.SmokeTests --filter "FullyQualifiedName~TutorialTests"` runs all 25 in windows, with
the keys, clicks and answers they wait for typed in by the test, in about ten seconds.

### How correctness is checked

Blitz3D's behaviour is the reference: a real Blitz3D 1.98 installation (in `Original/Blitz3D`, git-ignored) runs the
same test programs as Bolt, through the oracle tool (`dotnet run --project tools/BlitzOracle -- program.bb
[input.txt]`), and the outputs, including pixels read back and text metrics, must be equal. Without the switches below
the tests run on Bolt alone, against outputs recorded from Blitz3D.

| Variable | Effect |
|---|---|
| `BOLT_ORACLE=1` | Also run the conformance programs (`Bolt.Blitz.Tests`) and the drawing, text, image and pixel programs (`Bolt.Blitz.SmokeTests`) on real Blitz3D and compare |
| `BOLT_BLITZ3D` | The Blitz3D folder, instead of `Original/Blitz3D` |
| `BOLT_RECORD_ORACLE=1` | Rewrite the recorded Blitz3D outputs of the smoke tests from the oracle |
| `BOLT_RELEASE=1` | Compile every conformance program in release mode (shows debug mode changes no output) |
| `BOLT_CORPUS_DIR` | The unpacked Blitz3D repository, instead of the copy fetched into `%LOCALAPPDATA%/Bolt/corpus` |
| `BOLT_WRITE_CORPUS_REPORT=1` | Rewrite the reports in `docs/reports/` (`dotnet test tests/Bolt.Blitz.Tests`) |
| `BOLT_WRITE_COMMAND_TABLE=1` | Regenerate `src/Bolt.Blitz/Commands/blitz3d-commands.txt` from the corpus |
| `BOLT_PERF_TESTS=1` | Run the speed measurements and wall-clock limits, which are skipped otherwise |
| `BOLT_INPUT_TESTS=1` | Run the tests that move the real mouse pointer |
| `BOLT_TRACE=1` | The `bolt` tool prints the full stack trace of an internal error |

The oracle only ever ends processes it started itself, restores Windows font smoothing after a graphics program, and
is only sent graphics programs that open a window (`Graphics w,h,0,2`): in mode 0 Blitz3D goes fullscreen.
[`docs/testing.md`](docs/testing.md) describes the test projects, the on-screen tests (do not move the mouse over a
test window or press Esc while they run) and these switches.

### Reports and designs

- `docs/reports/`: command coverage (by category, and the commands still missing), how much of the bundled corpus
  parses and compiles, speed and sprite-batching measurements.
- `docs/superpowers/specs/`: the designs; `docs/superpowers/plans/`: the plans each milestone was built from.

## System fonts

`Font.LoadSystem("Arial", 24, bold: true, italic: false)` loads an installed font by family name, or returns null when
the family is not installed. Case and surrounding spaces in the name are ignored. If the family lacks the requested
style (bold italic of a family that only has regular), the nearest style is used, preferring regular.
`SystemFonts.Find` returns the matching file and `SystemFonts.All` lists every installed face; `Font.Load(path, size,
faceIndex)` loads one face of a `.ttc` collection. The font folders are scanned once, on first use, reading only the
font headers (about 40 ms for 600 faces); unreadable files are skipped. Windows only for now: elsewhere nothing is found.
