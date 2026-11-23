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

## System fonts

`Font.LoadSystem("Arial", 24, bold: true, italic: false)` loads an installed font by family name, or returns null when
the family is not installed. Case and surrounding spaces in the name are ignored. If the family lacks the requested
style (bold italic of a family that only has regular), the nearest style is used, preferring regular.
`SystemFonts.Find` returns the matching file and `SystemFonts.All` lists every installed face; `Font.Load(path, size,
faceIndex)` loads one face of a `.ttc` collection. The font folders are scanned once, on first use, reading only the
font headers (about 40 ms for 600 faces); unreadable files are skipped. Windows only for now: elsewhere nothing is found.
