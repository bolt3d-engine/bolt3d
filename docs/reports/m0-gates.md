# M0 dependency gates

Machine: Windows 11, .NET SDK 10.0.202, NVIDIA GeForce RTX 5070 Ti Laptop GPU.
Spike: `spikes/SilkGate` (throwaway). Run: `dotnet run --project spikes/SilkGate`.

## Resolved package versions (src/Bolt)
| Package | Version |
|---|---|
| Silk.NET.Windowing | 2.23.0 |
| Silk.NET.Input | 2.23.0 |
| Silk.NET.OpenGL | 2.23.0 |
| StbImageSharp | 2.30.16 |
| StbTrueTypeSharp | 1.26.13 |

Spike-only: StbImageWriteSharp 1.16.7 (generates the sample BMP/PNG/JPG).

## Gate 1: Silk.NET - PASS
Unattended run (nobody pressed keys or moved the mouse), so pass was defined as: input context created, at least one keyboard and one mouse enumerated, event handlers attach without error. No key or mouse events were observed.
```
GL_VERSION: 3.3.0 NVIDIA 616.56
GL_RENDERER: NVIDIA GeForce RTX 5070 Ti Laptop GPU/PCIe/SSE2
[PASS] OpenGL 3.3 core: 3.3.0 NVIDIA 616.56
Keyboards=1 Mice=1 Gamepads=16 Joysticks=16
  keyboard: Silk.NET Keyboard (via GLFW)
  mouse: Silk.NET Mouse (via GLFW)
[PASS] Input context: keyboards=1, mice=1, gamepads=16
[PASS] Shared context texture: texture 1 created in hidden ctx, bound in visible ctx, size 2x2
[PASS] Clear red: 483 frames in 2s, read-back centre pixel RGBA=255,0,0,255
```
Notes:
- Red was verified by reading back the centre pixel, not by eye.
- "Gamepads=16" is Silk's GLFW backend listing all 16 joystick slots, not 16 connected pads. No gamepad name was printed, so none is actually connected. Do not treat `Gamepads.Count` as "connected"; check `IsConnected`.
- Shared context: hidden window created with `SharedContext = visibleWindow.GLContext`; texture made current-in-hidden, `glFinish`, then made current in visible and queried (size 2x2, no GL error).

## Gate 2: Stb - PASS
```
[PASS] Decode bmp: 8x4, 250 bytes encoded
[PASS] Decode png: 8x4, 84 bytes encoded
[PASS] Decode jpg: 8x4, 664 bytes encoded
[PASS] Bake TrueType: 95 glyphs into 512x512, rows used=87, non-zero pixels=13110, 'A' box=419,1-440,22
```
Font: C:/Windows/Fonts/arial.ttf, 32 px, ASCII 32..126, via `StbTrueType.stbtt_BakeFontBitmap`.

## Build
`dotnet build`: Build succeeded, 0 warnings, 0 errors.

## Samples (Task 11) - run unattended, not yet looked at
Each sample was run with `BOLT_CLOSE_AFTER_FRAMES=30` (`dotnet run --project samples/<Name>`). That environment
variable is a test hook inside `Window`: with a positive integer N it closes every window after N presented frames;
unset or any other value, it does nothing. The samples themselves contain no test code. Nobody has looked at them
yet: this shows only that each opens its window, runs 30 frames without an exception and exits with code 0, not that
it draws what its description says. Last run: after the final-review fixes (Bresenham lines, frame lifetime,
viewport, pacing, diagnostics checks).

| Sample | Frames | Exit code | Output |
|---|---|---|---|
| HelloWindow | 30 | 0 | none |
| Shapes | 30 | 0 | none |
| Sprite | 30 | 0 | none |
| Text | 30 | 0 | none |

Still to do by a person: run each without `BOLT_CLOSE_AFTER_FRAMES` and check it by eye (cornflower blue window and
Escape closes; every shape filled and outlined; ship moves with the arrows at 200 px/s and turns with Q/E; frame
rate and multi-line text visible).
