# How Bolt differs from Blitz3D

Bolt runs Blitz BASIC programs the way Blitz3D 1.98 does, and its tests compare the two on the same programs. This page
lists what is still different, so that a program that behaves differently here is not a surprise.

**The policy.**

1. **Documented behaviour is matched.** What Blitz3D's manual describes (or plainly intends), Bolt does the same way; a
   difference there is a bug.
2. **The compiler is lenient.** Syntax that real Blitz3D's compiler accepts with a well-defined result is accepted
   here with the same result, even where the manual does not document it. These cases are listed under
   [Undocumented but tolerated](#undocumented-but-tolerated). A `--strict` mode that rejects them is planned for a
   future version; it is not available yet.
3. **Runtime memory accidents are not imitated.** Code that only works on real Blitz3D because an invalid memory access
   happens not to crash stops here with a Blitz runtime error. These cases are listed under
   [Where real Blitz3D tolerates invalid code](#where-real-blitz3d-tolerates-invalid-code), each with the fix to make in
   the program.

## Display

- **Always a window.** Every `Graphics` mode opens a window; mode 0 (fullscreen in Blitz3D's release builds) and modes
  1 and 3 are windows too. The window cannot be resized by the user.
- **A fixed list of modes.** `CountGfxModes` and the commands that read the list report the same modes on every
  machine: 640x480, 800x600, 1024x768, 1280x720 and 1920x1080, each at 16 and 32 bits. `Graphics` accepts any size from
  1 to 16384 a side (and no more than the graphics card's largest texture); `GraphicsDepth()` is always 32.
- **Front and back buffer are one surface.** As in Blitz3D's windowed mode, `FrontBuffer()` and `BackBuffer()` show the
  same pixels; `Flip` presents and waits, it copies nothing.
- **60 frames a second.** `Flip` and `VWait` wait for the next tick of a 60 Hz clock, whatever the monitor's rate.
  `bolt run --refresh <hz>` changes the rate; `--refresh 0` follows the monitor instead.
- **Scaled desktops.** On a desktop scaled above 100 %, the window is the program's size in logical pixels and the
  display is stretched to it with nearest filtering (no blur; some rows and columns are doubled).
- **Gamma.** `SetGamma` stores its values (`GammaRed` and the others read them back) but has no visible effect.
- **Video memory.** `TotalVidMem()` and `AvailVidMem()` always answer 256 MB.
- **3D queries.** `GfxMode3D`, `GfxMode3DExists` and `Windowed3D` answer as for 2D modes.

## 3D

Bolt keeps Blitz3D's scene model (entities, models, surfaces, brushes, textures, cameras and lights, with the same
commands and the same numbers) and draws it with a modern renderer. It does not re-implement DirectX 7: lighting and
texturing are computed on the GPU with Blitz3D's formulas where they make sense, so pictures can differ from real
Blitz3D's, while every number a program reads back is Blitz3D's.

### Display and pictures

- **`Graphics3D` opens a window** like `Graphics`, in every mode, with the back buffer current as in Blitz3D.
- **`RenderWorld` always renders into the back buffer**, whatever `SetBuffer` chose, as in Blitz3D (whose manual says
  rendering to other buffers is not supported); 2D drawn after it lands on top, and the 2D origin, viewport, colours
  and current buffer are left as they were.
- **Pictures are not Blitz3D's.** Colours and edges can differ by a few levels or pixels from real Blitz3D, and more
  where a driver of the time did something odd. The tests compare pictures only with Bolt's own recorded ones.
- **Lighting per vertex or per pixel.** By default lighting is computed at the vertices and blended across each
  triangle, as Blitz3D does. `bolt run --pixel-lighting` computes the same formulas at every pixel: spot cones and
  point lights on large triangles look round and smooth instead of following the triangles. A command to switch it
  from inside a program comes in a later milestone.
- **Fog is computed per pixel**, from the camera-space depth, in both lighting modes.
- **Textures are always filtered with mipmaps** (and with anisotropic filtering where the graphics card has it). The
  mipmap flag (8) is not needed and leaving it out changes nothing. Flags 256 (video memory) and 512 (high colour)
  change nothing either.
- **`AntiAlias`** turns real multisampling (4 samples) on or off.
- **Wireframe** (`WireFrame 1`) draws each triangle's edges about one pixel wide inside the triangle, so an edge
  shared by two visible triangles is about two pixels wide where Direct3D draws a one-pixel line. As in Direct3D,
  edges of triangles facing away are not drawn, and lighting, textures and fog still apply.
- **Over-bright and negative light colours** work as in Direct3D: `LightColor l,510,510,510` lights about twice as
  bright, and a negative colour takes light away. `AmbientLight` above 255 or below 0 brightens or darkens the same
  way; in real Blitz3D the ambient colour is packed into 8 bits per channel, so a value above 255 spills into the
  next channel.
- **`EntityBlend` above 3** is treated as transparent and drawn unblended (Blitz3D leaves whatever blend Direct3D last
  used), and unknown `EntityFX` bits are ignored.
- **A camera viewport that reaches past the display's edge** (`CameraViewport` partly off screen): real Blitz3D's
  Direct3D 7 refuses such a viewport without an error and the camera draws into the previous camera's viewport instead;
  Bolt clips the viewport to the display and draws where the program says.
- **Vertex alpha (`EntityFX 32`) is the same as in Blitz3D** (fixed after the side-by-side review): vertex colours and
  vertex alphas are read only with `EntityFX 2`, so the usual idiom is `EntityFX 34`; `EntityFX 32` alone only makes the
  entity alpha-blended with its own `EntityAlpha`. With `EntityFX 2` the alpha drawn is the vertex's alone and
  `EntityAlpha` below 1 only switches blending on, as real Blitz3D 1.98 showed in a pixel probe. Nothing is known to
  differ here any more.
- **An object cut by the near plane** (`CameraRange`) can differ by a few pixels along the cut: the clip distance is
  the same, the rasterisation of the cut edge is not.
- **A camera that cannot see** draws nothing, not even its clear colour: one whose scale is 0 on an axis or whose
  position or rotation is not a number, and one with a near distance at or below 0 or a far distance equal to the near.
- **Surfaces above 65,535 vertices.** `AddTriangle` keeps its indices in 16 bits as Blitz3D does (`TriangleVertex`
  reads 70000 back as 4464), but `AddMesh` onto a surface that already holds more than 65,535 vertices adds the
  triangles with their full indices, where Blitz3D's would wrap and draw wrong triangles.

### Compatibility mode

- **On by default**, it keeps two Blitz3D limits that change what a program reads or how bright a scene is: textures
  are stretched up to power-of-two sizes (so `TextureWidth`, `TextureHeight` and texture buffers have Blitz3D's sizes),
  and only the first 8 lights light the world. `bolt run --no-compat-3d` turns both off: textures keep their file's
  size and up to 32 lights count.

### Commands that do nothing

- **`HWMultiTex`, `Dither` and `WBuffer`** are kept and do nothing. In debug mode each writes
  `<Command> has no effect in Bolt` to the debug log (standard error with `bolt run`) the first time it is used in a
  run. Bolt always draws every texture layer in one pass, so `samples/mak/multi_tex` looks the same with its hardware
  multitexturing switch (Space) on or off.
- **Cube maps are not done yet.** A texture made or loaded with the cube-map flag (128) is a plain texture (a loaded
  cube map is not cut into six faces); `SetCubeFace` and `SetCubeMode` do nothing. The debug-mode warnings are
  `Texture flag 128 has no effect in Bolt`, `SetCubeFace has no effect in Bolt` and `SetCubeMode has no effect in Bolt`.

### Driver queries

- `HWTexUnits()` answers 8 and `GfxDriverCaps3D()` answers 100 ("standard" operations) on every machine. Real Blitz3D
  1.98 answered 8 and 110 on the reference machine; 110 means cube maps are supported, which Bolt does not have yet.
- `Stats3D(type)` answers 0 for every type. Blitz3D reports collision and terrain statistics there, which Bolt does not
  have yet; for a type outside 0 to 9 Blitz3D reads past its ten numbers, where Bolt answers 0 too. `ActiveTextures()`
  counts as Blitz3D does (one per created texture and per file loaded, loads of one file with the same flags counted
  once, a texture still held by a brush or entity counted until it goes).

### Numbers

- **Precision.** Positions, angles, matrices, transformed and projected points agree with real Blitz3D to the digits
  a faithful single-precision port gives. Real Blitz3D 1.98 keeps some intermediate results at the x87's higher
  precision, so a few values differ in the last printed digits, where cancellation magnifies a one-bit difference.
  Known cases (real Blitz3D's value first): `AlignToVector` under a turned, scaled parent (a matrix element 0.0311119
  against 0.0311114; yaw 69.5261 against 69.526), `PointEntity` under such a parent (0.992609 against 0.992608; a roll
  that is noise around 0, 1.16147e-005 against 2.03256e-005), `EntityParent` with global coordinates (yaw 61.4036
  against 61.4035), `TurnEntity` global under a parent, and normals after `RotateMesh` (-0.00966874, equal to four
  digits). Bolt does not chase these digits.
- **Not a number.** Where Blitz3D's arithmetic gives NaN, Bolt gives NaN too (printed `NaN`), and in debug mode writes
  a warning to the debug log, once per command per run:
  - `EntityX/Y/Z`, `EntityPitch/Yaw/Roll`, `GetMatElement`, `EntityDistance`, `DeltaYaw`, `DeltaPitch`, and the
    transform commands `PositionEntity`, `MoveEntity`, `TranslateEntity`, `ScaleEntity`, `RotateEntity`,
    `TurnEntity`, `PointEntity`, `AlignToVector` and `EntityParent`:
    `<Command> produced NaN: an entity above it is scaled to 0 on an axis` (the same text when the NaN came from an
    argument);
  - `TFormPoint`, `TFormVector`, `TFormNormal`: `<Command> produced NaN: an entity is scaled to 0 on an axis, or a
    normal is zero`;
  - `FitMesh` of a mesh that is flat along an axis: `FitMesh produced NaN: the mesh is flat along an axis`;
  - `UpdateNormals` with a vertex in no triangle with an area: `UpdateNormals produced NaN: a vertex has no normal (it
    is in no triangle with an area, or their normals cancel out)`;
  - `ScaleMesh`, `RotateMesh`, `PositionMesh` (only by overflow or NaN arguments): `<Command> produced NaN: a vertex
    coordinate or normal is not a number`;
  - `CameraProject` with a viewport of no size in orthographic mode, or a NaN camera or point:
    `CameraProject produced NaN: the camera's viewport has no size, or the camera or the point is not a number`.

  Two cases keep Blitz3D's behaviour without a warning, because they are not NaN results: `LightMesh` with a range
  skips vertices that have no normal, and `MeshesIntersect` ignores edges lying in the other triangle's plane.
  Infinity is a number and is not warned about.
- **`AddMesh` of a model onto its own copy** (copies share their mesh) doubles the mesh. Real Blitz3D hangs.

### 3D errors

Every 3D handle is checked in release mode too, with Blitz3D's debug-mode texts (see [Errors](#errors)). Where real
Blitz3D has no check and would crash, read or write outside its arrays, or hang, Bolt stops with a text of its own:

- **Before `Graphics3D`.** A 3D command run without a 3D display (before `Graphics3D`, or after `Graphics` or
  `EndGraphics` closed it) stops with `3D Graphics mode not set`. Blitz3D's release build crashes for most such
  commands and lets a few (such as `CreateCube`) run by accident. Entity handles from before `Graphics`, `Graphics3D`,
  `EndGraphics` or `ClearWorld` stop with `Entity does not exist`, as in Blitz3D's debug build.
- **Entities.**
  - `Illegal number of segments: <n> (allowed 2-100)` for `CreateSphere`, and `(allowed 3-100)` for `CreateCylinder`
    and `CreateCone`. Blitz3D's debug build says `Illegal number of segments`; its release build makes a broken mesh
    or crashes.
  - `GetMatElement index out of range` for a negative row or a column outside 0 to 2 (rows from 3 up read the
    position, as in Blitz3D).
  - `Entity does not exist` also for `DeltaYaw`, `DeltaPitch` and `AlignToVector`, which Blitz3D does not check.
  - `Entity cannot be parented to itself!` (also for a descendant) and `Entity is not a model or camera` are Blitz3D's
    debug texts, now in both modes; the release build hangs or crashes.
- **Meshes, surfaces, vertices and triangles.**
  - `Surface does not exist` for a bad surface handle, and for a surface whose mesh has been freed by every model
    that shared it (Blitz3D has no surface check).
  - `Vertex index out of range` and `Texture coordinate set out of range` (Blitz3D's texts for the vertex getters)
    also for `VertexCoords`, `VertexNormal`, `VertexColor` and `VertexTexCoords`, which Blitz3D does not check.
  - `Triangle index out of range` and `Triangle corner out of range` for `TriangleVertex`.
  - `Surface Index out of range` (`GetSurface`) and `A mesh cannot be added to itself` (`AddMesh m,m`) as in Blitz3D's
    debug build.
- **Textures and brushes.**
  - `Texture frame out of range`: `TextureBuffer` with a frame the texture does not have (real Blitz3D 1.98 stops with
    an error).
  - `Texture has no frames`: `TextureWidth` or `TextureHeight` of the empty texture `GetBrushTexture` gives for an empty
    layer (real Blitz3D crashes).
  - `Texture index out of range`: a layer outside 0 to 7 in `EntityTexture`, `BrushTexture` or `GetBrushTexture`
    (Blitz3D writes past its arrays).
  - `Illegal texture size`: `CreateTexture` with a side below 1 or larger than the graphics card allows.
  - `Illegal number of texture frames`, `Texture does not exist` and `Brush does not exist` are Blitz3D's debug texts.

### Driver quirks not copied

Real Blitz3D 1.98 on the reference machine does these; Bolt does the plain thing instead:

- `Text` into a texture with an alpha channel (flags 2 or 3) draws nothing there; Bolt draws the text.
- `CopyRect` from a texture with an alpha channel into one without copies nothing; Bolt copies (opaque).
- `Cls` on a texture made with flag 256 (video memory) does nothing; Bolt clears it.
- `LoadTexture(file,2)` after `ClearTextureFilters` (alpha but no colour) crashes; Bolt loads it, white with the
  file's alpha, and `TextureBuffer` of it gives 0 as in Blitz3D.

## Program lifetime

- **The close prompt** set with `AppTitle title$, prompt$` is drawn inside the window (the question and "Y / N") rather
  than in a message box. Y or Enter quits; N or Esc goes back to the program, with the display restored.
- **"Program has ended".** In debug mode (`bolt run` without `--release`) a program that runs off its end prints
  "Program has ended" in the window and waits for a key, as Blitz3D's debugger does. `End` closes at once.
- **Closing the window always ends the program**, at its next command that touches the window (after the close prompt,
  if one is set). Ctrl+C in the console ends it without the prompt.

## Text

- **The default font** (Blitz3D's bitmap Courier, 13 pixels high, 8 wide) is reproduced exactly.
- **TrueType fonts** (`LoadFont`) are drawn by Bolt's own rasteriser, without hinting: a single glyph may sit up to 2-3
  pixels away from where Windows puts it; strings stay within about 1 pixel per character of Blitz3D's.
- **`FontWidth()`** is the widest advance of the font's 256 characters. Blitz3D returns a Windows metric that is far
  wider for TrueType fonts (Arial 24: 56 there, 21 here).
- **Large fonts.** `LoadFont` heights above 200 pixels are drawn at 200 (and `FontHeight` says 200).
- **Unknown families** fall back to Arial at the asked height, as Windows substitutes a face.
  Windows does not always pick Arial: `LoadFont("blitz")` gives an 8x13 bitmap face there, so a program that
  relies on such a name looks different here (pxGUI's Font Image Creator does).
- **Tahoma widths.** At size 20 a 30-character sentence measures 171 pixels here and 194 in Blitz3D; Tahoma bold
  has the same widths but thicker stems (3 pixels against 2), because Windows hints the glyphs.
- **Arial 48 and Tahoma** come out 1-2 pixels per em smaller than in Blitz3D, which renders them at a slightly larger
  size than its own height rule gives.

## Images and pixels

- **Colour-keyed only.** Images have a mask colour (black by default); alpha in loaded files is ignored.
- **Size limits.** An image of more than 2^28 pixels (all frames together), more than 2^20 frames, or larger than one
  texture of the graphics card cannot be made: `CreateImage`, `LoadImage` and `LoadAnimImage` give 0.
- **Locks are hints.** Every pixel command works with or without `LockBuffer`; in Blitz3D the fast commands outside a
  lock read garbage or crash.

## Undocumented but tolerated

Accepted as real Blitz3D accepts them, with the same result (a future `--strict` mode will reject them):

- **`Field name = value` in a Type.** The manual documents only `Field variable`; real Blitz3D also accepts a value
  after it and silently ignores it. Bolt accepts it and ignores the value too: the field starts at 0, 0.0, "" or Null
  after `New`, as every field does. To set a starting value, assign the field after `New`.
  The value is still compiled, in the main program's scope and before the functions exist, exactly as in Blitz3D:
  a call to one of the program's own functions in it is "Function not found", and an unknown name in it becomes a
  main-program variable. `Field v[3] = 1` is an error.

## Where real Blitz3D tolerates invalid code

- **Fast pixel coordinates outside the buffer.** The manual requires valid coordinates for `ReadPixelFast`,
  `WritePixelFast` and `CopyPixelFast` (otherwise "you will end up reading garbage values" or overwrite other memory).
  Real Blitz3D reads or writes whatever memory the coordinates land on: one past the end of a row is the first pixel of
  the next row. Bolt stops with **"Pixel out of range"**. The examples `LockBuffer.bb` and `ReadPixelFast.bb` in
  Blitz3D's own help are off by one (`For x = 1 To 640` on a 640-wide screen; `For x = 0 To GraphicsWidth()`) and
  therefore stop here. The fix in the program: `For x = 0 To 639` (or `To GraphicsWidth() - 1`).

## Errors

- **Checks are always on.** Bad image, font, buffer, entity, texture and brush handles, frame numbers, array
  subscripts and fast pixel coordinates stop the program with Blitz3D's debug-mode messages (`Image does not exist`,
  `Image frame out of range`, `Buffer does not exist`, `Font does not exist`, `Entity does not exist`,
  `Parent entity does not exist`, `Entity is not a model` and the like, `Texture does not exist`,
  `Brush does not exist`, `3D Graphics mode not set`, `Array index out of bounds`, `Pixel out of range`), in release
  mode too. Blitz3D's release builds skip these checks and crash or misbehave instead.
- **Messages of Bolt's own,** where Blitz3D crashes, hangs or has no message:
  - `Memory access violation`: an image transform (`ScaleImage`, `ResizeImage`, `RotateImage`, `TFormImage`) whose
    result is empty (a zero scale) or too big; a negative `Dim` size; a freed or invalid timer handle.
  - `Out of memory`: a string longer than 256 MB, a file read of a length that cannot be allocated, a huge bank.
  - `Illegal bank size`: `CreateBank` or `ResizeBank` with a negative size.
  - `Illegal buffer size`: `CopyStream` with a buffer size below 1 or above 1 MB.
  - `Timer frequency must be positive`: `CreateTimer` with 0 or less.
  - `Too many objects of one Type (no room left in the list's order)`: an extreme number of `Insert` operations.
  - `This command needs a window`: a graphics command run on a host without a window (tests and tools only).
  - `Surface does not exist`: a bad surface handle (Blitz3D does not check surfaces).
  - `ExecFile is not supported`.
  - `Stack overflow!` (Blitz3D's own text) for runaway recursion or more than a million pending `Gosub`s, where Blitz3D
    crashes.
- **Compile errors** are found at the same line as Blitz3D's, but a few are worded differently (for example a `Next`
  without `For` inside an unclosed `If` reports the missing `EndIf`; unbalanced brackets report `Expecting ')'` at the
  end of the expression instead of `Mismatched brackets`).

## Not implemented

The 3D commands for models loaded from files (`LoadMesh` and the others), animation, collisions and picking, terrain,
sprites, planes and mirrors, listeners and 3D sound, which come in later milestones
([`reports/m2-command-scope.md`](reports/m2-command-scope.md)); audio, networking,
movies (`OpenMovie` and the others), `CallDLL` and DirectInput switches. Programs that use them still
compile; they stop with `Command 'LoadMesh' is not implemented yet` (with the command's name) at the first such call.
`bolt check program.bb` lists them in advance. The full list is in
[`reports/command-coverage.md`](reports/command-coverage.md).

## Language

- **Compiled to .NET expression trees.** The program is compiled once when loaded and runs at native speed; only one
  Blitz program runs at a time in one process.
- **Debug mode costs.** Debug mode (the default for `bolt run`) keeps every statement's position for errors and the
  debugger, and checks each array subscript as Blitz3D's debugger does; `--release` runs faster and still stops with
  the same error for a bad subscript. The output is the same.
- **Three details of Blitz3D's tokenizer are matched** so that programs read the same: a string with no closing quote
  loses its last character (`Print "abc` prints `ab`); two-word keywords take exactly one space or tab between the words
  (`End If`, but `End  If` is two words); a lone carriage return is a blank, not a line end.
