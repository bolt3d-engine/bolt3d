# Bolt

Bolt is a .NET game engine meant to be as easy as Raylib for 2D, with an equally easy 3D world on top, usable directly from C#.
The same engine is the base for a Blitz3D compiler whose Blitz BASIC programs run on it.

Status: `main` holds Milestone 5 (render to texture, mirrors and water, normal maps, shadows, camera effects,
instances: commands Blitz3D does not have) on top of Milestone 3 (loaded models, animation, collisions, picking,
terrain, sprites, planes, mirrors, cube maps and sound). Nothing has been pushed. Windows only: the Linux and macOS
work is on a branch of its own, not merged.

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

Disposing the frame presents it. More in `samples/`: `HelloWindow`, `Shapes`, `Sprite`, `Text`, `Pixels`, `Mesh3D` and `World3D` (3D)
(`dotnet run --project samples/Shapes`).

## Build and test

```
dotnet build
dotnet test tests/Bolt.Tests
dotnet test tests/Bolt.SmokeTests
dotnet test tests/Bolt.Audio.Tests
dotnet test tests/Bolt.Blitz.Tests
dotnet test tests/Bolt.Blitz.SmokeTests
dotnet test tests/Bolt.Ide.Tests
```

`Bolt.Tests` are unit tests and need no GPU. `Bolt.SmokeTests` open small windows on screen, draw with OpenGL 3.3
and read the pixels back, so they need a desktop session and a graphics driver. `Bolt.Audio.Tests` test the sound
library on a silent stand-in for the sound card. `Bolt.Blitz.Tests` test the Blitz BASIC compiler (see the environment
variables below). `Bolt.Blitz.SmokeTests` run Blitz programs in real windows (the `WindowHost`); with `BOLT_ORACLE=1`
the programs that print what they read back are also run on real Blitz3D and their outputs compared. No test makes a
sound unless `BOLT_AUDIO_TESTS=1` is set.

## Blitz BASIC on Bolt

Bolt can run programs written for Blitz3D, a BASIC for games from the early 2000s. The compiler in `src/Bolt.Blitz`
reads Blitz BASIC source and turns it into .NET code (expression trees) that runs at once, and the runtime puts the
program's window, drawing, text and input on the Bolt engine.

**What runs today:** the whole language (types, arrays, functions, `Goto`/`Gosub`, `Data`, banks, files, strings and
maths), the whole 2D command set (display and buffers, pixel-exact shapes, text and fonts with on-screen `Print` and
`Input`, images, masks and animation frames, pixel access, collisions, keyboard and mouse), debug mode (runtime
error lines, array bounds checks, a console debugger), and 3D scenes built in the program: `Graphics3D`, entities and
their hierarchy, cameras, lights, the primitives, meshes made and edited vertex by vertex, textures (including drawing
into them), brushes, fog, several viewports and wireframe; and, since Milestone 3, models loaded from `.x`, `.3ds`, `.b3d` and
`.md2` files (and `.obj` files and glTF 2.0 `.gltf` and `.glb` files, which real Blitz3D cannot read), animation (keyframes, bones, MD2 frames), Blitz3D's collisions and picking, terrain, sprites, planes,
mirrors, cube maps, and sound (WAV, MP3 and OGG, streamed music, 3D sound). Every number a program reads back is
Blitz3D's, within the last-digit variance described in the differences page.
**Since Milestone 5, Bolt also has commands of its own** that Blitz3D does not have, as building blocks a program
assembles: drawing a camera into a texture (`RenderCamera`, `RenderCubeMap`), mirror cameras and clip planes for
mirrors and water (`MirrorEntity`, `CameraClipPlane`, `SceneTexture`), normal, specular and distortion textures and
fresnel (`TextureRole`, `TextureDistortion`, `TextureFresnel`), plants that sway (`EntitySway`), shadows from
directional, spot and point lights (`LightShadows` and five more), camera effects (glow, blur, depth of field, colour
filter, wobble, god rays, edge smoothing, and your own from a GLSL file), many cheap copies of one mesh
(`CopyEntityInstance`), per-pixel lighting from inside a program (`LightingMode`) and `IsWindows`, `IsLinux`,
`IsMacOS`. A program that uses none of them is unchanged. All 53 are described, with their samples, in
[Commands Blitz3D does not have](docs/blitz-differences.md#commands-blitz3d-does-not-have).
All 25 basic tutorials bundled with Blitz3D run unchanged, and so do all 21 3D samples in `samples/mak` (the first
finish line of the project): from `primitives` and `flag` to `castle`, `xfighter`, `insectoids` and `dragon`.
Quake 3 BSP levels (`LoadBSP`, `BSPLighting`, `BSPAmbientLight`) load and draw with their lightmaps and collide as in
Blitz3D, checked on a real OpenArena level (`samples/blitz/level.bb`).
**What does not:** networking, `CallDLL`, tracker music, MIDI and CD audio. Programs that
use the missing commands still compile, and stop with a clear message (`Command 'CallDLL' is not implemented yet`) at
the first such call; the music that is not played is silent, with a warning in debug mode. The commands still missing
are listed in [`docs/reports/command-coverage.md`](docs/reports/command-coverage.md). What still behaves differently
from Blitz3D (always a window, fonts, error messages, invalid code Blitz3D tolerates, 3D pictures drawn by a modern
renderer, mirrors at half resolution, terrain always at full detail, sound through OpenAL) is in
[`docs/blitz-differences.md`](docs/blitz-differences.md).

### Running a program

```
dotnet run --project tools/Bolt.Cli -- run samples/blitz/bounce.bb
```

A program runs in its own folder, so it finds the files beside it. The `bolt` tool and its options (release mode, the
debugger, per-pixel lighting, the 3D compatibility switch, `--mute` for silence) are described in
[`docs/bolt-cli.md`](docs/bolt-cli.md).
Two demo programs written for this project are in `samples/blitz/`: `bounce.bb` (shapes, colours, text and timing)
and `sprites.bb` (a tiled background, an animated sprite following the mouse, masks, pixel-exact collisions, a loaded
font). Esc quits both.

Six short samples beside them show Bolt's own commands, one idea each (Esc quits):

| Sample | Shows | Commands |
|---|---|---|
| `monitor.bb` | A hidden camera follows a bouncing ball; its picture is shown on a monitor in the yard | `RenderCamera` |
| `mirror.bb` | A standing wall mirror in a wooden frame | `MirrorEntity`, `CameraClipPlane`, `RenderCamera`, `TextureCoords 2` |
| `lake.bb` | A lake: what is under the water, a reflection with fresnel, moving ripples | `SceneTexture`, `MirrorEntity`, `CameraClipPlane`, `RenderCamera`, `TextureFresnel`, `TextureRole` 1 and 3, `TextureDistortion` |
| `bumps.bb` | Two cobblestone boxes under a circling light, the right one with a normal map | `LightingMode`, `TextureRole 1` |
| `shadows.bb` | A turning sun, casting and receiving switched off per entity, a fence of instances | `LightShadows`, `EntityCastShadows`, `EntityReceiveShadows`, `CopyEntityInstance` |
| `effects.bb` | A colonnade; keys 1 to 7 switch on one of the seven built-in camera effects, 0 none | `CreateGlow` and the other effects, `AddCameraEffect`, `EffectEnable` |

**The island** (`samples/blitz/island`) puts them all together: a tour of a tropical island in seven stops (a cave
with torches and gold, a rum bottle, the cave's mouth, a palm forest, the shallows, a dive, the sea's mirror image).
`dotnet run --project tools/Bolt.Cli -- run samples/blitz/island/island.bb` plays the tour: 90 seconds through the
seven stops, with sound, then the program ends. Space switches to free flight (the mouse looks, W A S D move, Q and E
go down and up, Shift is faster) and back to the tour; Esc ends. Add `--mute` for silence. Other ways to run it
(`-- small`, `-- still`, `-- sweep`, `-- path`, `-- bench`) are in
[`docs/bolt-cli.md`](docs/bolt-cli.md#bolts-own-commands-the-samples). Its media come from OpenGameArt.org under CC0
and CC-BY, credited in
[`samples/blitz/island/CREDITS.md`](samples/blitz/island/CREDITS.md).

**A Quake 3 level** (`samples/blitz/level.bb`) glides through OpenArena's `oa_dm1` with Blitz3D's own
`LoadBSP`, `BSPLighting` and `BSPAmbientLight` (Space switches the lightmaps; Esc quits). The level and its textures in
`samples/blitz/level/` are not under Bolt's Apache 2.0 licence: they are the OpenArena Team's, under the GPL (version 2 or later), credited in
[`samples/blitz/level/CREDITS.md`](samples/blitz/level/CREDITS.md) with the GPL's text beside them; whoever passes that
folder on keeps the licence and the notice with it.

**The dancing shark** (`samples/blitz/shark`) is a short demo: a hammerhead shark, loaded from an `.obj` file, dances
to music on a floor of coloured tiles, its tail bent with `VertexCoords`, everything on the music's beat. Esc ends;
add `--mute` for silence. The model (CC0) and the music (CC-BY) come from OpenGameArt.org, credited in
[`samples/blitz/shark/CREDITS.md`](samples/blitz/shark/CREDITS.md).

**Five whole games** are in `samples/blitz/games/`, each with an intro, menus, settings, saved progress, music, credits
and a self-test mode, and each in the IDE's examples pane under Games:

| Game | What it is |
|---|---|
| [Nimbus Roll](samples/blitz/games/nimbus-roll/README.md) | A physics ball through ten labyrinths floating above the clouds |
| [Emberwall](samples/blitz/games/emberwall/README.md) | Tower defence: the fire mage against the Witch King's army in ten battles, with physics enemies |
| [TENSILE](samples/blitz/games/tensile/README.md) | A first-person physics puzzle demo in three chambers, with a tether to climb and swing on |
| [Cargo Hill](samples/blitz/games/cargo-hill/README.md) | A springy cart delivers fragile cargo over 2D hills in eight levels; Bolt's 2D physics |
| [Dustline](samples/blitz/games/dustline/README.md) | A colony economy on a random planet: monorail lines, domes and mines, a rocket every day and wages to pay; Kenney's Space Kit in 3D |

Run one with, for example, `dotnet run --project tools/Bolt.Cli -- run samples/blitz/games/emberwall/main.bb
--release`. Their media come from OpenGameArt.org and Kenney.nl under CC0, CC-BY and CC-BY-SA, credited in each game's own
`CREDITS.md`.

### The IDE: Bolt3D

Bolt3D and Bolt are the same project: Bolt3D is the name of the application, Bolt the short name the command and the
code use.

Bolt3D (`tools/Bolt.Ide`) is a window for writing and running Blitz programs: an editor with completion and parameter
hints, errors underlined as you type, the project's folder as a tree (drop pictures and sounds in, drag them into the
program), help for the word at the caret (F1) in a pane of the same window, built-in
tutorials, examples and demos that open with a click, and Run (F5) with the program's output beside the code. It never
opens a web browser.

The command reference in the help has a page for every command. Every command Bolt has comes with an example, most with a Run button, and the index lists the commands by category. See the [report](docs/reports/command-reference.md).

The examples pane has six tutorials, 28 examples and the island demo. Ten of the examples are older (bounce, sprites, monitor, mirror, lake, bumps, shadows, effects, physics2d, physics3d); 18 are topic examples (input, text, pixels, timing, files, banks, entities, mesh, camera, lights, collisions, picking, sound, 3D sound, animation, particles, textures, terrain). Their media come from OpenGameArt.org; the credits are in [`samples/blitz/CREDITS.md`](samples/blitz/CREDITS.md) and the media notice is [`samples/blitz/MEDIA-LICENCE.md`](samples/blitz/MEDIA-LICENCE.md). See the [report](docs/reports/examples.md).

```
dotnet run --project tools/Bolt.Ide
```

The window, the keys and how help pages, examples and tutorials are added are in [`docs/ide.md`](docs/ide.md).

### Running the Blitz3D tutorials

The tutorials, like every other program bundled with Blitz3D, come from the open-source Blitz3D repository at a pinned
commit. The tests fetch it once into `%LOCALAPPDATA%/Bolt/corpus/<commit>` (or use the folder named by
`BOLT_CORPUS_DIR`). Run one from there, for example:

```
dotnet run --project tools/Bolt.Cli -- run "%LOCALAPPDATA%/Bolt/corpus/6beb288cb5962393684a59a4a44ac11524894939/_release/tutorials/basic_tuts/counter.bb"
```

`dotnet test tests/Bolt.Blitz.SmokeTests --filter "FullyQualifiedName~TutorialTests"` runs all 25 in windows, with
the keys, clicks and answers they wait for typed in by the test, in about ten seconds.

The 3D samples are in `_release/samples/mak` of the same folder. All but `multicam` start with a mode picker
(`start.bb`): press Return to begin, Esc to quit. `collide` and `xfighter` first ask a question in the window.

```
dotnet run --project tools/Bolt.Cli -- run "%LOCALAPPDATA%/Bolt/corpus/6beb288cb5962393684a59a4a44ac11524894939/_release/samples/mak/flag/flag.bb"
```

`dotnet test tests/Bolt.Blitz.SmokeTests --filter "FullyQualifiedName~MakProgramsTests"` runs all 21, muted, and
saves a picture of each; the pictures are also in [`docs/reports/m3-pictures/`](docs/reports/m3-pictures/), described
in [`docs/reports/m3.md`](docs/reports/m3.md) with frame times and draw calls.

### How correctness is checked

Blitz3D's behaviour is the reference: a real Blitz3D 1.98 installation (in `Original/Blitz3D`, git-ignored) runs the
same test programs as Bolt, through the oracle tool (`dotnet run --project tools/BlitzOracle -- program.bb
[input.txt]`), and the outputs, including pixels read back, text metrics and every 3D number a program prints, must be
equal. 3D pictures are not compared with Blitz3D's: they are checked against pictures of Bolt's own, recorded once and
looked at (`BOLT_RECORD_BASELINES=1` records them again). Without the switches below the tests run on Bolt alone,
against outputs recorded from Blitz3D.

| Variable | Effect |
|---|---|
| `BOLT_ORACLE=1` | Also run the conformance programs (`Bolt.Blitz.Tests`) and the drawing, text, image and pixel programs (`Bolt.Blitz.SmokeTests`) on real Blitz3D and compare |
| `BOLT_BLITZ3D` | The Blitz3D folder, instead of `Original/Blitz3D` |
| `BOLT_RECORD_ORACLE=1` | Rewrite the recorded Blitz3D outputs of the smoke tests from the oracle |
| `BOLT_RECORD_BASELINES=1` | Record the picture baselines (engine and Blitz 3D scenes) instead of comparing with them |
| `BOLT_RELEASE=1` | Compile every conformance program in release mode (shows debug mode changes no output) |
| `BOLT_CORPUS_DIR` | The unpacked Blitz3D repository, instead of the copy fetched into `%LOCALAPPDATA%/Bolt/corpus` |
| `BOLT_WRITE_CORPUS_REPORT=1` | Rewrite the reports in `docs/reports/` (`dotnet test tests/Bolt.Blitz.Tests`) |
| `BOLT_WRITE_COMMAND_TABLE=1` | Regenerate `src/Bolt.Blitz/Commands/blitz3d-commands.txt` from the corpus |
| `BOLT_PERF_TESTS=1` | Run the speed measurements and wall-clock limits, which are skipped otherwise |
| `BOLT_NO_WINDOW_TESTS=1` | Skip the two tests of `Bolt.Ide.Tests` that start a program in a small window for a moment |
| `BOLT_INPUT_TESTS=1` | Run the tests that move the real mouse pointer or post key messages to a test window |
| `BOLT_AUDIO_TESTS=1` | Let the tests use the real sound device: runs the few audible tests of `Bolt.Audio.Tests`, which are skipped otherwise |
| `BOLT_TRACE=1` | The `bolt` tool prints the full stack trace of an internal error |

The oracle only ever ends processes it started itself, restores Windows font smoothing after a graphics program, and
is only sent graphics programs that open a window (`Graphics w,h,0,2`, or `Graphics3D w,h,0,2`): in mode 0 Blitz3D
goes fullscreen.
[`docs/testing.md`](docs/testing.md) describes the test projects, the on-screen tests (do not move the mouse over a
test window or press Esc while they run) and these switches.

### Reports and designs

- `docs/reports/`: command coverage (by category, and the commands still missing), how much of the bundled corpus
  parses and compiles, speed and sprite-batching measurements, the 3D commands in and out of scope
  (`m2-command-scope.md`), and draw calls and frame times of the 3D samples (`m2-3d.md`). For Milestone 5: what was
  built and how it differs from its design (`m5.md`), the names of Bolt's own commands checked against Blitz3D's
  (`m5-command-names.md`) and the island's assets (`m5-island-assets.md`).
- `docs/superpowers/specs/`: the designs; `docs/superpowers/plans/`: the plans each milestone was built from.

## System fonts

`Font.LoadSystem("Arial", 24, bold: true, italic: false)` loads an installed font by family name, or returns null when
the family is not installed. Case and surrounding spaces in the name are ignored. If the family lacks the requested
style (bold italic of a family that only has regular), the nearest style is used, preferring regular.
`SystemFonts.Find` returns the matching file and `SystemFonts.All` lists every installed face; `Font.Load(path, size,
faceIndex)` loads one face of a `.ttc` collection. The font folders are scanned once, on first use, reading only the
font headers (about 40 ms for 600 faces); unreadable files are skipped. Windows only for now: elsewhere nothing is found.

## Engine API added in Milestone 1

These parts of the engine came with the Blitz BASIC runtime but are general: nothing in them is specific to Blitz.

**Input events.** Besides the polled state (`IsDown`, `WasPressed`), `window.Keyboard` raises `KeyPressed`, `KeyReleased`
and `CharTyped` (the characters the user's keyboard layout types), and `window.Mouse` raises `ButtonPressed`,
`ButtonReleased` and `Scrolled`, each in the order it happened, so two presses between two steps are not merged. The
events are raised on the window's thread while it processes events: in `window.PumpEvents()` (which also advances the
"pressed this step" state without presenting anything), at the end of a frame, and inside `SetClientSize`, `Center` and
`IsVisible`. A handler may throw: the exception is kept, the other handlers and events still run, and the first one is
rethrown from the next `PumpEvents` or frame end. The same holds for `Window.Resized`.

**Timing.** `Timing.WaitUntil(timestamp)` and `Timing.Wait(duration)` wait accurately without keeping a core busy (a
high-resolution timer on Windows 10 1803 and later, else `Thread.Sleep` followed by a short spin). `window.TargetFps`
uses them.

**Window placement and content scale.** `new Window(w, h, title, visible: false)` creates the window hidden, so it can be
sized and placed before `IsVisible = true`. `SetClientSize(width, height)` sets the client area in physical pixels on
every platform, and `Center()` puts the window in the middle of its monitor. `ContentScale` is how much the desktop
scales content (1.5 at 150 %), read from GLFW when asked; lay a window out in logical pixels by passing the logical size
times `ContentScale` to `SetClientSize`. `CancelClose()` keeps the window open after the user's close request.

**Cursor.** `window.CursorVisible` shows or hides the pointer over the window; `window.SetMousePosition(position)` moves
it (physical pixels, origin top-left) and `Mouse.Position` reports the new position at once.

**Drawing.** `frame.Flush()` sends the batched drawing to the GPU now (call it before disposing a texture the frame has
drawn with). `frame.DrawCalls` and `frame.QuadsDrawn` count what the frame has sent and queued, for measuring batching.
`frame.DrawGlyph(font, c, x, y, color)` draws one character at whole pixels, and `font.GetMetrics(c)` gives its
whole-pixel `Advance`, `Left` and `Right`, for laying text out yourself. For a character the font lacks, those two use
the font's own missing glyph, while `DrawText` and `MeasureText` use the glyph of `?`.

**Pixel read-back.** `frame.ReadPixels(x, y, width, height, destination)` reads a rectangle of the current
target (the window when none is set), and `renderTarget.ReadPixels()` reads a whole render target; the rows come top row
first. Reading waits for the GPU, so avoid it every frame.

**Fonts.** `Font.Load(path, size, faceIndex, monochrome)` loads a TrueType file at a pixel height (above 0, up to 2048);
`monochrome: true` gives hard-edged, unblurred text. `Font.LoadForCellHeight(path, cellHeight)` sizes it the way Windows
sizes a font asked for by cell height (VDMX and hdmx tables, whole-pixel advances), and `Font.LoadBitmapFont(path,
cellHeight)` loads a Windows bitmap font (`.fon`). `Font.LoadSystem` and `Font.LoadSystemForCellHeight` do the same for
an installed family and return null when it is not installed or cannot be baked. A font is baked into one atlas texture;
one that does not fit the device's `Texture.MaxSize` throws `InvalidDataException` (load it smaller). Every font has
whole-pixel `CellHeight`, `Ascent`, `UnderlineTop` and `UnderlineThickness`.

**Textures.** `Texture.LoadPixels(path, out width, out height)` decodes a BMP, PNG or JPG into pixels without a texture
or a window, and the overload with `maxSide` and `maxPixels` refuses an oversized file from its header before decoding.
`Texture.ReadSize(path)` reads the declared size alone. `Texture.MaxSize` is the largest texture side the GPU allows (it
needs a window to have been created).

**Engine tests.** `dotnet test tests/Bolt.Tests` runs without a window. Wall-clock assertions run only with
`BOLT_PERF_TESTS=1`. In `tests/Bolt.SmokeTests`, the tests that move the real mouse pointer or post key messages run only
with `BOLT_INPUT_TESTS=1`, and the system-font tests are skipped, with the family named, where it is not installed.

## Engine API added in Milestone 2

**Draw layer.** `RenderTarget.Create(width, height, depth, samples)` makes a multisampled target (2, 4 or 8 samples,
lowered to what the GPU supports) for antialiased edges; it is drawn into like any target but has no texture, so copy it
out with `frame.Blit(source, sourceRect, destination, destinationRect)`, which copies colour between render targets and
the window (null), resolving a multisampled source. Rectangles touching a multisampled target must be the same size;
plain-to-plain copies may stretch (nearest pixel); a target cannot be copied onto itself.
`geometry.ReadVertices<T>(destination)` and `geometry.ReadIndices(destination)` read a geometry's data back from the GPU
(inside or outside a frame; it waits for the GPU, so not every frame).
On OpenGL ES a multisampled target cannot be the destination of a blit, and a resolve needs the source and destination
rectangles at the same position as well as the same size; the portable pattern is to seed a multisampled target by
drawing the other target's texture into it as a quad, and to resolve into a plain target at the same rectangle. On
desktop OpenGL both sides of a blit must have the same pixel format when either is multisampled (the window and engine
targets are both RGBA8). `renderTarget.Samples` is the requested count after clamping to the device limit; the driver may
allocate more.
`frame.Target` is the render target being drawn into (null for the window). `Diagnostics.LiveGraphicsResources` counts
GPU resources created and not yet freed (textures, targets, shaders, geometry and so meshes): a number that keeps
growing frame after frame is a leak.

## Engine API added in Milestone 3

These are the lower layers' parts of the scene features described further down; they can be used on their own.

**Cube textures.** `CubeTexture.Create(size, mipmaps)` is a texture of six square faces (`CubeFace.Left`, `Forward`,
`Right`, `Backward`, `Up`, `Down`, numbered as Blitz3D's `SetCubeFace`), filled with `SetPixels(face, pixels)` and
read with `ReadPixels(face)`. `RenderTarget.CreateCubeFace(cube, face, depth: true)` draws into one face, and
`CubeTexture.GetFaceView(face)` is the rotation of a camera whose picture is that face. Edges between faces are filtered
seamlessly. A raw shader samples a cube with the functions in `CubeTexture.GlslLookup`, passing cubes to `Frame.Draw` in
its `cubeTextures` list.

**Cube layers, skinning and morphing in the mesh layer.** A `TextureLayer` can hold a `Cube` instead of a `Texture`,
looked up per pixel by its `CubeMode` (`Reflection`, `Normal`, `Refraction`). `Mesh.CreateSkinned(vertices, weights,
indices)` makes a mesh whose vertices follow up to four bones each (`BoneWeights`), and
`frame.DrawMesh(..., bones: matrices)` draws it with the bones' current matrices (at most `Mesh.MaxBones`, 128;
`Mesh.MaxBonesOnThisDevice` says how many the graphics card has room for). `Mesh.CreateMorphed(vertices, second,
indices)` gives each vertex a second position and normal (`MorphTarget`), and `DrawMesh(..., morph: t)` draws the blend
between the two. `camera.Mirrored` flips which faces are culled, for drawing a reflected view.

## Engine API added in Milestone 5

Each Blitz command of Milestone 5 is a thin layer over a C# property or method, usable from C# alone.

**Draw layer.** Render targets with a depth texture you can sample (`RenderTarget.DepthTexture`), texture formats
beside RGBA8 (`TextureFormat`), polygon offset and colour mask in `RenderState` (for depth-only passes), instanced
drawing (`InstanceBuffer`, `frame.DrawMeshInstanced`), a full-screen pass (`frame.DrawFullScreen`), `frame.BlitDepth`,
and `ShaderPrelude`, the one place the `#version` line and precision statements come from.

**World layer.**

- Rendering: `camera.RenderTo(frame, texture, textureFrame)` draws a camera into a texture; `world.SceneTexture` is
  the picture behind the surface being drawn; `camera.ClipSurface` draws nothing below an entity's XZ plane;
  `world.Lighting` switches per-pixel lighting.
- Placing: `entity.MirrorOf(source, plane)` (false when there is no mirror image) and `entity.Move(x, y, z, origin)`.
- Textures: `texture.Role` (`TextureRole.Color`, `NormalMap`, `SpecularMap`, `Distortion`), `Distortion`, `Fresnel`
  (`(facing, power)` or null) and `CoordSource` (`TextureCoordSource.Uv0`, `Uv1`, `Screen`, `WorldTop`);
  `model.Sway` as `(amount, speed)`.
- Shadows: `light.Shadows`, `ShadowSize`, `ShadowSoftness`, `ShadowDistance`; `entity.CastsShadows`,
  `ReceivesShadows`; `world.ShadowMapsRendered` and `world.DrawCallsLastRender` for measuring.
- Camera effects: `camera.Effects`, an ordered list of `Effect`s, each with `Enabled`: the classes `Glow`, `Blur`,
  `DepthOfField`, `ColorFilter`, `Wobble`, `GodRays` and `EdgeSmoothing` with typed properties, and `CustomEffect`
  (`CustomEffect.Load(path, out error)` or `FromSource`, then `SetFloat`, `SetVector`, `SetColor`, `SetTexture`).
- Instances: `entity.CopyInstance(parent)`.

The rules, limits and defaults are those of the Blitz commands, described in
[`docs/blitz-differences.md`](docs/blitz-differences.md#commands-blitz3d-does-not-have), and in each member's XML
documentation.

## 3D: the mesh layer

The mesh layer draws lit, textured triangles with Blitz3D's lighting and texturing formulas, computed on the GPU. It is
small on purpose: you give it meshes, materials, a camera and lights, and it draws them. `samples/Mesh3D` is a spinning
textured cube and a sphere under a moving light (`dotnet run --project samples/Mesh3D`; L switches per-pixel lighting, W
wireframe, A antialiasing).

**Conventions.** Left-handed: X right, Y up, Z into the screen. Front faces are clockwise as the camera sees them; back
faces are not drawn unless the material is `TwoSided`. Angles are degrees. Vectors and matrices are `System.Numerics`
(row vectors, so a world matrix is built as scale, then rotation, then translation, left to right).

**Vertices and meshes.** A `Vertex3D` has a position, a normal, a colour and two sets of texture coordinates. A `Mesh`
is vertices plus three indices per triangle, kept on the GPU:

```csharp
Vertex3D V(float x, float y, float u, float v) => new() { Position = new(x, y, 2), Normal = new(0, 0, -1), Color = Color.White, TexCoord0 = new(u, v) };
using var quad = Mesh.Create([V(-1, 1, 0, 0), V(1, 1, 1, 0), V(1, -1, 1, 1), V(-1, -1, 0, 1)], [0u, 1u, 2u, 2u, 3u, 0u]);
```

That quad, two units in front of a camera at the origin, faces it (its normal points at the camera, and its triangles run clockwise). Pass
`dynamic: true` to `Mesh.Create` for a mesh you change often, and call `mesh.Update(vertices, indices)` to replace its
contents. A mesh is a shape only; the vertices are not kept in main memory, so keep your own copy if you want to edit.

**Materials and effects.** A `Material` is everything about looks except shape: `Color`, `Alpha`, `Shininess` (0 for no
highlight), a `Blend` (`Replace`, `Alpha`, `Multiply`, `Add`) and `Effects`, which can be combined: `FullBright` (no
lighting), `VertexColor` (use the vertices' colours and alphas instead of the material's), `FlatShaded`, `NoFog`,
`TwoSided` and `VertexAlpha` (blend the surface; as in Blitz3D the vertices' alphas are read only together with
`VertexColor`, the usual FX 34). A material
that must be blended (`material.IsTransparent`) has to be drawn after the opaque ones: the layer does not sort for you.

**Texture layers.** `material.Layers` holds up to 8 `TextureLayer`s, applied in order. Each has a `Texture`, a `Blend`
that says how it combines with what the earlier layers made (`Multiply`, the default, `Add`, `Alpha` which mixes by the
texel's alpha, `Dot3` for bump maps, `Multiply2x`, or `None` to skip it), a `CoordSet` (0 or 1), and `Scale`, `Offset` and
`RotationDegrees` that move the texture on the surface. `SphereMap` takes the coordinates from the normal instead, for
fake reflections; `Masked` cuts out texels by alpha. Set the texture's `Filter`, `Wrap` and `GenerateMipmaps()` yourself:
a repeating, mipmapped texture is `texture.Filter = TextureFilter.Linear; texture.Wrap = TextureWrap.Repeat;
texture.GenerateMipmaps();`.

**Cameras.** A `Camera` has a `View` matrix (the inverse of where it stands: a camera at (0, 0, -6) looking along +Z has
`Matrix4x4.CreateTranslation(0, 0, 6)`), a `Projection` (`Perspective`, `Orthographic`, or `None`, which draws nothing),
`Zoom` (1 is a 90 degree view across; bigger is narrower), `Near` and `Far` (the range that is drawn), a `Viewport`
rectangle on the target (null for all of it, so two cameras can share the screen), and linear fog (`Fog`, `FogColor`,
`FogNear`, `FogFar`).

**Lights and scene settings.** `SceneSettings` holds the `Ambient` colour and a list of `Light`s. A light is
`Directional` (a `Direction`, no position, no falloff), `Point` (a `Position` and a `Range` that scales how fast it fades;
it never cuts off) or `Spot` (position and direction, plus the `InnerConeDegrees` lit fully and the `OuterConeDegrees`
beyond which it gives nothing). `Lighting` is `PerVertex` (the default, like Blitz3D) or `PerPixel` (the same formulas,
smoother highlights). `MaxLights` limits how many are used (the first ones in the list; at most 32), and `Wireframe`
draws triangle edges instead of surfaces.

Colours that light things are floats underneath: `light.Rgb`, `material.Rgb` and `scene.AmbientRgb` (1 is full) take any
value, and only the final lit colour is clamped. A light of `new Vector3(2, 2, 2)` lights a surface twice as brightly, and
a light with a negative colour takes light away, a "dark light". The `Color` properties are the same values in 8 bits:
setting one sets the float, reading one clamps it to 0..255.

**Drawing.** `frame.DrawMesh(mesh, material, world, camera, scene)` draws one mesh with one draw call. 2D before and after
works as usual, since the frame is one stream of drawing: draw 2D, call `frame.ClearDepth()` (so the 3D starts with a fresh depth buffer), draw the meshes, then draw 2D text or a heads-up display on top. `Mesh3D` does exactly that:
a band before the 3D and the key help after it.

**Antialiasing.** Edges are smoothed by drawing into a multisampled target and copying it back:

```csharp
var all = new Rect(0, 0, width, height);
using var multisampled = RenderTarget.Create(width, height, depth: true, samples: 4);
using var plain = RenderTarget.Create(width, height);

frame.SetTarget(plain);
frame.Clear(Color.Black);                             // it still holds the last frame otherwise
// ... draw the 2D that goes underneath ...
frame.SetTarget(multisampled);
frame.DrawTexture(plain.Texture, all, all);           // seed the multisampled target from the plain one
frame.ClearDepth();
frame.DrawMesh(mesh, material, world, camera, scene);
frame.Blit(multisampled, all, plain, all);            // resolve: the samples are averaged
frame.SetTarget(null);
frame.Blit(plain, all, null, all);                    // to the window
```

(The rectangles must match in size and position for a multisampled side; see "Draw layer" above.) In a real program
create the targets once, not every frame.

**What the layer does not do.** There is no scene graph: you keep the transforms and call `DrawMesh` for each mesh
yourself; entities, parents and children come with the world layer, which is next. It does not load models, and does
not make shadow maps (it darkens by maps the world layer makes, `SceneSettings.Shadows`). It does not sort or cull for you either, and it makes no promise to look pixel for pixel like Blitz3D, only to
use its formulas.

## 3D: the world layer

The namespace `Bolt.Scene` is Blitz3D's scene model as C# objects on top of the mesh layer: a `World` of entities (pivots, models,
cameras, lights) in parent-child trees, models made of surfaces with brushes and textures, Blitz3D's primitives, and its
exact maths for everything a program can read back (positions, angles, projected points). Everything but drawing works
without a window. `samples/World3D` is four primitives circling on a spinning pivot, a textured floor and crate in a
glass ball, three kinds of light and a map camera in the corner (`dotnet run --project samples/World3D`; L switches
per-pixel lighting, W wireframe, A antialiasing).

```csharp
using Bolt.Scene;

using var window = new Window(800, 600, "World");
using var world = new World();                 // disposed before the window: frees its GPU objects
var camera = world.CreateCamera();             // fills the target, as no default viewport was set
camera.SetPosition(0, 2, -6);
camera.PointAt(Vector3.Zero);
var cube = world.CreateCube();
cube.Color = new Color(255, 128, 0);
world.CreateLight();                           // directional, shining along +Z
while (window.IsOpen)
{
    cube.Turn(0, 90 * window.DeltaTime, 0);    // degrees
    using var frame = window.BeginFrame(Color.Black);
    world.Render(frame);                       // 2D before and after works as usual
}
```

**Entities and hierarchy.** Every `Create...` method takes an optional parent. A child moves, turns and scales with
its parent: `SetPosition`, `SetRotation` (pitch, yaw, roll in degrees) and `SetScale` are relative to the parent unless
you pass `global: true`, `Move` goes along the entity's own axes, `Translate` along the world's, `Turn` adds to the
rotation, and `PointAt` turns an entity to face a point or another entity. `SetParent(newParent)` re-parents, keeping
the global position unless told otherwise. `Hidden` hides an entity and its children, `Copy()` copies one (a model's
copy shares its mesh), and `Free()` frees it and everything under it. `Entity.TFormPoint`, `TFormVector` and
`TFormNormal` move points between entities' spaces. A `Pivot` is an entity with no shape, for grouping and turning
things together:

```csharp
var spinner = world.CreatePivot();
var moon = world.CreateSphere(16, spinner);
moon.SetPosition(3, 0, 0);
// each frame: spinner.Turn(0, 1, 0) carries the moon round
```

**Primitives and hand-built meshes.** `CreateCube`, `CreateSphere(segments)`, `CreateCylinder(segments, solid)` and
`CreateCone(segments, solid)` give Blitz3D's meshes, vertex for vertex. For your own, `CreateModel()` gives an empty
model; add a surface, vertices and clockwise triangles, then normals:

```csharp
var model = world.CreateModel();
var surface = model.CreateSurface();
surface.AddVertex(-1, 1, 0, 0, 0); surface.AddVertex(1, 1, 0, 1, 0); surface.AddVertex(1, -1, 0, 1, 1);
surface.AddTriangle(0, 1, 2);
MeshOps.UpdateNormals(model);
```

`MeshOps` has the mesh-wide operations (`Scale`, `Rotate`, `Position`, `Fit`, `Flip`, `AddMesh`, `CopyMesh`,
`LightMesh`, `Width`/`Height`/`Depth`, `MeshesIntersect`). A surface can be edited at any time
(`SetCoords`, `SetColor`, `SetTexCoords`...); the next render picks the change up.

**Brushes and textures.** A model's look is its brush: `Color`, `Alpha`, `Shininess`, `Blend` (`Alpha`, `Multiply`,
`Add`) and `Effects` (`FullBright`, `VertexColor`, `FlatShaded`, `NoFog`, `TwoSided`, `VertexAlpha`) set it directly,
and a `Brush` painted on a surface (`surface.Paint(brush)`) or a whole model (`model.Paint(brush)`) sets several at once;
the surface's and the entity's brushes combine as in Blitz3D (colours multiply, the entity's textures win). As in the
mesh layer, `Rgb` is the colour as a `Vector3` that may go above 1 (`EntityColor 400,...` brightens) and `Color` the same
in 8 bits. Textures come from `WorldTexture.Load(path, flags)` or
`WorldTexture.Create(width, height, flags)` (then `texture.SetPixels(frame, pixels)`), go into a layer with
`model.SetTexture(texture, frame, layer)` or `brush.SetTexture`, and carry their own `Blend`, `Scale`, `Position` and
`RotationDegrees`. The flags are Blitz3D's, as the `TextureFlags` enum (`Alpha`, `Masked`, `ClampU`, `SphereMap`...). A texture
lives while anything uses it: `texture.Free()` drops your handle only.

**Cameras and viewports.** A camera draws into its `Viewport` on the target. One whose viewport was never set (and
none set with `world.SetDefaultViewport`) fills whatever target it is rendered into. `SetViewport(x, y, w, h)` gives
split screens and picture-in-picture; cameras are drawn by `Order`, highest first, then in creation order. Each has
`Zoom` (1 is 90 degrees across), `Near`/`Far`, `Projection` (`Perspective`, `Orthographic`, `None`), clear switches
(`ClearColorEnabled`, `ClearDepthEnabled`) and colour (`ClearColor`, or `ClearRgb` as floats) and linear fog (`Fog`,
`FogColor` or `FogRgb`, `FogNear`, `FogFar`). `camera.Project(point)` gives where a point lands in pixels (null behind the camera) and
`camera.IsInView(entity)` whether an entity is in sight.

**Lights.** `CreateLight(LightKind.Directional | Point | Spot)`: a light shines along its own +Z axis, so turn it to
aim it (`SetRotation(90, 0, 0)` shines down). Point and spot lights fade as `Range` / distance, and
`SetConeAngles(inner, outer)` shapes a spot. `Color` sets the colour in 8 bits; `Rgb` is the same as a `Vector3` that
may go above 1 (a light brighter than full) or below 0 (a light that darkens). `world.Ambient` (or `world.AmbientRgb`)
is the ambient light.

**Draw order.** For each camera: entities with `Order` above 0 first (highest first, without depth testing, so later
ones cover them), then opaque surfaces, then transparent ones (alpha below 1, an alpha texture, `Alpha`/`Add`/`Multiply`
blends) from far to near, then entities with `Order` below 0 (on top of everything). Within one model the surfaces go
last first, as in Blitz3D.

**Tweening.** For a smooth picture at a fixed update rate, call `world.Capture()` after each update and
`world.Render(frame, tween)` with `tween` between 0 (as captured) and 1 (as now): positions, rotations, scales and
alpha are interpolated.

**Rendering, lighting and antialiasing.** `world.Render(frame, tween)` draws into the frame's current target (the
window or a render target, which needs depth); 2D drawn before stays where a camera does not clear colour, and 2D drawn
after lands on top. `world.Lighting` is `PerVertex` (default, like Blitz3D) or `PerPixel` (same formulas, smoother),
`world.Wireframe` draws edges, and `world.TrianglesRendered` reports the last render. Each surface gets one engine mesh,
shared by copies of the model and rebuilt when the surface changes. `world.ReleaseGraphics()` frees the GPU objects
(they come back on the next render), for example before the window changes; at shutdown, dispose the world before the
window: `Dispose`, like `world.Clear()`, frees every entity and every GPU object the world made.

`world.Antialias = true` draws the whole render into one 4-sample target and copies it back, so cameras share depth
as they do without it. Into a render target, the target's pixels are copied in first, so 2D drawn before stays. The
window has no texture to copy from: a render there is antialiased only when every camera clears colour, and drawn
without antialiasing otherwise. An antialiased render starts with a cleared depth buffer.

**Compatibility settings.** Two things Blitz3D did for its hardware are settings here, off by default: `world.MaxLights`
(32; Blitz3D used the first 8) and power-of-two texture sizes (`WorldTexture.Load(path, flags, powerOfTwo: true)` and
`WorldTexture.Create(width, height, flags, frames, powerOfTwo: true)` stretch a texture up to power-of-two sides, as
Blitz3D did). The Blitz layer turns both on in its compatibility mode. World textures are always mipmapped and linear,
with anisotropic filtering 8 where the GPU has it, and repeat unless a clamp flag says otherwise.

**Updating.** `world.Update(elapsed)` (1 by default) is Blitz3D's `UpdateWorld`: it goes through the entities that
are not hidden, in tree order, and for each one advances its animation, then runs its collisions, then works out its
`Velocity` from how far it moved. Call it once per step, before `Capture` and `Render`.

## 3D: models, animation, collisions and the rest

Milestone 3 added the rest of what Blitz3D games are made of to `Bolt.Scene`. Everything below works as Blitz3D does,
number for number (the details are in [`docs/blitz-differences.md`](docs/blitz-differences.md)), and everything but
drawing works without a window.

**Loading models.** `ModelLoader` (namespace `Bolt.Scene.Loading`) reads `.x` (text and binary), `.3ds` and `.b3d`
files with Bolt's own loaders, so a model has the same entities, names, surfaces and counts as in Blitz3D. It also reads
Wavefront `.obj` files with their `.mtl` materials, a Bolt addition (Blitz3D returns 0 for them): the model comes out
unmirrored and with its texture the right way up, through a default loader matrix for `"obj"` that mirrors Z. `Load`
merges the whole file into one model, as `LoadMesh`; `LoadAnimated` keeps the file's tree of entities, with its
animation on the root, as `LoadAnimMesh`. Both return null for a file that is missing or cannot be read. Textures are
looked for next to the model. `world.SetLoaderMatrix("x", matrix)` turns or mirrors every model loaded afterwards
from files with that extension (lower case, no dot); `.3ds` files swap Y and Z by default, and `.b3d` files ignore it,
as in Blitz3D.

```csharp
using Bolt.Scene.Loading;

var castle = ModelLoader.Load(world, "castle.x");               // one model, every frame's mesh merged in
var robot = ModelLoader.LoadAnimated(world, "robot.x");          // a tree of entities, posed at frame 0
var head = robot?.FindByName("bone_Head");                       // a node of the tree, by its name in the file
```

**glTF models.** `ModelLoader` also reads glTF 2.0 files, `.gltf` and `.glb`, a Bolt addition (Blitz3D returns 0 for
them), through the SharpGLTF.Core package. `LoadAnimated` gives the file's scene as a tree with the glTF node names;
skinned meshes bend with their joints on the graphics card, as `.b3d` bones do; animation *i* of the file is sequence
*i*, at 60 frames a second. X is negated to turn glTF's right-handed axes into Blitz3D's, so a model still faces +Z;
the loader matrix is not used. Materials become brushes (base colour, texture, alpha mode, double-sided, vertex
colours, unlit, normal map); metal and roughness, morph targets, cameras and lights in the file are not loaded. A
broken file gives null and, through `ModelLoader.Problem`, one sentence saying why; `World.Warning` gets one line per
command and file, as for an `.obj`. The details and the limits are
in [`docs/blitz-differences.md`](docs/blitz-differences.md#gltf-models-gltf-and-glb), the report in
[`docs/reports/gltf-loader.md`](docs/reports/gltf-loader.md).

**Animation.** An entity with an animation (`HasAnimation`: the root of a loaded tree, or any entity after
`AddAnimSeq`) plays sequences of frames. `Animate(mode, speed, sequence, transition)` plays one in mode 1 (loop),
2 (ping-pong) or 3 (once), blending from the current pose over `transition` frames; each `world.Update(elapsed)`
advances it by `elapsed * speed` frames. `LoadAnimSeq(path)` adds the sequences of another file, matched to the
entities by name; `AnimTime`, `AnimLength`, `AnimSeq` and `Animating` read the state, and `SetAnimTime` poses a frame.
Any entity can be given keys by hand with `SetAnimKey(frame)` and `AddAnimSeq(length)`. Bones of `.b3d` models bend
the mesh on the graphics card (a surface whose vertices use more bones than one draw allows, 128 or fewer on a small
graphics card, is drawn unbent instead), and MD2 models (`World.LoadMd2`, an `Md2Model` with its own clock:
`AnimateMd2(mode, speed, firstFrame, lastFrame, transition)`, `Md2AnimTime`, `Md2AnimLength`, `Md2Animating`, apart
from the entity animation every entity has) are blended between two frames there too. What a program reads back from
an animated mesh, and what collisions and picks test, is the mesh as loaded.

```csharp
robot!.Animate(mode: 1, speed: 0.5f);                    // loop the first sequence at half a frame per update
var run = robot.LoadAnimSeq("robot_running.x");          // the number of the sequence it added

var door = world.CreateCube();
door.SetAnimKey(0);                                      // closed at frame 0
door.SetRotation(0, 90, 0);
door.SetAnimKey(30);                                     // open at frame 30
var swing = door.AddAnimSeq(30);
door.Animate(mode: 3, sequence: swing);                  // swing open once

// each step:
world.Update();
// later, run, blending into it over 10 frames:
robot.Animate(1, 1, run, transition: 10);
```

**Collisions.** Give entities a collision type (0 to 999; 0 means none), a sphere (`SetRadius`, with an optional
second radius for an ellipsoid) or a box (`SetBox`), and tell the world which types collide and how:
`world.Collisions(sourceType, destinationType, method, response)`, with method 1 (sphere against sphere), 2 (sphere
against the destination's triangles) or 3 (sphere against its box), and response 1 (stop), 2 (slide) or 3 (slide
without sliding down slopes). `world.Update` then moves each entity back from whatever it ran into, using Blitz3D's
own rules, and lists what it hit.

```csharp
const int Player = 1, Scenery = 2;
var player = world.CreateSphere();
player.CollisionType = Player;
player.SetRadius(1);
var level = ModelLoader.Load(world, "level.x")!;
level.CollisionType = Scenery;
world.Collisions(Player, Scenery, method: 2, response: 2);   // the player slides along the level's triangles

// each step:
player.Move(0, -0.1f, 0.5f);                                 // walk forward and fall
world.Update();
foreach (var hit in player.Collisions)                       // what it ran into during this update
    Console.WriteLine($"{hit.Entity.Name} at {hit.Position}, normal {hit.Normal}");
```

**Picking.** An entity is pickable once it has a pick mode (`PickMode`: 1 sphere, 2 triangles, 3 box).
`camera.Pick(x, y)` picks along the ray through a point of the camera's viewport, `world.LinePick(origin, direction,
radius)` along a line, and `entity.Pick(range)` straight ahead of an entity; each returns a `PickResult` (entity,
position, normal, surface, triangle) or null, and `world.LastPick` keeps the last one as Blitz3D's `Picked...`
commands read it. `target.IsVisibleFrom(source)` tells whether pickable obscurers stand between two entities.

```csharp
level.PickMode = 2;
if (camera.Pick(mouseX, mouseY) is { Entity: { } what } hit)
    Console.WriteLine($"{what.Name} under the mouse, at {hit.Position}");
```

**Terrain.** `world.CreateTerrain(size)` makes a flat square terrain of `size` x `size` cells (a power of two),
`world.LoadTerrain(path)` one from a heightmap image (each pixel's brightest channel is its height). A terrain is one
unit a cell and one unit high before it is scaled; heights are 0 to 1, stored in a byte each, as in Blitz3D. It is
drawn at full detail in chunks, collides and picks like a model (method 2), and is textured and coloured like one.

```csharp
var ground = world.LoadTerrain("heightmap.png")!;        // null when the image cannot be read
ground.SetScale(4, 60, 4);                               // 4 units a cell, 60 units from lowest to highest
ground.Shading = true;                                   // lit by its slopes
ground.SetTexture(WorldTexture.Load("grass.png"));
ground.SetHeight(10, 20, 0.5f, realtime: true);          // grid point (10, 20) to half height
float y = ground.TerrainY(x, 0, z);                      // the ground's height in the world at (x, z)
```

**Sprites.** A sprite is a square picture in the world that turns to face the camera. `world.LoadSprite(path, flags)`
makes one from a picture (blended by the picture's alpha with `TextureFlags.Alpha`, cut out with `Masked`, added
otherwise) and `world.CreateSprite()` a plain one to texture yourself. `ViewMode` chooses how it faces the camera
(Blitz3D's modes 1 to 4: `Free` always faces it, `Fixed` keeps its own rotation, `Upright` and `UprightYaw` stay
upright, the second turning only with the camera's yaw); `Rotation`, `ScaleX`,
`ScaleY`, `HandleX` and `HandleY` turn, size and place it.

```csharp
var glow = world.LoadSprite("glow.png", TextureFlags.Color | TextureFlags.Alpha)!;
glow.SetPosition(0, 3, 0);
glow.ScaleX = glow.ScaleY = 0.5f;
glow.ViewMode = SpriteViewMode.Free;                     // always square on to the camera (the default)
```

**Planes and mirrors.** `world.CreatePlane()` is an endless flat ground at y = 0 of its own space, seen from above (its
texture repeats across it; move, turn or scale the plane to move the texture). `world.CreateMirror()` reflects the
world through its own y = 0 plane: the reflection is drawn first, at `world.MirrorScale` of the viewport's size (0.5 by
default, up to 1), and a half-transparent floor over the mirror shows it. In a file that also uses `System.Numerics`,
write `using Plane = Bolt.Scene.Plane;`.

```csharp
var floor = world.CreatePlane();
floor.SetTexture(WorldTexture.Load("tiles.png"));
floor.Alpha = 0.6f;                                      // the reflection shows through the floor
world.CreateMirror();                                    // reflects through y = 0, the floor's own plane
world.MirrorScale = 1;                                   // a sharp, full-resolution reflection
```

**Cube maps.** A texture made or loaded with `TextureFlags.CubeMap` is a cube map: six square faces (a loaded one holds
them side by side in one row), drawn as a reflection of the surroundings (`CubeMode.Reflection`), as the surface's
direction (`Normal`) or as the view straight through it (`Refraction`). `CubeFace` chooses which face `GetPixels` and
`SetPixels` address, and `SetFacePixels` fills any face. `world.RenderCubeMap(frame, cube, position, hide)` draws the six
views around a point into it in one call, for a live reflection:

```csharp
var surroundings = WorldTexture.Create(256, 256, TextureFlags.Color | TextureFlags.CubeMap);
var ball = world.CreateSphere(32);
ball.SetTexture(surroundings);                           // reflection is the default mode

// each frame, inside window.BeginFrame:
world.RenderCubeMap(frame, surroundings, ball.GetPosition(global: true), hide: ball);
world.Render(frame);
```

## Sound: Bolt.Audio

`Bolt.Audio` is a small library of its own (the graphics engine does not depend on it) that plays sound through
OpenAL. It reads WAV (8 or 16 bits, mono or stereo), MP3 and Ogg Vorbis files with managed decoders. The sound device
opens on first use; without one, or with `AudioDevice.Default.Mute = true`, everything plays silently and still ends on
time, and nothing throws.

```csharp
using Bolt.Audio;

using var shot = Sound.Load("shot.wav");                 // decoded into memory; null when missing or not a sound
var channel = shot?.Play();                              // as many at once as you like
channel?.Pause();
channel?.Resume();
if (channel is { IsPlaying: true }) channel.Volume = 0.5f;   // 0 to 1; Pan -1 to 1, Pitch in hertz

var music = Music.Play("theme.ogg", loop: true);         // streamed while it plays
if (music is null) Console.WriteLine(Music.LastError);   // why not, for example "MIDI is not supported"
```

**3D sound.** `sound.Play3D(position, velocity)` plays a sound at a place in the world (a stereo sound is mixed down to
one channel), and `channel.SetPosition` moves it. The device's one `Listener` is where it is heard from; its `Rolloff`
(how fast sound fades with distance), `Doppler` and `DistanceScale` (units to the metre, for doppler) follow FMOD 3, the
library Blitz3D used. Coordinates are the scene's: +X right, +Y up, +Z forward.

```csharp
var ears = AudioDevice.Default.Listener;
using var engine = Sound.Load("engine.ogg", forceMono: true)!;
engine.Loop = true;
var hum = engine.Play3D(new Vector3(10, 0, 5), Vector3.Zero);

// each frame, from the camera and the car:
ears.Set(camera.GetPosition(global: true), camera.Velocity, forward, up);
hum.SetPosition(car.GetPosition(global: true), car.Velocity);
```

## Licence

Bolt3D is licensed under the Apache License, Version 2.0: see [`LICENSE`](LICENSE) and [`NOTICE`](NOTICE). The software it
is built on keeps its own licences, listed in [`docs/third-party.md`](docs/third-party.md). The sample media is not
covered by the Apache licence: each asset keeps the licence its author gave it, as
[`samples/blitz/MEDIA-LICENCE.md`](samples/blitz/MEDIA-LICENCE.md) and the credits files say.
