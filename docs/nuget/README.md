# Bolt3D

Bolt3D runs Blitz3D programs on .NET 10: the whole Blitz BASIC language, Blitz3D's 2D and 3D commands, sound, models
and Quake 3 levels, plus commands of its own for physics, shadows, water, camera effects and more. The engine
underneath can also be used from C#.

## The packages

| Package | What it is |
|---|---|
| `Bolt3D` | The engine: a window, 2D drawing, 3D scenes, models, textures, text and input on OpenGL |
| `Bolt3D.Audio` | Sound: WAV, MP3 and OGG through OpenAL Soft |
| `Bolt3D.Physics` | 3D physics (BepuPhysics) and 2D physics (Aether.Physics2D) |
| `Bolt3D.Video` | MPEG-1 movie decoding |
| `Bolt3D.Blitz` | The Blitz BASIC compiler and runtime |
| `Bolt3D.Cli` | The `bolt` command, as a .NET tool |

The namespaces and assemblies are `Bolt`, `Bolt.Audio`, and so on, without the "3D".

## The bolt command

```
dotnet tool install --global Bolt3D.Cli --prerelease
bolt run game.bb
```

`bolt check game.bb` compiles a program without running it. `bolt --help` lists the options.

## The engine from C#

```
dotnet add package Bolt3D --prerelease
```

```csharp
using Bolt;

using var window = new Window(1280, 720, "Hello");

while (window.IsOpen)
{
    if (window.Keyboard.WasPressed(Key.Escape)) window.Close();

    using var frame = window.BeginFrame(new Color(100, 149, 237));
}
```

Runs on Windows, macOS and Linux (x64 and Arm64). The documentation, the editor and the examples are at
https://github.com/bolt3d-engine/bolt3d.
