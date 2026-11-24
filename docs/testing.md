# Testing

## The test projects

| Project | What it tests | Needs |
|---|---|---|
| `tests/Bolt.Tests` | The engine's logic, without a GPU | nothing |
| `tests/Bolt.SmokeTests` | The engine on screen: windows, OpenGL drawing read back | a desktop session and a graphics driver |
| `tests/Bolt.Blitz.Tests` | The Blitz BASIC compiler, runtime and the `bolt` tool, without a window; the conformance programs | nothing (the corpus, fetched once, for the corpus tests) |
| `tests/Bolt.Blitz.SmokeTests` | Blitz programs in real windows: drawing, text, images, pixels, input, the tutorials, the demos, the examples bundled with Blitz3D, the `bolt` executable | a desktop session and a graphics driver |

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
| `BOLT_RELEASE=1` | Compile every conformance program in release mode (shows debug mode changes no output) |
| `BOLT_CORPUS_DIR` | The unpacked Blitz3D repository, instead of the copy fetched into `%LOCALAPPDATA%/Bolt/corpus` |
| `BOLT_PERF_TESTS=1` | Run the speed measurements and wall-clock limits, which are skipped otherwise (other load on the machine can fail them) |
| `BOLT_INPUT_TESTS=1` | Run the tests that move the real mouse pointer or post key messages to a test window |
| `BOLT_WRITE_CORPUS_REPORT=1` | Rewrite the reports in `docs/reports/` (`dotnet test tests/Bolt.Blitz.Tests`) |
| `BOLT_WRITE_COMMAND_TABLE=1` | Regenerate `src/Bolt.Blitz/Commands/blitz3d-commands.txt` from the corpus |
| `BOLT_TRACE=1` | The `bolt` tool prints the full .NET stack trace of an internal error |

## Real Blitz3D

The oracle (`dotnet run --project tools/BlitzOracle -- program.bb [input.txt]`) runs a program on a real Blitz3D 1.98
installation and prints what it printed. It only ever ends processes it started itself and restores Windows font
smoothing after a graphics program. Programs sent to it must open a window (`Graphics w,h,0,2`: in mode 0 Blitz3D goes
fullscreen and changes the desktop's resolution), stay small and end by themselves (no `WaitKey`, no endless loop).
Expected outputs in the smoke tests are only ever recorded from the oracle, never from Bolt.
