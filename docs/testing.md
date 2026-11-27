# Testing

## The test projects

| Project | What it tests | Needs |
|---|---|---|
| `tests/Bolt.Tests` | The engine's logic, without a GPU | nothing |
| `tests/Bolt.SmokeTests` | The engine on screen: windows, OpenGL drawing read back | a desktop session and a graphics driver |
| `tests/Bolt.Blitz.Tests` | The Blitz BASIC compiler, runtime and the `bolt` tool, without a window; the conformance programs | nothing (the corpus, fetched once, for the corpus tests) |
| `tests/Bolt.Blitz.SmokeTests` | Blitz programs in real windows: drawing, text, images, pixels, input, 3D, the tutorials, the demos, the examples and 3D samples bundled with Blitz3D, the `bolt` executable | a desktop session and a graphics driver |

```
dotnet test tests/Bolt.Blitz.Tests
dotnet test tests/Bolt.Blitz.SmokeTests --filter "FullyQualifiedName~PixelTests"
```

## On-screen tests

The smoke tests open small windows, draw, inject keys and mouse clicks into them and read their pixels back. They run
one at a time. While they run:

- do not move the real mouse over a test window or press keys (Esc in particular ends many test programs): real input
  reaches the test window as well as the injected input, and can change what a test reads;
- a window may take the focus for a moment.

Tests that move the real mouse pointer (`MoveMouse`) take it from whoever uses the machine, and tests that post key
messages to a test window press keys on it; both run only with
`BOLT_INPUT_TESTS=1`.

Some tests skip themselves, with the reason in the test output, when what they need is not there: the corpus (the
tutorials), real Blitz3D (the bundled examples, the oracle), a font such as Arial (the text tests that load it).

## Switches

| Variable | Effect |
|---|---|
| `BOLT_ORACLE=1` | Also run the conformance programs (`Bolt.Blitz.Tests`) and the drawing, text, image and pixel programs (`Bolt.Blitz.SmokeTests`) on real Blitz3D and compare |
| `BOLT_BLITZ3D` | The Blitz3D folder, instead of `Original/Blitz3D` (the oracle and the bundled-examples tests use it) |
| `BOLT_RECORD_ORACLE=1` | Rewrite the recorded Blitz3D outputs of the smoke tests from the oracle |
| `BOLT_RECORD_BASELINES=1` | Record the picture baselines of `Bolt.SmokeTests` and of the Blitz 3D scenes (`Bolt.Blitz.SmokeTests`) instead of comparing with them (see below) |
| `BOLT_RELEASE=1` | Compile every conformance program in release mode (shows debug mode changes no output) |
| `BOLT_CORPUS_DIR` | The unpacked Blitz3D repository, instead of the copy fetched into `%LOCALAPPDATA%/Bolt/corpus` |
| `BOLT_PERF_TESTS=1` | Run the speed measurements and wall-clock limits, which are skipped otherwise (other load on the machine can fail them) |
| `BOLT_INPUT_TESTS=1` | Run the tests that move the real mouse pointer or post key messages to a test window |
| `BOLT_WRITE_CORPUS_REPORT=1` | Rewrite the reports in `docs/reports/` (`dotnet test tests/Bolt.Blitz.Tests`) |
| `BOLT_WRITE_COMMAND_TABLE=1` | Regenerate `src/Bolt.Blitz/Commands/blitz3d-commands.txt` from the corpus |
| `BOLT_TRACE=1` | The `bolt` tool prints the full .NET stack trace of an internal error |

## Picture baselines

`WorldBaselineTests` in `tests/Bolt.SmokeTests` draws eight world-layer scenes (lights, effects, blends, texture
layers, fog, wireframe, draw order, viewports), each per vertex and per pixel, into a 256x192 render target and
compares the pixels with a picture checked in under `tests/Bolt.SmokeTests/Scene/Baselines/` (PNG, named
`<scene>-per-vertex.png` and `<scene>-per-pixel.png`). The comparison is `PictureBaseline.Check`: a picture passes
when at least 99.5% of its pixels are within 4 of the baseline in each of red, green and blue.
`TerrainSmokeTests` (same project) adds three terrain pictures the same way: `terrain-shaded.png`,
`terrain-unshaded.png` and `terrain-textured.png`.

`World3DSceneTests` in `tests/Bolt.Blitz.SmokeTests` does the same for Blitz programs: one small scene per item of
Milestone 2's scene list in `tests/Bolt.Blitz.SmokeTests/Scenes/*.bb` (lights, many lights, falloff, shininess,
effects, blends, alpha and entity order, texture blends, flags, transforms and coordinate sets, fog, zoom and range,
viewports, clear modes, wireframe, primitives, hierarchy), each run per vertex and per pixel, with its baselines in
`Scenes/Baselines/` (read from the source folder). Each scene is also a valid Blitz3D 1.98 program that opens
`Graphics3D 320,240,0,2` and ends by itself, so the same files can be sent to real Blitz3D for the side-by-side review;
they are never compared with it.

The side-by-side review page, [`reports/m2-side-by-side/index.html`](reports/m2-side-by-side/index.html), shows each of
these scenes and the seven `samples/mak` programs as real Blitz3D 1.98 drew it next to Bolt per vertex and per pixel,
with the differences found. It is made in two steps by `tools/SideBySide`:
`dotnet run --project tools/SideBySide -- capture <work-folder>` (needs real Blitz3D through `BOLT_BLITZ3D` and the
corpus; opens 26 short Blitz3D windows, one at a time, and 52 Bolt windows) draws every row into a work folder, one
sub-folder per row; the reviewer then writes `note.txt` in the rows that differ and `summary.txt` at the top, and
`dotnet run --project tools/SideBySide -- <work-folder> docs/reports/m2-side-by-side` writes the page. Both sides take
the picture at the same moment: Bolt runs the oracle's own picture rewrite, which saves the back buffer at the program's
`End`. The programs run from patched copies (the launcher replaced by a windowed `Graphics3D`, the loop ended before
its 60th `Flip`, `MilliSecs()` replaced by a fixed step), described in each row's note.

When a picture fails, three files are written to `BaselineFailures/` in the test output folder
(`tests/Bolt.SmokeTests/bin/Debug/net10.0/BaselineFailures/`, or the same folder of `Bolt.Blitz.SmokeTests`) and named in the message: `<name>.actual.png` (what was
drawn), `<name>.expected.png` (the baseline) and `<name>.difference.png` (the baseline darkened, with every pixel
beyond the tolerance in magenta). The message also gives the worst pixel, its coordinates and both colours.

The baselines were recorded on one machine, and different graphics cards and drivers rasterise, filter and round
slightly differently. A failure on another GPU is not by itself a bug: open the three pictures and judge. If the actual
picture shows the same scene (same objects, lighting, colours and order, differing only along edges or by small
shading steps), the difference is the GPU's. If something is missing, black, upside down, inside out or lit wrongly,
it is a bug.

To record the baselines again (after a change that is meant to change the pictures), run the tests with the switch,
look at every picture written, and commit them:

```
$env:BOLT_RECORD_BASELINES = "1"    # PowerShell; BOLT_RECORD_BASELINES=1 in bash
dotnet test tests/Bolt.SmokeTests --filter "FullyQualifiedName~WorldBaselineTests"
Remove-Item Env:BOLT_RECORD_BASELINES
dotnet test tests/Bolt.SmokeTests --filter "FullyQualifiedName~WorldBaselineTests"   # must pass without the switch
```

(and the same with `tests/Bolt.Blitz.SmokeTests` and `World3DSceneTests` for the Blitz scenes).

`MakProgramsTests` runs seven of the 3D samples bundled with Blitz3D and saves a picture of each to `MakPictures/` in
the test output folder; it checks only that each draws a scene, so look at the pictures after a change to the
renderer (copies are in `docs/reports/m2-pictures/`).

Recording writes each picture into the source folder and the output folder and passes. Never record to make a failure
go away without looking at the pictures first.

## Real Blitz3D

The oracle (`dotnet run --project tools/BlitzOracle -- program.bb [input.txt]`) runs a program on a real Blitz3D 1.98
installation and prints what it printed. It only ever ends processes it started itself and restores Windows font
smoothing after a graphics program. Programs sent to it must open a window (`Graphics w,h,0,2`: in mode 0 Blitz3D goes
fullscreen and changes the desktop's resolution), stay small and end by themselves (no `WaitKey`, no endless loop).
Expected outputs in the smoke tests are only ever recorded from the oracle, never from Bolt.

The oracle checks this itself before anything runs: a program in which any `Graphics` or `Graphics3D` call (in it or in
a file it includes) is not written with literal arguments `w,h,<depth>,2` with `w` at most 640 and `h` at most 480 is
refused with a message, as is an `Include` of a file it was not given (`--files`). A program with no such call runs in
Blitz3D's default 400x300 window.

`--picture <out.bmp>` is picture mode: instead of printing the output, the oracle writes the picture the program drew
(the back buffer, saved when the program reaches `End` or the end of its main program) to that file. Picture mode also
requires depth 0 (`Graphics3D w,h,0,2`). Pictures of 3D programs from real Blitz3D are used only for the side-by-side
review page (`tools/SideBySide`); no test compares a 3D picture with real Blitz3D.
