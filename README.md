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
```

`Bolt.Tests` are unit tests and need no GPU. `Bolt.SmokeTests` open small windows on screen, draw with OpenGL 3.3
and read the pixels back, so they need a desktop session and a graphics driver.

## Checking against real Blitz3D

A Blitz3D 1.98 installation in `Original/Blitz3D` (git-ignored; or any folder named by the environment variable
`BOLT_BLITZ3D`) serves as an oracle for what a program prints. It has no standard output, so the oracle rewrites
`Print`, `Write` and `Input` to write to files, runs `blitzcc.exe` and returns the text:

```
dotnet run --project tools/BlitzOracle -- program.bb [input.txt]
```

It exits with 1 and prints Blitz3D's message on a compile error, on a runtime error dialog, or after a 20 s timeout.
Tests that need it are skipped when Blitz3D is not installed. The oracle only ever terminates processes it started itself, never others by name or window title.

Files pulled in with `Include` are not rewritten, so a `Print` inside one still opens a window. The program is sent to Blitz3D as Latin-1 (one byte per character), and its output is read back the same way.

Blitz3D switches Windows font smoothing off while a graphics program runs, so after every run the oracle puts that setting back if it changed (it never writes the registry).

## System fonts

`Font.LoadSystem("Arial", 24, bold: true, italic: false)` loads an installed font by family name, or returns null when
the family is not installed. Case and surrounding spaces in the name are ignored. If the family lacks the requested
style (bold italic of a family that only has regular), the nearest style is used, preferring regular.
`SystemFonts.Find` returns the matching file and `SystemFonts.All` lists every installed face; `Font.Load(path, size,
faceIndex)` loads one face of a `.ttc` collection. The font folders are scanned once, on first use, reading only the
font headers (about 40 ms for 600 faces); unreadable files are skipped. Windows only for now: elsewhere nothing is found.
