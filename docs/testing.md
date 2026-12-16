# Testing

## The test projects

| Project | What it tests | Needs |
|---|---|---|
| `tests/Bolt.Tests` | The engine's logic, without a GPU | nothing |
| `tests/Bolt.SmokeTests` | The engine on screen: windows, OpenGL drawing read back | a desktop session and a graphics driver |
| `tests/Bolt.Audio.Tests` | The sound library: file readers and decoders, channels, streaming, 3D sound, hostile files, on a silent stand-in for the sound card | nothing (a sound device only for the opt-in device tests) |
| `tests/Bolt.Video.Tests` | The MPEG-1 player (`src/Bolt.Video`): bit buffer, demuxer, video decoder, colour conversion, the clip's MP2 stream, the movie player, hostile files, on the small clips in `Clips/` | nothing (the speed gate runs only with `BOLT_MOVIE_GATE`) |
| `tests/Bolt.Physics.Tests` | The physics (`src/Bolt.Physics`) on worlds without a window: 3D bodies, shapes, contacts, bounce, joints, hinges and springs, terrain bodies, stacks; the 2D world (`World2D/`) | nothing |
| `tests/Bolt.Blitz.Tests` | The Blitz BASIC compiler, runtime and the `bolt` tool, without a window; the conformance programs | nothing (the corpus, fetched once, for the corpus tests) |
| `tests/Bolt.Blitz.SmokeTests` | Blitz programs in real windows: drawing, text, images, pixels, input, 3D, the tutorials, the demos, the examples and 3D samples bundled with Blitz3D, the `bolt` executable | a desktop session and a graphics driver |
| `tests/Bolt.Export.Tests` | The C# printer (`src/Bolt.Export`): printed expressions, statements and programs, each run both ways (trees and printed C#) with equal transcripts; every sample and game prints and compiles; no maker's path in printed code; the IL scan that printed code calls only the runtime half (`AotTests`); `bolt export`'s options and exit codes, `export.json`, packing, finding the SDK (with fake SDK folders), the IDE's export preview (`ExportPreviewTests`), and the project for Cargo Hill built with `dotnet build` (`ProjectBuildTests`); the installers' build (`InstallBuildTests`: `Bolt.Blitz` built in Release with `BoltInstallBuild=true` has no `.pdb` file and names no folder of the build machine); the Mac packager (`MacPackagerTests`, with a stand-in for `dotnet publish`, and `MacAppTests`: Cargo Hill exported both ways through `bolt export`, its layout, signature and self-test against `bolt run --release`); the Windows packager (`WindowsPackagerTests`, with a batch file standing in for `dotnet publish`, the file names and the icon, and `WindowsAppTests`: Cargo Hill exported both ways, its layout, version information, icon, Windows subsystem and self-test against `bolt run --release`) | a .NET 10 SDK, as for building; macOS or Windows for each packager's tests (skipped elsewhere), and Visual Studio's C++ tools for the native Windows app. `MacAppTests` and `WindowsAppTests` each build two apps (a minute or more) and opens windows from child processes, so `dotnet test` runs them; they and `InstallBuildTests` (a whole Release build) carry `[Trait("Category", "Slow")]`: `--filter "Category!=Slow"` leaves them out. `BOLT_TEST_KEEP=1` keeps the apps in the temporary folder; `BOLT_TEST_SIGN_IDENTITY` signs one with a keychain identity |
| `tests/Bolt.Ide.Tests` | The IDE (`tools/Bolt.Ide.Core`, `tools/Bolt.Ide`): the core without a UI (catalog, scanner, completion, compile check, help library and pages, run launcher, settings); the window headless, with no window on screen (Avalonia.Headless); and two real runs | nothing (see below) |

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

No test covers the screen: test programs run as with `bolt run --windowed` (Blitz3D's own 3D samples ask for fullscreen),
and `FullscreenTests` lets a small window stand in for the screen. The one test of the real screen runs only with
`BOLT_FULLSCREEN_TESTS=1`.

Some tests skip themselves, with the reason in the test output, when what they need is not there: the corpus (the
tutorials, and the model, heightmap and sound files of the samples that the loader, terrain and decoder tests read),
real Blitz3D (the bundled examples, the oracle), a font such as Arial (the text tests that load it). A few tests depend
on what the graphics card can do (all 128 bones in one draw, multisampling); xUnit 2 cannot skip from inside a test, so
on a card without it they write "Skipped: ..." to the test output and pass without checking.

### Linux and macOS

The windowless projects pass on Linux (x64) and macOS (ARM64). The on-screen projects run on Linux under Wayland with
`dotnet test`. On macOS they run through a runner of their own, because macOS lets only the main thread of a process
make windows and `dotnet test` keeps that thread:

    dotnet build
    dotnet run --project tools/SmokeRunner -- Bolt.SmokeTests
    dotnet run --project tools/SmokeRunner -- Bolt.Blitz.SmokeTests [text a test's name must contain; several: a|b]

The runner works on Windows and Linux too. On macOS it starts the tests under `taskpolicy -a`, the resource policies of an
application: started by a background launchd agent (a job runner) with the screen locked, every timer of the process
would otherwise come up to 200 ms late, and the pacing tests would fail. Run the windowless projects from such an
agent the same way, `taskpolicy -a dotnet test tests/Bolt.Tests`: a background process runs on the efficiency cores
only, about seven times slower, and the tests that load a big file within a time budget fail (on an M4, Bolt.Tests
took 90 s instead of 15). What still fails where is in `docs/reports/linux-macos-pass.md`.

- **The pictures and exact numbers are Windows'.** Off Windows x64 the recorded numbers are compared with the
  tolerance of their `~` values (`ReferenceMaths.Exact`, and the same rule in `Recordings.Check`).
- **The default font's pixels are Windows'.** The tests that count the lit pixels of Blitz3D's default font carry
  `[DefaultFontPixelsFact]` and skip where Windows' `coure.fon` is not there; off Windows the built-in pixel font ProggyClean is used
  (see "Fonts on Linux and macOS" in `blitz-differences.md`).
- **Wayland and macOS.** A test asks `Window.CanBePlaced` before it checks a position (false under Wayland), and
  `Window.MinimisedIsEmpty` before it expects a minimised window of size 0 (true on Windows only). The tests run with the screen locked too.
- **Another graphics card draws a few pixels differently.** On Intel graphics under Mesa and on Apple's driver a
  handful of pictures differ from the Windows baselines by 0.7 % to 7 % of their pixels, along texel edges and in
  distant, minified texture. The tolerance is not widened for them: each of those pictures has a baseline of its own
  for Linux or macOS (see "Picture baselines" below).

## The IDE tests

`dotnet test tests/Bolt.Ide.Tests` has three kinds of test:

- **Core tests** need nothing. They include checks of the help text: every command page names a command in the
  catalog, every link resolves, every listed example and tutorial program exists and compiles.
- **Window tests** build the main window with Avalonia's headless platform: nothing is drawn on screen and no input
  device is used. They type into the editor, press keys, click links and read the controls back. They cannot show how
  the window looks.
- **Two run tests** (`RunIntegrationTests`) start a real child process, the IDE's own executable in run mode. One runs a
  program that prints a line and ends, the other stops a program that loops. Each opens a small program window for a
  moment, and both run muted. `BOLT_NO_WINDOW_TESTS=1` skips them; with it set, `Bolt.Ide.Tests` opens no window at
  all.

Set `AVALONIA_TELEMETRY_OPTOUT=1` too if you like: the repository already switches Avalonia's build telemetry off, and
`BuildTelemetryTests` fails if that changes (see `third-party.md`).

## Sound in tests

No test makes a sound. `Bolt.Audio.Tests` run on the null backend, a silent stand-in for the sound card that keeps
time (by a clock the test moves, or in real time), so a sound still ends when it would have. `Bolt.Blitz.Tests` and
`Bolt.Blitz.SmokeTests` each start with a silence guard (`SilentAudio.cs`, a module initializer) that replaces the
process's sound device by the null backend before any test runs; tests that need a clock in step with the program's
`Delay` install their own null backend with a manual clock, move it from `TestHost.Delayed` (raised by each `Delay`),
and put the guard's backend back afterwards. A `bolt` process started by a test is separate and must be given
`--mute`.

`BOLT_AUDIO_TESTS=1` lifts the guard and runs the opt-in device tests of `Bolt.Audio.Tests` (`RealDeviceTests`), which
play short, quiet tones through OpenAL on the real device and check that OpenAL reported no error. Run them by hand
after a change to the OpenAL code, and listen.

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
| `BOLT_NO_WINDOW_TESTS=1` | Skip the two tests of `Bolt.Ide.Tests` that run a program in a window (the other IDE tests open none) |
| `BOLT_INPUT_TESTS=1` | Run the tests that move the real mouse pointer or post key messages to a test window |
| `BOLT_AUDIO_TESTS=1` | Use the real sound device: lifts the silence guard of the Blitz test projects and runs the audible device tests of `Bolt.Audio.Tests` |
| `BOLT_WRITE_SYNTH3DS=<path>` | Write the synthetic `.3ds` test file that `Loader3dsTests` builds to that path (to send it to real Blitz3D again) |
| `BOLT_WRITE_CORPUS_REPORT=1` | Rewrite the reports in `docs/reports/` (`dotnet test tests/Bolt.Blitz.Tests`) |
| `BOLT_WRITE_COMMAND_TABLE=1` | Regenerate `src/Bolt.Blitz/Commands/blitz3d-commands.txt` from the corpus |
| `BOLT_FULLSCREEN_TESTS=1` | Run the one test that covers the real screen (`FullscreenTests`) |
| `BOLT_LONG_TESTS=1` | Run the tests that take minutes (several minutes of simulated play in `NimbusRollTests`) |
| `BOLT_AUDIO_FUZZ_ITERATIONS=<n>` | Inputs per file for the decoder fuzz tests of `Bolt.Audio.Tests` (300 by default) |
| `BOLT_MOVIE_GATE=<path>` | Run the speed gate of `Bolt.Video.Tests` on that clip (in Release) |
| `BOLT_TRACE=1` | The `bolt` tool prints the full .NET stack trace of an internal error |
| `BOLT_PRINTED_CSHARP=1` | Run every program of `Bolt.Blitz.Tests` and `Bolt.Blitz.SmokeTests` through printed C# instead of the expression trees (see "Running the suites through printed C#") |

## Running the suites through printed C#

`src/Bolt.Export` prints a bound program as one C# file (the way a game is exported). With `BOLT_PRINTED_CSHARP=1`,
`Bolt.Blitz.Tests` and `Bolt.Blitz.SmokeTests` run every program they load through that file instead of through the
expression trees: a module initializer (`tests/Shared/PrintedSwitch.cs`, linked into both projects) sets the loader's back end to
`tests/Shared/RoslynBackend.cs`, which prints the program, compiles the C# in memory with Roslyn and runs it. Without
the variable nothing changes. A `bolt` process that a test starts is a separate process and still runs on trees.

```
BOLT_PRINTED_CSHARP=1 dotnet test tests/Bolt.Blitz.Tests
BOLT_PRINTED_CSHARP=1 dotnet run --project tools/SmokeRunner -- Bolt.Blitz.SmokeTests
```

Both ways must give the same totals and the same failures. A difference is a bug of the printer, reproduced by a
`BothWays` test in `tests/Bolt.Export.Tests` (which runs one source both ways and compares the transcripts), unless the
test checks the tree back end itself (the shape of a tree, its frame sizes). There are none today. Such a test would
get `[Trait("Backend", "trees")]` and a fact attribute that sets `Skip` when `PrintedSwitch.On` (as `PrintedFact` does
the other way round), and be named here with its reason.

With the switch on, the module initializer writes "Bolt tests: programs run as printed C#" to stderr, and
`PrintedSwitchTests.Programs_run_as_printed_CSharp` (in both projects, skipped without the switch) checks that the
loader's back end is not the expression compiler and that it gives code of the printed class `BoltGame.P`.

On macOS (December 2026) both ways gave the same results (before the proof test was added): `Bolt.Blitz.Tests` 2974
passed, 30 skipped, in about 2 minutes either way; `Bolt.Blitz.SmokeTests` 1478 passed, 26 skipped, in about 8 minutes
either way, the debugger-pause tests included. The proof test adds one test that passes printed and is skipped on
trees. Each program is compiled by
Roslyn once per load, which the tests' parallel runs absorb, so there is no cache of compiled programs.
`Net.BlitzTcpStreamTests.Write_to_a_slow_but_steady_reader_takes_longer_than_the_limit_and_succeeds` is a timing test
on sockets that fails now and then on either back end; rerun it alone.

## Picture baselines

`WorldBaselineTests` in `tests/Bolt.SmokeTests` draws eight world-layer scenes (lights, effects, blends, texture
layers, fog, wireframe, draw order, viewports), each per vertex and per pixel, into a 256x192 render target and
compares the pixels with a picture checked in under `tests/Bolt.SmokeTests/Scene/Baselines/` (PNG, named
`<scene>-per-vertex.png` and `<scene>-per-pixel.png`). The comparison is `PictureBaseline.Check`: a picture passes
when at least 99.5% of its pixels are within 4 of the baseline in each of red, green and blue.
Milestone 3's scene tests in the same project add pictures checked the same way, in the same folder:
`TerrainSmokeTests` (`terrain-shaded.png`, `terrain-unshaded.png`, `terrain-textured.png`), `SpriteSmokeTests`
(`sprites-view-modes.png`, `sprites-additive.png`), `PlaneSmokeTests` (`plane-checker-fog.png`,
`plane-ground-and-clouds.png`), `MirrorSmokeTests` (`mirror-sphere-floor.png`) and `CubeMapSmokeTests`
(`cubemap-per-vertex.png`, `cubemap-per-pixel.png`). The sprite, plane and mirror tests also compare covered pixels
with spans that real Blitz3D drew for the same scenes, recorded in the tests, allowing one pixel along every edge
(Bolt's pictures sit half a pixel up-left of Blitz3D's; see `docs/blitz-differences.md`).

`World3DSceneTests` in `tests/Bolt.Blitz.SmokeTests` does the same for Blitz programs: one small scene per item of
Milestone 2's scene list in `tests/Bolt.Blitz.SmokeTests/Scenes/*.bb` (lights, many lights, falloff, shininess,
effects, blends, alpha and entity order, texture blends, flags, transforms and coordinate sets, fog, zoom and range,
viewports, clear modes, wireframe, primitives, hierarchy), each run per vertex and per pixel, with its baselines in
`Scenes/Baselines/` (read from the source folder); `World3DCubeMapTests` adds a reflection drawn into a cube map
(`World3DCubeMap/Baselines/cubemap-reflection.png`). Each scene is also a valid Blitz3D 1.98 program that opens
`Graphics3D 320,240,0,2` and ends by itself, so the same files can be sent to real Blitz3D for the side-by-side review;
they are never compared with it. The four Quake 3 level scenes on a generated level (`Scenes/bsp-*.bb` but `bsp-oa_dm1-*`, test
`The_level_scene_looks_as_recorded`) open `Graphics3D 640,480,0,2` and load `gallery.bsp`, which the test writes with
its textures into a temporary folder first (`World3DSceneTests.WriteGallery`, from `BspWriter.Gallery`). The three
real level scenes (`Scenes/bsp-oa_dm1-*.bb`, test `The_real_level_scene_looks_as_recorded`) load OpenArena's
`oa_dm1.bsp` and run in `samples/blitz/level/media/oa_dm1`, where it lies with its textures. Their real
Blitz3D pictures were taken with the oracle's `--picture` on a folder of those files (`--files`) and are in
`docs/reports/bsp-side-by-side/`, measured in `docs/reports/bsp.md`; `tools/SideBySide` leaves these scenes out of
Milestone 2's page.

Milestone 5's own commands (Blitz3D does not have them, so there is no real Blitz3D picture to compare with) are
guarded by three sets of pictures in `tests/Bolt.Blitz.SmokeTests`, all compared by `PictureBaseline` as above:

- **`EffectScenes/`** (`World3DEffectSceneTests`): one small scene per feature, 28 in all: each camera effect
  (`glow.bb`, `blur.bb`, `depthoffield.bb`, `colorfilter.bb`, `wobble.bb`, `godrays.bb`, `edgesmoothing.bb`,
  `customeffect.bb` with `customeffect.glsl`), the surface parts (`normalmap.bb`, `specularmap.bb`, `distortion.bb`,
  `fresnel.bb`, `screencoords.bb`, `scenetexture.bb`, `sway.bb`, `lightingmode.bb`), loading a Wavefront model (`objmodel.bb`), rendering and placing
  (`rendercamera.bb`, `rendercubemap.bb`, `mirrorentity.bb`, `clipplane.bb`, `instances.bb`), shadows
  (`shadow-directional.bb`, `shadow-spot.bb`, `shadow-point.bb`, `shadow-optout.bb`) and two combinations
  (`combo-water.bb`, `combo-forest.bb`). Baselines in `EffectScenes/Baselines/<scene>.png`. Every scene opens
  `Graphics3D 320,240,0,2`, uses no clock, random number or key, ends by itself, and runs with `EffectScenes` as its
  current folder; the picture is the display as the program ends. The camera effect scenes draw the left half
  through the effect and the right half without it, and a second test checks that.
  `World3DCombinationTests`, `World3DShadowTests` and `World3DSurfaceTests` read the same folder.
- **`DemoBaselines/`** (`DemoTests`): the seven samples in `samples/blitz` (`monitor`, `mirror`, `lake`, `bumps`,
  `shadows`, `effects`, `level`; `effects` is given the key 2, so it shows the blur). Each sample runs from its own
  folder on a test clock (`MilliSecs` is 16 ms per present), and the picture at the tenth present is compared. The
  test also checks that nothing reaches the debug log. `movie` plays its clip on a clock that moves 16 ms a pass of its
  loop and is compared with `movie.png` at a set pass.
- **`Island/Baselines/`** (`IslandTests`): the island, run muted in debug mode from its own folder as
  `main.bb -- still small` (the island's clock standing still: fixed island time, sway and wobble speed 0; the
  plants are always scattered from the same `SeedRnd`), with a
  test clock in place of `MilliSecs` that moves the tour on by a set time a frame (half a second for the stops'
  pictures). The tour runs to its end by
  itself, and at the middle of each stop's rest the picture (640 x 360, `stop-1-cave.png` to `stop-7-surface.png`) is
  compared; all seven are compared before the test fails, so one run shows every stop that differs. Every island test
  asserts an empty debug log and that the program ended by `End`. The others: Space, W and Esc through simulated keys
  (free flight moves the camera; the mouse is not tested); `-- sweep small`, a walk through the cave in which no tile
  of the picture may jump in brightness beyond the steps beside it; `-- path small`, the tour's camera may not turn
  faster than 90 degrees a second; and the whole tour drawn every 0.1 s (every 0.02 s across the sea's surface),
  never near black for more than a second and without a jump.

To record these again after a change that is meant to change them, run the test class with the switch, look at every
picture written, and run it again without the switch:

```
$env:BOLT_RECORD_BASELINES = "1"    # PowerShell; BOLT_RECORD_BASELINES=1 in bash
dotnet test tests/Bolt.Blitz.SmokeTests --filter "FullyQualifiedName~World3DEffectSceneTests"
dotnet test tests/Bolt.Blitz.SmokeTests --filter "FullyQualifiedName~DemoTests"
dotnet test tests/Bolt.Blitz.SmokeTests --filter "FullyQualifiedName~IslandTests"
Remove-Item Env:BOLT_RECORD_BASELINES
dotnet test tests/Bolt.Blitz.SmokeTests --filter "FullyQualifiedName~World3DEffectSceneTests|FullyQualifiedName~DemoTests|FullyQualifiedName~IslandTests"
```

A new scene is a new `.bb` file in `EffectScenes/` that follows the scene rules; its first run with the switch records
its baseline.

**The world's clock in a window.** In a window, `RenderWorld`, `RenderCamera` and `RenderCubeMap` take the world's
clock (the wobble, sway and `uTime` of effect files) from the host's real `MilliSecs`, not from a test's own
`MilliSecs` command, which only the program sees. A test fixes the world's time with the window host's test clock,
`WindowHost.WorldClockForTests` (milliseconds; set it in the host setup of `GraphicsRun`, or from a probe command);
unset, the real clock is used as in a normal run. `World3DEffectSceneTests` shows it: `wobble.bb` with its wobble
moving, drawn at fixed times, gives the same picture for the same time and is compared with
`EffectScenes/Baselines/wobble-moving-1250ms.png`. The older tests (the island, `DemoTests`) do not set it yet and
still show such things only with their speed at 0 or not at all (`effects` is pictured on the blur, not the
wobble).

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

Milestone 3's page, [`reports/m3-side-by-side/index.html`](reports/m3-side-by-side/index.html) (notes in
[`reports/m3-side-by-side/notes.md`](reports/m3-side-by-side/notes.md)), is made the same way with
`dotnet run --project tools/SideBySide -- capture <work-folder> --milestone 3` (25 short Blitz3D windows, 50 Bolt
windows; the tool writes the `title.txt` that names the page). Its rows are the Blitz forms of Milestone 3's scene
baselines (those are C# tests; the programs are in `tools/SideBySide/Scenes`) and the manual's `SetCubeFace` example,
then the fourteen Milestone 3 `samples/mak` programs. Their copies are also silent and get the same input on both sides:
every command that plays a sound becomes a function of the program that plays nothing, the keyboard, mouse and `Input`
become functions with fixed answers, random numbers start from `SeedRnd 1`, and each program is pictured at its own
frame; Bolt also runs muted. Sound is checked by ear instead: [`reports/m3-listening.md`](reports/m3-listening.md).

When a picture fails, three files are written to `BaselineFailures/` in the test output folder
(`tests/Bolt.SmokeTests/bin/Debug/net10.0/BaselineFailures/`, or the same folder of `Bolt.Blitz.SmokeTests`) and named in the message: `<name>.actual.png` (what was
drawn), `<name>.expected.png` (the baseline) and `<name>.difference.png` (the baseline darkened, with every pixel
beyond the tolerance in magenta). The message also gives the worst pixel, its coordinates and both colours.

The baselines were recorded on one machine, and different graphics cards and drivers rasterise, filter and round
slightly differently. A failure on another GPU is not by itself a bug: open the three pictures and judge. If the actual
picture shows the same scene (same objects, lighting, colours and order, differing only along edges or by small
shading steps), the difference is the GPU's. If something is missing, black, upside down, inside out or lit wrongly,
it is a bug.

**Baselines per platform.** `<name>.png` is the Windows picture and the common baseline. Where Linux or macOS draws a
picture that is the same scene but outside the tolerance, that platform has a baseline of its own beside it,
`<name>.linux.png` or `<name>.macos.png`, and is compared with that one; a picture without such a file is compared
with the common baseline everywhere (`PictureBaseline.PlatformVariant`). Windows never reads or writes the platform
files. Recording on Linux or macOS never touches the common file: it writes the platform file only for a picture the
common baseline does not fit, and removes a platform file that is no longer needed. The platform files were recorded
on one machine each (Linux: Intel graphics under Mesa; macOS: Apple silicon), so another graphics card on those
systems may still differ: judge its pictures as above. Record a platform file only for a cosmetic difference; a
picture that is wrong is a fault to report, not a baseline.

To record the baselines again (after a change that is meant to change the pictures), run the tests with the switch,
look at every picture written, and commit them:

```
$env:BOLT_RECORD_BASELINES = "1"    # PowerShell; BOLT_RECORD_BASELINES=1 in bash
dotnet test tests/Bolt.SmokeTests --filter "FullyQualifiedName~WorldBaselineTests"
Remove-Item Env:BOLT_RECORD_BASELINES
dotnet test tests/Bolt.SmokeTests --filter "FullyQualifiedName~WorldBaselineTests"   # must pass without the switch
```

(and the same with `tests/Bolt.Blitz.SmokeTests` and `World3DSceneTests` for the Blitz scenes). After the Windows
pictures change, record on Linux (`dotnet test`) and macOS (`tools/SmokeRunner`) with the same switch as well, so the
platform files follow.

`MakProgramsTests` runs the 21 3D samples bundled with Blitz3D (`samples/mak`), muted, typing the answers and holding
the keys their pictures need, and saves a picture of each to `MakPictures/` in the test output folder; it checks only
that each ends without an error and draws a scene, so look at the pictures after a change to the renderer (copies are
in `docs/reports/m3-pictures/`, described in `docs/reports/m3.md`).

Recording writes each picture into the source folder and the output folder and passes. Never record to make a failure
go away without looking at the pictures first.

## Running Blitz3D's own programs

The tutorials and samples bundled with Blitz3D (the corpus) come from the open-source Blitz3D repository at a pinned
commit. The tests fetch it once into `Bolt/corpus/<commit>` in the user's local application data folder
(`%LOCALAPPDATA%` on Windows), or use the folder named by `BOLT_CORPUS_DIR`. Run one from there, for example:

```
dotnet run --project tools/Bolt.Cli -- run "%LOCALAPPDATA%/Bolt/corpus/6beb288cb5962393684a59a4a44ac11524894939/_release/tutorials/basic_tuts/counter.bb"
```

The 3D samples are in `_release/samples/mak` of the same folder. All but `multicam` start with a mode picker
(`start.bb`): press Return to begin, Esc to quit. `collide` and `xfighter` first ask a question in the window.

`dotnet test tests/Bolt.Blitz.SmokeTests --filter "FullyQualifiedName~TutorialTests"` runs all 25 tutorials in windows,
with the keys, clicks and answers they wait for typed in by the test. `--filter "FullyQualifiedName~MakProgramsTests"`
runs all 21 samples, muted, and saves a picture of each; the pictures are also in
[`reports/m3-pictures/`](reports/m3-pictures/), described in [`reports/m3.md`](reports/m3.md) with frame times and draw
calls.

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

### 3D numbers recorded from real Blitz3D

The engine's own tests (`Bolt.Tests`) check the model loaders, collisions, picking, terrain and animation against
what real Blitz3D printed for the same scenes, without running it. Each such test holds the Blitz program it was
recorded with and Blitz3D's output, headed "confirmed on Blitz3D 1.98": in `tests/Bolt.Tests/Scene/Loading/Oracle/`
(models), `Scene/Animation/Oracle/` (animation), and as constants in `Scene/Collision/CollideLoopOracle.cs`,
`Scene/Collision/PickingOracle.cs`, `Scene/Collision/KindHitTests.cs`, `Scene/TerrainTests.cs` and
`Scene/PlaneTests.cs`. The test builds the same scene with the engine's API, prints the same text and compares it token
by token.

- Numbers are first compared as printed: Bolt's value, written with Blitz3D's six significant digits, must read the
  same.
- A value that differs only in the last digits (x87 precision, see `docs/blitz-differences.md`) is marked `~` in the
  recording and compared within a small relative tolerance stated in the test (the `.x` and `.3ds` loader tests instead
  allow it for any value and write each one that needed it to the test output); some files also use `~a` (a small
  absolute tolerance, for values near 0) or `~~` (a wider one). Never add a mark to make a new failure pass without
  checking that the difference is of that kind.
- The exact comparison holds on Windows x64, where the recordings were checked. On Linux and macOS the C library's
  `sin`, `cos` and `atan2` and ARM64's vector instructions round differently in the last bit, so there the animation,
  entity and collision-loop comparisons (`AnimationProbe`, `EntityTests`, `CollideLoopTests`) give every recorded
  number the tolerance of a `~` value (`ReferenceMaths` in `tests/Bolt.Tests`). Windows keeps the exact comparison.
- `Bolt.Blitz.SmokeTests` run the collision and pick programs again through the Blitz commands
  (`World3DCollisionTests`, `World3DPickTests`; the recordings are linked from `Bolt.Tests`), and with
  `BOLT_ORACLE=1` on real Blitz3D as well. One recorded scene (a freed entity read back) is expected to differ on
  purpose, and the test says how.

Two things to know when writing programs for the oracle: the program's output file follows `ChangeDir`, so a program
that changes directory must change back before it prints; and on the reference machine `CopyRect` from the back buffer
into a texture made without flag 256 leaves the texture black, so use 1+256 for such textures.

Two live comparisons depend on the machine: `World3DTextureTests.Animation_frames_CopyRect_and_Text_reach_texture_buffers`
and `Copies_keep_alpha_only_between_canvases_that_keep_it` read the alpha of pixels that `CopyRect` copied from the back
buffer into a texture with an alpha channel. Real Blitz3D printed `FF` there when the tests were recorded (2026-11-26) and
prints `00` on the same computer a day later (the desktop is now on another display and graphics adapter, the probable
cause, not proven: DirectDraw leaves that byte to the driver). Bolt gives `FF` and the recording keeps it (owner, 2026-11-27); the live comparison of these two tests leaves those alpha digits out.
