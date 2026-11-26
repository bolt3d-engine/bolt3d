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

Disposing the frame presents it. More in `samples/`: `HelloWindow`, `Shapes`, `Sprite`, `Text`, `Pixels` and `Mesh3D` (3D)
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
| `BOLT_INPUT_TESTS=1` | Run the tests that move the real mouse pointer or post key messages to a test window |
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
lighting), `VertexColor` (use the vertices' colours too), `FlatShaded`, `NoFog`, `TwoSided` and `VertexAlpha`. A material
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
yourself; entities, parents and children come with the world layer, which is next. It does not load models, and has no
shadows. It does not sort or cull for you either, and it makes no promise to look pixel for pixel like Blitz3D, only to
use its formulas.

## 3D: the world layer

`Bolt.World` is Blitz3D's scene model as C# objects on top of the mesh layer: a `World` of entities (pivots, models,
cameras, lights) in parent-child trees, models made of surfaces with brushes and textures, Blitz3D's primitives, and its
exact maths for everything a program can read back. Everything but drawing works without a window.

```csharp
var world = new Bolt.World.World();
var camera = world.CreateCamera();             // viewport: the whole target, as no default viewport was set
var cube = world.CreateCube();
cube.SetPosition(0, 0, 5);
cube.SetColor(new Color(255, 128, 0));
world.CreateLight();                           // directional, shining along +Z
// each frame:
cube.Turn(0, 1, 0);
world.Render(frame);                           // into the frame's target; 2D before and after as usual
```

`world.Render(frame, tween)` draws every camera in Blitz3D's order (ordered entities, opaque surfaces, transparent ones
far to near) into the frame's current target, which needs depth; each camera clears its viewport as its switches say,
so 2D drawn before stays where a camera does not clear colour, and 2D drawn after lands on top. Each surface gets one
engine mesh, shared by copies of the model and rebuilt when the surface changes; freeing the last model frees it, and
`world.ReleaseGraphics()` frees them all (they come back on the next render). At shutdown, dispose the world before the
window (`using var world = new World();` after `using var window = ...`): `Dispose`, like `world.Clear()`, frees every
entity and every GPU object the world made. `world.MaxLights` (32) limits the lights
used, `world.Lighting` picks per-vertex or per-pixel lighting, `world.Wireframe` draws edges, and
`world.TrianglesRendered` reports the last render. World textures are always mipmapped and linear, with anisotropic
filtering 8 where the GPU has it, and repeat unless a clamp flag says otherwise.

`world.Antialias = true` draws the whole render into one 4-sample target and copies it back, so cameras share depth
as they do without it. Into a render target, the target's pixels are copied in first, so 2D drawn before stays. The
window has no texture to copy from: a render there is antialiased only when every camera clears colour, and drawn
without antialiasing otherwise. An antialiased render starts with a cleared depth buffer.
