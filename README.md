# Bolt

Bolt is a .NET game engine meant to be as easy as Raylib for 2D, with an equally easy 3D world on top, usable directly from C#.
The same engine is the base for a Blitz3D compiler whose Blitz BASIC programs run on it.

Status: Milestone 0, Windows only.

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

## Checking against real Blitz3D

A Blitz3D 1.98 installation in `Original/Blitz3D` (git-ignored; or any folder named by the environment variable
`BOLT_BLITZ3D`) serves as an oracle for what a program prints. It has no standard output, so the oracle rewrites
`Print`, `Write` and `Input` to write to files, runs `blitzcc.exe` and returns the text:

```
dotnet run --project tools/BlitzOracle -- program.bb [input.txt]
```

It exits with 1 and prints Blitz3D's message on a compile error, on a runtime error dialog, or after a 20 s timeout.
The oracle only ever terminates processes it started itself, never others by name or window title.

Programs run from a fresh temporary directory (removed afterwards; leftovers older than a day are swept at the next run), so a
relative `Include` file is not found there: put everything in one source text. The oracle always runs Blitz3D's release build
(no debugger): what the debug build adds (array bounds errors, runtime error lines, `Stop`) cannot be compared, so those
expectations in `Bolt.Blitz.Tests` come from the Blitz3D source and the manual, and probes of evaluation order run the Bolt
side with `debug: false`.

### Environment variables of the compiler tests

`dotnet test tests/Bolt.Blitz.Tests` is the compiler's test suite. It touches no real Blitz3D unless asked:

| Variable | Effect |
|---|---|
| `BOLT_ORACLE=1` | The conformance tests (`Conformance/*Tests.cs`) also run every program on real Blitz3D and fail when the output differs, and the tests in `Oracle/OracleTests.cs` run. Without it the conformance tests run on Bolt only, with no comparison at all, and the oracle tests are reported as skipped (they start `blitzcc`, open its "Error!" dialog and touch font smoothing). With it, a missing Blitz3D fails the comparing tests; only `OracleTests` skip when Blitz3D is not installed. A full comparison run takes a few minutes: `BOLT_ORACLE=1 dotnet test tests/Bolt.Blitz.Tests --filter "FullyQualifiedName~Conformance\|FullyQualifiedName~Oracle"` |
| `BOLT_BLITZ3D` | The Blitz3D folder, instead of `Original/Blitz3D` found above the current directory |
| `BOLT_RELEASE=1` | Compile every conformance program in release mode: shows that debug mode changes no output (the tests of debug-only checks then fail, as expected) |
| `BOLT_CORPUS_DIR` | The unpacked Blitz3D repository (commit pinned in `Corpus.cs`), instead of the copy fetched into `%LOCALAPPDATA%/Bolt/corpus` |
| `BOLT_WRITE_CORPUS_REPORT=1` | Writes `docs/reports/corpus-parse.md`, `corpus-compile.md` and `command-coverage.md` into the repository (otherwise the parse and compile reports go next to the test assembly) |
| `BOLT_WRITE_COMMAND_TABLE=1` | Regenerates `src/Bolt.Blitz/Commands/blitz3d-commands.txt` from the corpus |

The two `BOLT_WRITE_*` tests are reported as skipped unless their variable is set.

Files pulled in with `Include` are not rewritten, so a `Print` inside one still opens a window. The program is sent to Blitz3D as Latin-1 (one byte per character), and its output is read back the same way.

Blitz3D switches Windows font smoothing off while a graphics program runs, so after every run the oracle puts that setting back if it changed (it never writes the registry).

## System fonts

`Font.LoadSystem("Arial", 24, bold: true, italic: false)` loads an installed font by family name, or returns null when
the family is not installed. Case and surrounding spaces in the name are ignored. If the family lacks the requested
style (bold italic of a family that only has regular), the nearest style is used, preferring regular.
`SystemFonts.Find` returns the matching file and `SystemFonts.All` lists every installed face; `Font.Load(path, size,
faceIndex)` loads one face of a `.ttc` collection. The font folders are scanned once, on first use, reading only the
font headers (about 40 ms for 600 faces); unreadable files are skipped. Windows only for now: elsewhere nothing is found.
