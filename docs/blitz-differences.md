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
   the program. The same holds where Blitz3D reads memory it has already freed or recycled: Bolt gives a plain answer
   (usually 0) instead of the stale data, and the place is named on this page.
4. **2D is exact; 3D numbers may differ in the last printed digit.** Real Blitz3D 1.98 keeps some intermediate results
   in the x87 processor's 80-bit registers; Bolt computes in single precision. Where cancellation magnifies a one-bit
   difference, a value can differ in its last printed digits (a little more for normals summed over many triangles).
   Such differences are written down here and in the tests that meet them, not chased. Everything else a program reads
   back in 3D (counts, handles, names, which entity was hit) is Blitz3D's, apart from exact ties that the rounding
   decides, which are named below.
5. **NaN is kept.** Where Blitz3D's arithmetic gives NaN ("not a number", printed `NaN`), Bolt gives NaN too, and in
   debug mode writes a warning to the debug log once per command per run (see [Numbers](#numbers)).
6. **Pictures and sound are not compared with Blitz3D's automatically.** The tests compare every number a program prints
   with what real Blitz3D printed, but 3D pictures only with Bolt's own recorded pictures, and sound not at all (the
   only sound value a program can read back, `ChannelPlaying`, is compared). The owner looks at pictures side by side
   and listens to the sound.
7. **Bolt's own commands change nothing until they are used.** Bolt adds commands Blitz3D does not have (water,
   mirrors, normal maps, shadows, camera effects, instances; see
   [Commands Blitz3D does not have](#commands-blitz3d-does-not-have)). A program that uses none of them draws the same
   pictures, reads back the same numbers and compiles the same shaders as before they existed.

## Display

- **Fullscreen keeps the desktop's resolution.** Mode 1 of `Graphics` and `Graphics3D` covers the screen. Blitz3D
  switches the monitor to the program's resolution; Bolt leaves it alone and enlarges the program's picture as far as it
  fits with its shape kept, in the middle, black at the sides, with nearest filtering (no blur; unless the scale is a whole
  number some rows and columns are wider than others, and on a screen smaller than the program some are left out).
  `GraphicsWidth`, drawing, pixels read back, saved buffers and the mouse all stay in the program's own pixels; over the
  black the mouse reads the nearest edge. On a Mac with a camera housing the picture stays below it.
  The program may ask for any size `Graphics` accepts, not only a listed one.
- **The other modes are windows.** Mode 0 too: in Blitz3D it is a window in debug builds and fullscreen in release
  builds, in Bolt always a window. So are 2, 3, 6 and 7. The user cannot resize a window, also not with 3 and 7, which allow it
  in Blitz3D.
- **Alt+Enter** (Option+Return on a Mac) switches a running program between the window and the screen; the program does
  not see that Enter. Its next `Graphics` call decides again by its mode. `bolt run --fullscreen` covers the screen whatever
  the mode, `bolt run --windowed` never does and leaves Alt+Enter to the program.
- **Leaving fullscreen.** When a fullscreen program loses the focus (Alt+Tab) its window is minimised; on macOS (Cmd+Tab)
  it stays, and the other windows, the menu bar and the Dock come in front of it. The program runs on either way and
  nothing is lost, so `GraphicsLost` stays 0. The screen is free again before an error is printed. A
  pause in the debugger (`Stop`, Ctrl+C) goes back to the window and stays there. With no monitor awake the program gets
  its window.
- **A fixed list of modes.** `CountGfxModes` and the commands that read the list report the same modes on every
  machine: 640x480, 800x600, 1024x768, 1280x720 and 1920x1080, each at 16 and 32 bits. `Graphics` accepts any size from
  1 to 16384 a side (and no more than the graphics card's largest texture); `GraphicsDepth()` is always 32.
- **Front and back buffer are one surface.** As in Blitz3D's windowed mode, `FrontBuffer()` and `BackBuffer()` show the
  same pixels; `Flip` presents and waits, it copies nothing.
- **60 frames a second.** `Flip` and `VWait` wait for the next tick of a 60 Hz clock, whatever the monitor's rate.
  `bolt run --refresh <hz>` changes the rate; `--refresh 0` follows the monitor instead.
- **Scaled desktops.** On a desktop scaled above 100 %, the window is the program's size in logical pixels and the
  display is stretched to it with nearest filtering (no blur; some rows and columns are doubled).
- **Linux under Wayland.** The desktop places every window itself: the window is not centred by Bolt and cannot ask
  where it is. With `--refresh 0` the wait for the monitor is timed by a clock at the monitor's rate instead of by the
  driver, because under Wayland the driver's wait never ends while the window is not seen (another workspace, a locked
  screen); a program keeps running there instead of stopping. A minimised window keeps its size (on macOS too).
- **DirectInput.** Blitz3D reads input through DirectInput only in exclusive full screen, which Bolt does not use, so
  `EnableDirectInput` changes nothing about how input is read, on any system. It stores its value for
  `DirectInputEnabled` (0 until the first call) and throws away pending keys and clicks as `FlushKeys` and `FlushMouse`
  do; Blitz3D also lets go of keys held down, Bolt keeps them down.
- **Gamma.** `SetGamma` stores its values (`GammaRed` and the others read them back) but has no visible effect.
- **Video memory.** `TotalVidMem()` and `AvailVidMem()` always answer 256 MB.
- **3D queries.** `GfxMode3D`, `GfxMode3DExists` and `Windowed3D` answer as for 2D modes.

## 3D

Bolt keeps Blitz3D's scene model (entities, models, surfaces, brushes, textures, cameras and lights, with the same
commands and the same numbers) and draws it with a modern renderer. It does not re-implement DirectX 7: lighting and
texturing are computed on the GPU with Blitz3D's formulas where they make sense, so pictures can differ from real
Blitz3D's, while every number a program reads back is Blitz3D's, within the last-digit variance of the policy above.

### Display and pictures

- **`Graphics3D` opens a window** like `Graphics`, in every mode, with the back buffer current as in Blitz3D.
- **`RenderWorld` always renders into the back buffer**, whatever `SetBuffer` chose, as in Blitz3D (whose manual says
  rendering to other buffers is not supported); 2D drawn after it lands on top, and the 2D origin, viewport, colours
  and current buffer are left as they were.
- **Pictures are not Blitz3D's.** Colours and edges can differ by a few levels or pixels from real Blitz3D, and more
  where a driver of the time did something odd. The tests compare pictures only with Bolt's own recorded ones.
- **Every 3D picture sits half a pixel up and to the left of Blitz3D's.** Direct3D 7 puts pixel centres on whole
  coordinates and OpenGL half a pixel in, so the same triangle covers a slightly different set of pixels. On steep
  edges this is invisible; along a nearly horizontal edge a row of pixels can start several pixels earlier. No number
  a program reads changes, except `ReadPixel` exactly on the edge of a 3D object.
- **Lighting per vertex or per pixel.** By default lighting is computed at the vertices and blended across each
  triangle, as Blitz3D does. `bolt run --pixel-lighting` computes the same formulas at every pixel: spot cones and
  point lights on large triangles look round and smooth instead of following the triangles. Bolt's own command
  `LightingMode 1` does the same from inside a program (see
  [Commands Blitz3D does not have](#commands-blitz3d-does-not-have)).
- **Fog is computed per pixel**, from the camera-space depth, in both lighting modes.
- **Textures are always filtered with mipmaps** (and with anisotropic filtering where the graphics card has it). The
  mipmap flag (8) is not needed and leaving it out changes nothing. Flags 256 (video memory) and 512 (high colour)
  change nothing either.
- **`AntiAlias`** turns real multisampling (4 samples) on or off. It smooths the edges of geometry. Bolt's own camera
  effect `CreateEdgeSmoothing()` smooths the finished picture instead, so it also reaches what `AntiAlias` cannot: the
  edges of cut-out (masked) textures and the edges other camera effects make. Use `AntiAlias` for geometry, edge
  smoothing for cut-outs and effects, and attach edge smoothing last.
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
  run. Bolt always draws every texture layer in one pass, so Blitz3D's sample `mak/multi_tex` looks the same with its
  hardware multitexturing switch (Space) on or off.
- **`TerrainDetail`** is stored and does nothing (see [Terrain](#terrain)); the warning is
  `TerrainDetail has no effect in Bolt`.
- **`PlayCDTrack`** plays nothing (see [Sound](#sound)); the warning is `PlayCDTrack has no effect in Bolt`.

### Driver queries

- `HWTexUnits()` answers 8 and `GfxDriverCaps3D()` answers 110 (standard operations and cube maps) on every machine,
  as real Blitz3D 1.98 did on the reference machine.
- `Stats3D(type)` answers 0 for every type. Blitz3D reports collision and terrain statistics there, which Bolt does not
  keep; for a type outside 0 to 9 Blitz3D reads past its ten numbers, where Bolt answers 0 too. `ActiveTextures()`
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
- **Linux and macOS.** Sines, cosines and arctangents come from the system's C library, and ARM64 processors (Apple
  silicon) have other vector instructions, so 3D values there can differ from Bolt on Windows in the last printed
  digit too (measured: `EntityYaw` -18.435 on Windows and in Blitz3D, -18.43495 on macOS, printed -18.4349; an angle
  of -180 printed as 180; after ten collisions in one `UpdateWorld`, a position off by 0.00002). 2D results are the
  same on every system.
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
    `CameraProject produced NaN: the camera's viewport has no size, or the camera or the point is not a number`;
  - `TerrainX`, `TerrainY`, `TerrainZ`: `<Command> produced NaN: the terrain is scaled to 0 on an axis, or a coordinate
    is not a number`.
  - `AnimTime` of a sequence of no frames, or after a NaN time or speed: `AnimTime produced NaN: the sequence has 0
    frames, or a time or speed was NaN`.
  - `MD2AnimTime` after a NaN `UpdateWorld` time or speed: `MD2AnimTime produced NaN: an UpdateWorld elapsed time, or
    the speed times it, was NaN`.

  Animation keeps Blitz3D's NaN results too: a sequence of no frames gives `AnimTime` NaN in loop and ping-pong modes,
  and a NaN speed, transition or `UpdateWorld` time behaves as measured on real Blitz3D (see [Animation](#animation)).
  Collisions and picks never return NaN: a NaN move, radius or position collides with nothing and picks nothing, as in
  Blitz3D, with two measured exceptions where Blitz3D does collide and Bolt does not: a NaN second radius of
  `EntityRadius` (Blitz3D collides with meshes and terrain as if only the first radius were given), and a NaN first
  radius against a terrain (Blitz3D collides as with radius 0). `UpdateWorld 0` gives entities an infinite or NaN velocity, as in Blitz3D; Bolt cleans it before it reaches
  the sound system.

  Two cases keep Blitz3D's behaviour without a warning, because they are not NaN results: `LightMesh` with a range
  skips vertices that have no normal, and `MeshesIntersect` ignores edges lying in the other triangle's plane.
  Infinity is a number and is not warned about.
- **`AddMesh` of a model onto its own copy** (copies share their mesh) doubles the mesh. Real Blitz3D hangs.

### Loaded models

`LoadMesh`, `LoadAnimMesh` and `LoadAnimSeq` read `.x`, `.3ds` and `.b3d` files with Bolt's own loaders, ported from
Blitz3D's, so a loaded model has the same entities, names, surfaces, vertex and triangle counts, texture names and
sizes as in Blitz3D. `LoadMD2` reads `.md2` files the same way. A missing, unreadable, broken or hostile file returns 0
quickly, without reading more than the file holds.
Bolt also reads formats Blitz3D does not: `.obj`, described under
[Model formats Blitz3D does not read](#model-formats-blitz3d-does-not-read), and glTF 2.0 (`.gltf` and `.glb`),
described under [glTF models](#gltf-models-gltf-and-glb) below.

- **`.x` files** are read in the text and binary forms, versions 0302 and 0303, with 32- or 64-bit floats, and in
  their compressed forms (`tzip`, `bzip`, MSZIP blocks) as DirectX read them. A compressed file may unpack to at most
  256 MB.
- **Names in `.x` files.** A reference `{ name }` finds the first object of exactly that name in the file, whatever
  kind of object it is, and case counts, as DirectX does. So in a file where a material and a frame share a name and the
  material comes first, an animation that refers to that name moves nothing, in Bolt as in Blitz3D (`747.X` in the
  samples is such a file). A frame whose name is 80 characters or longer loads as an unnamed, empty frame, as in
  Blitz3D.
- **Whole numbers in float fields of text `.x` files** are read as numbers: `1` is 1.0. DirectX copies the integer's
  bits into the float instead, so in real Blitz3D `1` becomes 1.4e-45 and `-2` becomes NaN. Files written that way
  (in the samples, the animation keys of `si/fps/interior.X` and `ladders.X`) animate properly in Bolt and come out
  broken in Blitz3D.
- **Depth limits.** Objects in a `.x` file may nest 256 deep, and a `.3ds` or `.b3d` hierarchy may be 256 levels
  deep. A deeper file returns 0; Blitz3D has no limit and eventually crashes (it still loads a `.b3d` 1024 levels
  deep). No real model comes near these.
- **Size limit.** A model file larger than 512 MB returns 0 without being read.
- **A list in a `.3ds` file that is longer than its chunk** (vertices, mapping coordinates, face materials, keys)
  makes the load return 0. Blitz3D reads on into the data that follows the chunk. No file of the samples does this.
- **Texture names in model files.** As in Blitz3D, a texture is looked for first by its file name alone in the
  model's folder, then by the name as the model wrote it. A name that starts with two slashes or backslashes (a
  network path such as `\\server\share\skin.png`) is looked for only in the model's folder: a model file cannot
  make Bolt contact another machine. On Linux and macOS the name is found in any case and without its drive letter
  (see [File names on Linux and macOS](#file-names-on-linux-and-macos)).
- **Surfaces merge as in Blitz3D.** `LoadMesh`, the loaders and `AddMesh` put two brushes into one surface only when
  everything about how they draw is equal: colour, alpha, shininess, blend, effects, and for each texture layer the
  texture, its blend (`TextureBlend`), its coordinate set (`TextureCoords`) and whether it was ever scaled, moved or
  rotated (even back to the start). Milestone 2 merged more eagerly; `CountSurfaces` after `AddMesh` is now Blitz3D's.
- **Surface order of a mesh with several textures.** Blitz3D sorts the textured surfaces of one mesh by where their
  textures happen to lie in memory; Bolt uses the same sort with each texture ranked by where the mesh first uses it
  (the texture used first counts as lowest in memory), compared layer by layer: all surfaces with the first-used
  texture in layer 0 come first, ordered among themselves by layer 1, and so on. So surfaces are not simply in order
  of first use: a mesh whose triangles use (wall, lightmap 1), then (floor, lightmap 2), then (wall, lightmap 2) gets
  its surfaces in the order first, third, second. Counts and contents are the same as in Blitz3D, but `GetSurface m,i`
  can give a different surface for such a mesh (in the samples, the head of `mariorun.x`). Look surfaces up by their
  brush or texture, not by number.
- **Missing textures** keep their name and draw as untextured white, so they merge with untextured white surfaces, as in
  Blitz3D. `ActiveTextures` does not count them; Blitz3D does.
- **`.3ds` details kept from Blitz3D:** a file without node ids loses its hierarchy and keys; `LoadMesh` moves vertices
  by the node pivots; scale keys keep their sign. Not kept: Blitz3D carries the animation length of one `.3ds` load
  over to the next file that has keys but no length; Bolt gives such a file length 0.
- **`.b3d` details.** A file whose top chunk claims more bytes than the file has loads, as in Blitz3D. Data that points
  outside the file or its arrays (a vertex, bone or brush that does not exist) makes the load return 0, where Blitz3D's
  result is undefined. A file whose top node is a bone returns 0 (Blitz3D crashes). Entities a `.b3d` file leaves
  unreachable in Blitz3D (several top-level nodes) are freed.
- **Precision.** Loaded vertices, normals and node transforms agree with Blitz3D to the printed digits, except for a
  few last-digit differences. The largest are normals summed over many triangles, which can differ in the fourth
  digit (0.0414208 in Blitz3D against 0.041422 here, in `mak_running.3DS`).
- **Reading an animated mesh** (`VertexX`, `MeshWidth` and the like) gives the mesh as loaded, not as currently
  animated, as in Blitz3D; collisions and picks use that mesh too.

#### glTF models (`.gltf` and `.glb`)

`LoadMesh`, `LoadAnimMesh` and `LoadAnimSeq` read glTF 2.0 files: `.gltf` (JSON, with its buffers and images in files
beside it or inside it as data URIs) and `.glb` (one binary file). Real Blitz3D cannot read glTF and returns 0 for such
a file, so there is nothing to compare with: a file loads as the glTF 2.0 specification describes it, converted as
below. Bolt reads the file with the SharpGLTF.Core library ([`third-party.md`](third-party.md)); everything after that
is Bolt's own code. The report is [`reports/gltf-loader.md`](reports/gltf-loader.md).

- **Axes.** glTF is right-handed and Blitz3D left-handed, both with +Y up. X is negated: a model's front still faces
  +Z (so `MoveEntity e,0,0,1` walks a character forward), and its left stays its left. The faces show on the side the
  file calls the front. `LoaderMatrix "gltf"` and `LoaderMatrix "glb"` have no effect, as for `.b3d`.
- **The tree.** `LoadAnimMesh` returns an unnamed model. The file's default scene (else its first scene) hangs under
  it, in file order. A node with a mesh is a mesh entity; every other node (joints, empties, cameras, lights) is a
  pivot. The names are the glTF node names, so `FindChild`, `CountChildren` and `GetChild` work as on a `.b3d` tree.
  Nodes outside the scene are not loaded. A scene that lists a child node (against the specification, but common:
  Kenney's kits do it) still loads: that node hangs under the model with its own transform, and the unlisted nodes
  above it are left out. `LoadMesh` gives one mesh, as for the other formats; a skinned mesh comes
  out in the file's rest shape.
- **Animation.** Animation *i* of the file is sequence *i*. One second is 60 frames: frame *f* is the time *f*/60 s.
  Each animated property is sampled at every frame as the file says (step, linear or cubic spline), and the engine
  plays the frames as for any model. A sequence is as long as its last key time times 60, rounded up; a key written
  as a float a little off n/60 s counts as frame n. A file without animations has one sequence of length 0. A node's
  translation, rotation or scale that some animation of the file moves is put back at its rest value by every
  sequence that does not move that property.
- **Animate, copy and query the entity `LoadAnimMesh` returned.** The animation is on that entity, and
  `CopyEntity` of it gives a copy that bends by its own bones. A skinned mesh found with `FindChild` has only a
  sequence of length 0, so `Animate` on it does nothing. A copy of that mesh alone, without its joints, takes the
  bones of those joints' last copies, or none.
- **`LoadAnimSeq entity, "walk.glb"`** adds that file's animations as further sequences, matched to the entities by
  node name. Every node of the file is put back at its rest pose (as the animation file has it) for each property
  the walk does not move. It reads no geometry and opens no image file.
- **Bones.** A skinned mesh bends with its joints on the graphics card, as a `.b3d` mesh does, with up to 4
  influences per vertex (`JOINTS_0` and `WEIGHTS_0`; further sets are not read). A skin of up to 127 joints is drawn
  skinned (fewer on a graphics card with few vertex uniforms, as for `.b3d`). A skin of 128 to 254 joints loads, and
  its surfaces that use a later joint are drawn unbent. A skin of more than 254 joints loads without bones, its
  vertices where the file has them. With `LoadAnimMesh`, both cases are noted in the debug log (see "The debug
  line" below).
- **The mesh that is read back.** `VertexX`, `MeshWidth`, culling, collisions and picks use the stored mesh, which is
  the file's rest shape. When a file's rest pose is not its bind pose, `LoadAnimMesh` stores the file's vertices as
  they are: the mesh is drawn as the file says, but its box is only near what is drawn (noted in the debug log).
  `LoadMesh` is exact either way.
- **Materials.** Each material becomes a brush:

  | glTF | Bolt |
  |---|---|
  | no material | a white brush |
  | base colour factor, red, green and blue | brush colour |
  | base colour factor, alpha | brush alpha in `BLEND` mode; in `MASK` mode multiplied into the texture's alpha before the cutoff; ignored in `OPAQUE` mode |
  | base colour texture | texture layer 0, with the material's coordinate set (0 or 1) |
  | alpha mode `OPAQUE` | the texture has no alpha |
  | alpha mode `BLEND` | texture flag 2 (alpha) when the image has an alpha channel |
  | alpha mode `MASK` | texture flag 4 (masked), the mask taken from `alpha >= alphaCutoff`, not from black pixels |
  | double-sided | brush FX 16 |
  | `COLOR_0` on the primitive | brush FX 2 (vertex colours), the brush white and the base colour factor multiplied into the vertex colours; in `BLEND` mode also FX 32, the factor's alpha multiplied into the vertex alphas |
  | `KHR_materials_unlit` | brush FX 1 (full bright) |
  | normal texture | the next texture layer, with the normal-map role (glTF's green-up convention is the engine's) |
  | sampler wrap `CLAMP_TO_EDGE` | texture flag 16 (U) or 32 (V) |

- **Textures.** An image comes from a file beside the model, the `.glb` file's binary chunk, or a data URI. The
  material says how it is drawn, so neither the Blitz file rules (alpha from brightness, black as the mask) nor the
  program's `TextureFilter` filters apply. In compatibility mode textures are stretched to powers of two, as the other
  loaders' are. A texture whose image is missing or cannot be decoded is left out and noted in the debug log, and
  the model loads. An image inside a data URI that cannot be decoded, or is not the type it says, makes the whole file return 0.
- **Files beside the model** (buffers and images) are found relative to the model's folder, and may lead out of it
  with `..`, as a texture name in the other formats may. Absolute paths, network names and names with a scheme
  (`http:`, `file:`) are not opened: a model file cannot make Bolt read from anywhere else or contact another machine.
- **Ignored.** Metallic, roughness, emissive and occlusion (the shininess stays 0); `KHR_texture_transform`; the
  normal texture's scale; sampler filters (the engine always filters linearly with mipmaps); mirrored repeat, drawn as
  repeat; texture coordinate sets after `TEXCOORD_1` (a texture that uses one is left out); `TANGENT` (the engine works
  out the tangents itself); extensions the file only lists as used.
- **Not loaded.** Morph targets; cameras and lights (their nodes stay, as pivots); points, lines, line loops and line
  strips (skipped and noted in the debug log; the rest of the file loads); images the engine cannot decode (KTX2 and Basis,
  WebP). A file that lists as required any extension other than `KHR_materials_unlit` (Draco, meshopt, Basis, WebP
  or anything else) returns 0, and the debug line names the extension. Writing glTF files is not possible.
- **Mirrored nodes.** A mesh under a node with a negative scale has its triangles stored the other way round, so its
  faces show on the side the file means: the engine does not turn culling round for a mirrored entity. Calling
  `UpdateNormals` on such a mesh later lights its back.
- **Node matrices.** A node given as a matrix that is not exactly a translation, a rotation and a scale (a shear, or
  a scale of 0) loads with the nearest translation, rotation and scale, noted in the debug log.
- **Broken and hostile files** return 0, quickly, and leave nothing in the world. Refused, besides the limits below:
  a cycle in the nodes, a node with two parents, a number in a transform, vertex or key that is not finite, a JSON
  object that repeats a key, an index that names nothing, and data that lies outside its buffer. The limits:

  | Limit | Value |
  |---|---|
  | the model file, each buffer or image beside it, and all of them together | 512 MB |
  | nodes | 65,536 |
  | node depth | 256 (as the other formats) |
  | vertices built, and triangles built, over the whole file (a mesh counted once per node that uses it) | 16,777,216 each |
  | elements of an accessor with no buffer behind it | 16,777,216 |
  | inverse bind matrices of one skin | 65,536 |
  | frames of one animation | 216,000 (one hour) |
  | keys over all sequences | 16,777,216 |
  | debug sentences kept for one file | 16, and one more giving the count of the rest |
  | files beside the model that are missing or not opened, before no further one is looked for | 1,024 |

- **The debug line.** In debug mode a glTF load writes at most one line to the debug log for each command and file
  in a run, in the shape of the [OBJ warning](#wavefront-obj-obj) (the command, the file's name without its folder,
  then the sentence), for example
  `LoadAnimMesh "robot.glb": the file requires the glTF extension KHR_draco_mesh_compression, which is not supported`.
  When the load returns 0, the line gives the reason; when it loads, the line gives the first thing noted as left
  out, and the rest are not written. A file is told from another by its full path, so the same file loaded again
  under another spelling of its name writes nothing more. Text quoted from the file is cut to 120 characters (64 in
  the OBJ warning). Release mode writes nothing.

### Quake 3 BSP levels

`LoadBSP`, `BSPLighting` and `BSPAmbientLight` read Quake 3 levels (`IBSP` version 46) as Blitz3D's `q3bsprep.cpp`
does, checked against real Blitz3D 1.98 on generated levels (load results, collisions, picks, lightmap and ambient
colours, and pictures) and on a real q3map-compiled level, OpenArena's `oa_dm1` (pictures from two spawn points with
lightmaps on and off: [`reports/bsp.md`](reports/bsp.md#a-real-level)). The sample `samples/blitz/level/main.bb` glides
through that level (`level/CREDITS.md` names its authors and licence). A missing file, a file that is not a level, or another
version returns 0 silently, as in Blitz3D. `EntityClass$` of a level is `BSP`; mesh commands on it stop with
`Entity is not a mesh`, as in Blitz3D's debug mode.

- **Ignored, as in Blitz3D:** Quake 3 shader scripts (a texture is its image alone), the entity list (lights,
  spawn points), sub-models (doors, platforms), fog volumes, billboard faces, the light grid, and `.pk3` archives
  (a level and its textures must be loose files). Faces whose texture is not solid are left out entirely. Sky and
  no-draw faces are not drawn but still collide. Faces named only by leaves outside every cluster are not drawn but
  collide; faces no leaf names do neither.
- **Textures.** Each texture name is tried with `.tga`, `.jpg`, `.png` and `.dds`, in that order, and the first that
  loads is used; none loading leaves the surface untextured. Each is looked for as any model's texture is: first its
  file name alone in the level's folder, then the name as written, from the current directory. Level textures obey
  `TextureFilter` like any loaded texture (so they are mipmapped by default), use the file's texture coordinates
  (the second set) and, in compatibility mode, take power-of-two sizes as `LoadMesh`'s textures do. Only the textures
  some drawn face uses are looked for. `.dds` is tried as in Blitz3D, but Bolt's texture loader cannot decode DDS
  today, so a level shipped with only `.dds` textures draws untextured (Blitz3D 1.98 loads them).
- **Lightmaps.** Each becomes a 128x128 texture (colour, mipmapped, clamped both ways) added to the light, on the
  file's lightmap coordinates (the first set). Every byte v becomes `trunc(255 * (v/255)^(1-gamma))`, with gamma the
  second parameter of `LoadBSP` (0, the default, leaves them as they are; 1 makes every lightmap white), measured
  against real Blitz3D.
- **Lighting.** A level is never lit by directional lights or by `AmbientLight`. Its light is the level's own
  ambient (`BSPAmbientLight`, 0 to 255 per channel, black by default; each channel is cut down to a whole number of
  255ths, not rounded, as Blitz3D does) plus the point and spot lights. With lightmaps on (after loading) a surface
  with a lightmap is (light + lightmap) times its texture; with `BSPLighting level,False`, or on a surface without a
  lightmap, the vertex colour is added to the light as a glow instead: (light + vertex colour) times the texture.
  Fog applies as to any entity.
- **Entity settings.** `EntityColor`, `EntityTexture`, `EntityFX`, `EntityBlend`, `EntityShininess` and `PaintEntity`
  are accepted and change nothing. `EntityAlpha` 0 (or below) hides the level; any alpha above 0 draws it opaque. A copy
  (`CopyEntity`) shares the level, its lightmap switch and its ambient light: `BSPLighting` or `BSPAmbientLight` on
  either changes both. A level texture with alpha alone on its surface (no lightmap, or lightmaps off) is drawn
  blended; a masked one is alpha-tested, as in Blitz3D.
- **Collisions and picks** use the level's faces as a polygon target (`Collisions` method 2, `EntityPickMode` 2);
  patches collide with a coarser grid than they are drawn with, as in Blitz3D. Every hit reports surface 0 and
  triangle 0. The sphere and box methods use the entity's radius and box, as for any entity.

#### Where Bolt deliberately differs

| Case | Blitz3D | Bolt |
|---|---|---|
| File is malformed after a good header (lump outside the file, index out of range, tree with a loop, patch size not odd or not matching its vertex count, and the like) | reads outside its buffers; crashes or draws garbage | `LoadBSP` returns 0 and warns once, naming the reason (below) |
| No visibility lump | crashes at load | loads normally |
| No lightmap lump, or a face's lightmap index beyond the lightmaps present | crashes or reads garbage | that surface is treated as having no lightmap |
| No nodes lump (empty tree) | crashes | returns 0 with the warning |
| `gamma_adjust` above 1 (negative power of 0) | undefined byte from infinity | exponent is used as given; results are clamped to 0..255 |
| `EntityOrder` on a level (drawn without the depth buffer) | surfaces are drawn in the order a walk of the tree from the camera's position first reaches them, so with no depth test the picture changes as the camera moves | surfaces are drawn in their fixed load order; the level is still drawn in the ordered pass without the depth buffer |
| `BSPAmbientLight` outside 0..255 | channels overflow into each other (measured: `300,-5,127.6` gives 255,251,127) | each channel clamped to 0..255 (the same call gives 255,0,127); NaN counts as 0 |
| Visibility | faces hidden by the file's visibility data are not drawn | all drawable faces are drawn; the picture is the same because the data only hides what walls hide |
| `CopyInstance` on a level | (not a Blitz3D command) | an ordinary copy with a warning, as for MD2 |
| A level surface drawn blended (a texture with alpha alone on its surface) | drawn in place, in the order of the tree walk | goes to the queue of transparent things, drawn after the opaque ones |
| A level that describes far more geometry than its size can hold (faces sharing vertex ranges many times over) | builds it all, however large | returns 0 with the warning (see the limits below) |
| `EntityFX` or `BrushFX` with `$4000` or `$8000` (the private bits Blitz3D uses for its levels: no directional lights, vertex colours as glow) | undocumented, but passed straight to the render state | ignored: a mesh draws exactly as without them (Bolt's rule; the level keeps both effects for itself) |

The warning is `LoadBSP could not load "<file>": <reason>`, once per file name, where the reason is one of: `the
header is cut short`, `lump <n> lies outside the file`, `the level has no nodes`, `node <n> is out of range`,
`node <n> is reached twice`, `leaf <n> is out of range`, `leaf <n> lists faces outside the leaf face lump`, `the
leaves list more faces than the leaf face lump can hold`, `face <n> is out of range`, `face <n> has texture <t> out
of range`, `face <n> uses mesh vertices outside the mesh vertex lump`, `face <n> uses vertices outside the vertex
lump`, `face <n> has a patch size that is not valid`, `vertex <n> is not a finite number`, `face <n> has a patch
that leaves the number range`, `the faces describe more geometry than a file of this size can hold`.

Limits against hostile files: the file is at most 512 MB (as for every model); the leaves may name the leaf face
list's entries at most 8 times over in all; and the kept faces may describe at most one unit of geometry (a mesh
vertex, or a drawn patch point) per byte of the file. A real level uses about a quarter of a unit per byte, so no
valid level comes near these limits.

### Animation

`Animate`, `SetAnimTime`, the sequence commands and the animation reads behave as Blitz3D's animator, checked number
for number against real Blitz3D (keys in every mode, speed and transition, ping-pong across both ends, `UpdateWorld`
with elapsed 0 and negative, copies made in the middle of a transition, loaded `.x`, `.3ds` and `.b3d` models). Bones
(`.b3d`) and the blend between two MD2 frames are computed on the graphics card.

- **Key lookup is Blitz3D's as measured,** not as its source reads: the time is compared with the key frames as a
  float. A time of -0.5 with keys at -10, 0 and 10 blends between -10 and 0; a NaN time poses the last key.
- **NaN is kept** as everywhere: a sequence of no frames gives `AnimTime` NaN (one-shot gives 0), `Animate` with a NaN
  speed stops at the end of the sequence, and `UpdateWorld` with a NaN time leaves a looping animation at NaN on its
  last key, all as on real Blitz3D.
- **Odd values kept from Blitz3D:** `ExtractAnimSeq` with the last frame before the first makes a sequence of negative
  length; mode values above 3 play without wrapping; a negative mode never moves.
- **Where Blitz3D crashes, Bolt stops with an error.** `SetAnimTime` with a sequence number equal to the number of
  sequences, and `ExtractAnimSeq` from a sequence that does not exist, read past Blitz3D's arrays and crash it; Bolt
  stops with a runtime error of its own instead. `Animate` and `SetAnimTime` on an entity with no animation (including
  a child of a loaded model: only the root has the animation) stop with Blitz3D's own texts, `Entity has no animation`
  and `Entity has not animation`, which real Blitz3D gives in release builds too.
- **Freed parts of an animated model.** Blitz3D's animator keeps pointers to children freed with `FreeEntity`; Bolt
  skips them.
- **`CopyEntity` of an animated model** makes the copy's animations after the whole tree is copied. The result is the
  same as Blitz3D's, except when a program moved a bone with `EntityParent` to sit after its animated mesh and then
  copied a common ancestor: Blitz3D leaves that bone's slot in the copy stale or empty; Bolt gives the copied bone.
- **Bones:** one draw takes at most 128 bone matrices, fewer on a graphics card with little room for shader constants
  (OpenGL ES 3.0's minimum allows 32). A surface whose vertices use a bone beyond that is drawn unbent: its vertices as
  loaded, placed by the model like a model without bones. It is not an error, and the model's other surfaces still
  bend. A bone listed for a vertex with weight 0 does not count.
- **MD2 models** have their own clock (`AnimateMD2`, `MD2AnimTime`, `MD2AnimLength`, `MD2Animating`, checked number
  for number against real Blitz3D), apart from the entity animation (`AnimTime` of an MD2 model is -1, as in Blitz3D).
  In the engine these are `Md2Model.AnimateMd2`, `Md2AnimTime`, `Md2AnimLength` and `Md2Animating`. A mode with bit
  0x8000 set (any negative mode) starts a transition from a pose Blitz3D never kept, and Blitz3D crashes; Bolt blends
  from the pose being drawn, and that transition never ends.

### Collisions

`Collisions`, `EntityType`, `EntityRadius`, `EntityBox`, `UpdateWorld` and the `Collision...` reads are a line-by-line
port of Blitz3D's collision code (sphere, polygon and box methods; stop, slide and slide-without-climbing responses),
checked against real Blitz3D on scripted scenes for every method and response, with ellipsoids, scaled and rotated
targets, parents and children, corners, wedges and degenerate motion.

- **Last-digit variance near contact points.** A few values differ in the last printed digits, always where the
  sphere just touches something and cancellation magnifies the rounding: a collision time of 0.00568379 in Blitz3D
  against 0.00568284 here, a contact coordinate of 0 against -1.49e-8, a resting time of 0.00101885 against
  0.00101891 on a terrain. Which entity, surface and triangle was hit, and how many hits there were, are always
  Blitz3D's. A program that compares collision values for exact equality may see a different result.
- **At most 10 hits per entity per update,** as in the Blitz3D 1.98 build (the source also holds an older version with
  100). An entity that would need more slides is put back where it started that update.
- **A hidden entity keeps its own collision records.** In Blitz3D its records are taken from a shared pool, and later
  updates overwrite them, so `CollisionX` of a hidden entity read after another `UpdateWorld` shows some other
  collision's data. Bolt keeps the entity's last records unchanged until it is shown and updated again.
- **Freed entities answer 0.** `CollisionEntity` and `CollisionSurface` of a record whose entity has since been freed
  give 0, and `EntityCollided` skips freed entities. Blitz3D returns the freed entity's old handle or a dangling pointer.
- **Exact ties between two triangles** (a sphere or ray meeting the edge two triangles share, such as the diagonal of a
  cube face) can report the other triangle than Blitz3D: the rounding decides. The position and time are the same.
- **Extreme ellipsoids.** An `EntityRadius` with a y radius around 1e30 makes the scale used for ellipsoids underflow in
  single precision, so such an entity passes through polygon walls it hits in Blitz3D.

### Picking

`EntityPickMode`, `LinePick`, `EntityPick`, `CameraPick`, `EntityVisible` and the `Picked...` reads are ported and
checked the same way; every pick value matched real Blitz3D exactly.

- **The pick state is sticky, as in Blitz3D.** Only a polygon hit sets `PickedSurface` and `PickedTriangle`, so after a
  sphere or box hit they still show the last polygon pick's values. A miss sets `PickedEntity` to 0 and `PickedTime` to
  1 and keeps every other value. The same holds inside one collision update: a sphere or box hit found after a farther
  polygon hit keeps that polygon's surface and triangle. Equal-distance hits go to the entity that comes last in the
  entity tree.
- **`CameraPick` and viewports:** the point is taken in the camera's viewport without subtracting the viewport's
  position, as in Blitz3D. For a camera with `CameraViewport cam,40,30,200,100`, `CameraPick cam,40,30` is not the
  viewport's top-left corner; subtract the viewport's position yourself to pick under the mouse.
- **After the 3D display closes** (`Graphics`, `EndGraphics`), the `Picked...` values stay, as in Blitz3D, except
  `PickedEntity` and `PickedSurface`, which are 0 (Blitz3D keeps dangling pointers). A picked entity freed later also
  reads 0.
- `EntityVisible(src, dest)` looks from `src` to `dest`, as in Blitz3D: an obscurer around `dest` hides it, one around
  `src` does not.

### Terrain

Terrains store their heights, convert coordinates (`TerrainX/Y/Z`), answer `TerrainHeight` and collide exactly as
Blitz3D's, checked against real Blitz3D. Heights are one byte each (`height * 255` truncated, keeping the low byte), so
`ModifyTerrain t,x,z,2` reads back 0.996078 and 1000 reads back 0.0941177, as in Blitz3D. A grid position equal to
the size wraps to 0, as in Blitz3D.

- **Full detail instead of Blitz3D's level of detail.** Blitz3D re-triangulates terrains every frame, using fewer
  triangles far away (`TerrainDetail` sets how many). Bolt always draws every cell, in chunks of 64x64 cells, and skips
  chunks outside the view. So `TerrainDetail` has no visible effect (it is stored and warns once in debug mode), there
  is no popping, and heights, collisions and picks are the same as always. The picture follows the same triangle split
  as Blitz3D's collisions, so what is drawn is what is hit.
- **Shading.** A terrain with `TerrainShading` off is still lit, as if every point faced straight up, as in Blitz3D; it
  is not full bright.
- **`LoadTerrain` takes the brightest of red, green and blue** of each pixel, as real Blitz3D does (its manual says the
  red channel), with no scaling: the terrain has the image's size and the image's bottom row is z = 0. A 1x1 image is a
  valid one-cell terrain. A file whose header claims more than about 4 million pixels and which is too short to hold
  them (a BMP without all its rows; a PNG, JPG or other image shorter than its format can pack that many pixels into)
  returns the "Unable to load heightmap image" error without being decoded (Blitz3D would load a short BMP as a flat
  terrain).
- **Run-length BMP files are not read.** A BMP saved with RLE8 or RLE4 compression loads in Blitz3D; in Bolt it is
  "not loaded" as an image, a texture and a heightmap. Save such files uncompressed.
- **Sizes.** `CreateTerrain` and `LoadTerrain` accept powers of two from 1 to 16384; above that they stop with
  `Illegal terrain size`, where Blitz3D accepts the size and fails later. A terrain needs about 5 bytes per cell, plus
  the graphics card's memory for the chunks in view.
- **A copied terrain is an empty object,** as in Blitz3D: `CopyEntity` of a terrain gives an entity of class `Pivot`
  with the terrain's position, name and copied children, which draws nothing and is never hit. Unlike Blitz3D's pivot it
  accepts the model commands (`EntityColor`, `EntityTexture` and the like) without effect, and `TerrainSize` on it says
  `Entity is not a terrain` where Blitz3D's debug build says `Entity is not a model`.
- **Grid-line ties.** A pick or collision exactly on the line between two cells of different slope can report the
  other cell's normal (the rounding decides); the point and time are the same.
- **`ModifyTerrain` with realtime on** uses the terrain's own heights. Blitz3D reads them through whichever terrain was
  last drawn or collided with; the result is the same for a terrain that has been drawn.

### Sprites

Sprites (`CreateSprite`, `LoadSprite`, `RotateSprite`, `ScaleSprite`, `HandleSprite`, `SpriteViewMode`) are placed,
turned, blended and sorted as in Blitz3D, and are drawn with the other models (opaque ones first, transparent ones far
to near).

- A sprite at alpha 0 is still drawn and counted in `TrisRendered`, as in Blitz3D.
- `LoadSprite` picks the blend from the flags as given: masked (4) draws opaque with the mask, alpha (2) blends,
  anything else adds, as in Blitz3D. The sprite's size does not depend on the texture's size.
- A view mode outside 1 to 4 draws as mode 2 (fixed), as in Blitz3D.
- **Tweening quirk kept from Blitz3D:** a second `RenderWorld` with a tween below 1 before the next `CaptureWorld` moves
  a sprite's rotation and scale on again from the last tweened value.
- Mesh commands on a sprite stop with `Entity is not a mesh` (Blitz3D's debug check; its release build crashes).

### Planes

- **One polygon instead of Blitz3D's grid.** Blitz3D draws a plane as a grid of quads so that lighting and fog are
  computed at many points. Bolt draws one polygon covering the visible part of the plane, so lighting is computed at its
  3 to 6 corners: point and spot lights near a plane light it as a flat colour instead of a pool of light. Directional
  and ambient light look the same, and fog is computed per pixel, so distance fog looks right. The segment count of
  `CreatePlane` is kept and changes nothing. Blitz3D's grid also leaves a one-pixel crack down the middle column of
  some views, which Bolt does not.
- `CreatePlane` with segments outside 1 to 20 stops with `Illegal number of segments` in both modes; Blitz3D's release
  build creates the plane anyway.
- **A plane is not visible in a mirror** unless it is two-sided (`EntityFX 16`), as in Blitz3D: in the reflected view
  its triangles face away.
- Mesh commands on a plane stop with `Entity is not a mesh`, as for sprites.

### Mirrors

`CreateMirror` works as in Blitz3D: for each camera that sees a mirror, the scene is drawn a second time reflected
through the mirror's plane (y = 0 in the mirror's own space), and that picture is the background of the camera's normal
pass. As in Blitz3D there is no clipping at the mirror plane, so whatever is below it shows in the reflection, and the
ground is drawn over the reflection (usually with some alpha, as in the `tron` and `dragon` samples).

- **Half resolution.** The reflection is drawn into a picture half the viewport's width and height and stretched over
  it, so it is softer than the rest of the scene. Blitz programs always get half resolution; C# programs choose with
  `World.MirrorScale` (0.1 to 1, 1 for full resolution).
- **Depth is not shared with the normal pass.** In Blitz3D the reflection is drawn into the same depth buffer as the
  scene, so reflected geometry that ends up nearer than real geometry can hide it. In Bolt the reflection is a
  background and never hides anything. The mirrors of one camera do share depth among themselves, as in Blitz3D.
- **Cameras that keep the old picture** (`CameraClsMode cam,0,...`): opaque reflected objects cover the old picture
  exactly. Blended reflected objects (alpha, add, multiply) where nothing opaque was reflected behind them come out
  darker, or are lost for add and multiply, because the reflection is put over the old picture as one layer instead of
  object by object. The reflection's depth is always cleared; in Blitz3D a camera that keeps depth would test the
  reflection against the previous frame's depth.
- An odd viewport size can put the reflection up to half a reflected pixel off.
- Cube maps drawn with Bolt's own `RenderCubeMap` (or `World.RenderCubeMap` in C#) do not show mirrors.

### Cube maps

Textures made or loaded with flag 128 are real cube maps. `SetCubeFace` chooses which face the texture's buffer
addresses, and `SetCubeMode` how the cube is looked up, so the usual program (render six views, `CopyRect` each into a
face, as the `SetCubeFace` example in Blitz3D's manual does) works as written.

- **Faces and buffers as in Blitz3D:** `TextureBuffer` keeps one handle for frame 0 whatever face is selected, and the
  buffer's origin and viewport stay set across face changes. Frames above 0 of an animated cube map always address the
  forward face (1), and `SetCubeFace` acts only on frame 0, as in Blitz3D. A loaded cube map is six square faces side by
  side in one row; any other layout returns 0. Faces that are not square are refused (see the errors below).
- **Lookup per pixel.** Blitz3D computes the lookup direction at the vertices and blends it across each triangle; Bolt
  computes it at every pixel, so reflections on coarse meshes are smoother. Bolt also filters across face edges and
  uses mipmaps, so there are no seams.
- **`SetCubeMode`:** 1 is reflection (the default), 2 the surface normal, and 3, which Blitz3D's manual calls
  refraction, is the straight view direction through the point, as in Blitz3D (Direct3D 7 has no refraction). The
  value is used `And 3`, so 0 and other values draw as reflection, as in Blitz3D. Blitz3D's camera-space variants
  (values 4 to 7) are drawn as their world-space ones.
- **Sphere map and cube flags together (64 + 128)** draw as a cube map. Blitz3D samples the cube with the plain texture
  coordinates there, which gives a picture no program relies on.
- **`CopyRect` from the back buffer into a texture without flag 256** copies. On the reference machine real Blitz3D
  leaves such a texture black (a driver quirk); with flag 256 both copy.

### 3D errors

Every 3D handle is checked in release mode too, with Blitz3D's debug-mode texts (see [Errors](#errors)). Where real
Blitz3D has no check and would crash, read or write outside its arrays, or hang, Bolt stops with a text of its own;
all of them are in the table under [Messages of Bolt's own](#messages-of-bolts-own).

- **Before `Graphics3D`.** A 3D command run without a 3D display (before `Graphics3D`, or after `Graphics` or
  `EndGraphics` closed it) stops with `3D Graphics mode not set`. Blitz3D's release build crashes for most such
  commands and lets a few (such as `CreateCube`) run by accident. Entity handles from before `Graphics`, `Graphics3D`,
  `EndGraphics` or `ClearWorld` stop with `Entity does not exist`, as in Blitz3D's debug build.
- **Blitz3D's debug checks, now in both modes:** `Entity cannot be parented to itself!` (also for a descendant),
  `Entity is not a model or camera`, `Surface Index out of range` (`GetSurface`), `A mesh cannot be added to itself`
  (`AddMesh m,m`), `Illegal number of texture frames`, `Texture does not exist`, `Brush does not exist`,
  `Collision index out of range`, `EntityType ID must be in the range 0...999`, `Entity is not a camera`,
  `Entity is not a mesh` (mesh commands on a sprite, plane, terrain or mirror), `Entity is not a terrain`,
  `Entity is not a sprite`, `Entity is not an MD2 Model`, `Illegal number of segments` (`CreatePlane`),
  `Sound does not exist`, `Listener already created` and `No Listener created`. Blitz3D's release build skips
  them and crashes, hangs or (for the listener checks) plays against a default listener.
- **Blitz3D's runtime errors** (`Unable to load heightmap image`, `Terrain must be square`, `Illegal terrain size`,
  `Entity has no animation`, `Entity has not animation`) are the same in both programs.

### Driver quirks not copied

Real Blitz3D 1.98 on the reference machine does these; Bolt does the plain thing instead:

- `Text` into a texture with an alpha channel (flags 2 or 3) draws nothing there; Bolt draws the text.
- `CopyRect` from a texture with an alpha channel into one without copies nothing; Bolt copies (opaque).
- `Cls` on a texture made with flag 256 (video memory) does nothing; Bolt clears it.
- `LoadTexture(file,2)` after `ClearTextureFilters` (alpha but no colour) crashes; Bolt loads it, white with the
  file's alpha, and `TextureBuffer` of it gives 0 as in Blitz3D.
- `CopyRect` from the back buffer into a texture without flag 256 leaves the texture black; Bolt copies.

### Added commands: physics (3D)

Real Blitz3D has none of these; a program's own function of the same name replaces the command, as for any Blitz3D command.

| Command | Meaning |
|---|---|
| `EntityBody entity, mass# [, shape]` | Gives the entity a body sized from the entity itself. Mass 0 = static. |
| `FreeEntityBody entity` | Removes the body; the entity stays. |
| `WorldGravity x#, y#, z#` | Gravity for all bodies. None until called. |
| `PhysicsRate updates_per_second#` | How long one `UpdateWorld` is. Default 60. |
| `PushEntity entity, x#, y#, z# [, px#, py#, pz#]` | An impulse, once. Optional world point where it hits. |
| `ForceEntity entity, x#, y#, z# [, px#, py#, pz#]` | A force for the next update only; call every frame while it acts. |
| `TwistEntity entity, x#, y#, z#` | A turning impulse; x, y, z turn the body as pitch, yaw and roll in `EntitySpin` do. |
| `EntityVelocity entity, x#, y#, z#` | Sets the velocity, units per second. |
| `EntityVelocityX( entity )` | Reads it (x). |
| `EntityVelocityY( entity )` | Reads it (y). |
| `EntityVelocityZ( entity )` | Reads it (z). |
| `EntitySpin entity, pitch#, yaw#, roll#` | Sets the turning speed, degrees per second. |
| `EntityFriction entity, friction#` | 0 = ice, 1 = rubber. Default 0.5. |
| `EntityBounce entity, bounce#` | 0 = none, 1 = keeps bouncing. Default 0. |
| `EntityAsleep( entity )` | True when the body is at rest and not being simulated. |
| `WakeEntity entity` | Wakes it. |
| `CollisionForce#( entity, index )` | How hard collision `index` hit. |
| `CreateBallJoint( entity1, entity2, x#, y#, z# )` | Joins two bodies at a world point. |
| `CreateHingeJoint( entity1, entity2, x#, y#, z#, ax#, ay#, az# )` | Joins them at a point, turning only about the axis. |
| `CreateFixedJoint( entity1, entity2 )` | Welds them as they stand. |
| `CreateSpringJoint( entity1, entity2, length#, frequency#, damping# )` | Holds their centres `length` apart on a spring. |
| `JointLimits joint, min#, max#` | Limits a hinge, degrees from where it was made. |
| `FreeJoint joint` | Removes a joint. |

- **Repeatable, not identical everywhere.** The same build of a program on the same computer plays physics the same way
  every run (with `--fixed-time` and the same inputs). Another build can differ in the last digits, and a simulation
  magnifies them: a native exported app, an app with .NET inside, `bolt run`, another processor or another system.
  Measured: Emberwall's battles end with other kill counts in its native app than under `bolt run`. So compare an
  exported app's self-test with `bolt run` only for a game without 3D physics, and do not build lockstep multiplayer
  (each player simulating from the inputs alone) on these bodies: send positions and velocities instead. A game that
  needs deterministic physics can bring its own engine; Bolt is open source.
- **Gravity.** There is none until `WorldGravity`: bodies made before it float. A rule of thumb for a game that feels
  right is about 5 times the height of your player, downwards (a player 2 units tall: `WorldGravity 0,-10,0`).
- **Time.** `UpdateWorld` steps physics by 1/60 s for each unit of its time argument (`UpdateWorld 2` is 1/30 s);
  `PhysicsRate` changes how many units make a second. One `UpdateWorld` takes at most 10 steps of 1/60 s, so a huge
  time argument cannot hang the program: it simply simulates less time. A force from `ForceEntity` acts for the time
  actually simulated, as gravity does.
- **What the existing commands do to an entity with a body.** `EntityX`, `EntityPitch` and the rest read where the body
  is after `UpdateWorld`.
  - `PositionEntity`, `RotateEntity`, `MoveEntity`, `TurnEntity`, `TranslateEntity` and `PointEntity` on an entity with
    a dynamic body (mass above 0) teleport the body there at the next `UpdateWorld`; it keeps its velocity.
  - The same commands on a static body (mass 0) move it, and physics takes its velocity from the move: a platform moved
    a little every frame carries and pushes what stands on it. A static moved faster than 100000 units per second is
    repositioned without pushing anything. A static moved to a place that is not a number leaves the simulation (what
    stands on it falls), as below.
  - `ScaleEntity` resizes the body at the next `UpdateWorld`.
  - `HideEntity` (on the entity or a parent) takes the body out of the simulation, and so does scaling it to 0 on an
    axis or giving it a position or rotation that is not a number (static bodies too); `ShowEntity` (or a size, or a
    position and rotation that are numbers, again) brings it back, at rest where the entity is.
  - `FreeEntity` removes the body. `CopyEntity` does not copy it: the copy has no body.
  - No body of any kind, static or dynamic, can be given to an entity under a parent (at any depth) that has a dynamic
    body: `EntityBody` is refused with "EntityBody: a parent of this entity already has a body". A child with a static
    body that already had it before its parent got a dynamic body, or that was parented afterwards, moves with its
    parent and does not collide with it (nor with any dynamic body of its parents). A dynamic body does collide with
    the static body of its parent: a crate parented to a level or a platform rests on it.
- **Blitz collisions and physics.** An entity with a dynamic body is never a source in `Collisions`, but it can be a
  destination: a classic Blitz character (moved by the program, with `EntityType` and `Collisions`) is stopped by a
  physics crate and does not push it. To push things, the character needs a body of its own.
- **Collision reports.** After `UpdateWorld` the contacts of bodies are in the entities' collision lists:
  `CountCollisions`, `CollisionEntity`, `EntityCollided`, `CollisionX/Y/Z` and `CollisionNX/NY/NZ` work as for Blitz
  collisions. `CollisionTime`, `CollisionSurface` and `CollisionTriangle` give 0 for a physics contact.
  `CollisionForce` is how hard the contact pushed, as a force (a crate of mass 10 resting under gravity 20 gives about
  200); it is 0 for a Blitz collision. The contacts are those of the last physics step of the update: one record per
  touching pair, on both entities, every update while they touch. A sleeping body reports nothing.
- **`EntityBody` again** replaces the body (that is how a program changes mass or shape). The new body keeps the
  friction and bounce of the old one, and its velocity and spin when both are dynamic.
- **`EntityBounce`.** A bounce of b sends a body off at about b times the speed it arrived with (slightly less under
  gravity). An arrival slower than 1 unit per second (gravity / 9.81 when gravity is stronger than 9.81) does not
  bounce, so that things come to rest. Where two bodies touch, the larger bounce of the two is used.
- **`TwistEntity`** turns the same way round as `EntitySpin`: `TwistEntity e,0,1,0` raises the yaw.
- **The point of `PushEntity` and `ForceEntity`** must be given whole: all of px, py, pz, or none ("give all of px,
  py, pz or none"). A point that is not a number in all three counts as no point given.
- **Shapes.** With the default shape, a static `CreateCube` is a solid box and a static `CreateSphere` a solid ball.
  Once you edit a cube's mesh (`VertexCoords`, `AddVertex`, `AddTriangle`, `PositionMesh`, `ScaleMesh`, `RotateMesh`,
  `FitMesh`, `FlipMesh`, `AddMesh` into it), the default for it becomes its triangles; `ClearSurface` leaves no
  triangles, so the default is then a box. A `CopyMesh` of a cube is a new mesh, and so its own triangles. A static
  cube whose mesh you edit after giving it a body becomes its own triangles at its next rescale (an unedited
  `CreateCube` body stays a box). Any other static mesh is its own triangles (shape 2, which can also be asked for on
  a cube), and a terrain is its height grid. Triangles and grids must have mass 0, and are solid only on the side Bolt
  draws (a mirrored mesh too). A hull uses at most 64 of the mesh's points (for a round mesh the body is a little
  smaller than the picture). Hull and polygons need a mesh; a skinned or animated model gives its vertices as loaded.
  Mesh edits are used at the next rebuild only. `ScaleEntity` and `ModifyTerrain` rebuild the shape at the next
  `UpdateWorld`, once, at the cost of a first build (512 x 512 terrain about half a second). A body whose shape can no
  longer be built after a rescale or a terrain change (for example a hull squashed flat) leaves the simulation without
  an error, and returns when its shape can be built again. A terrain body of 1024 x 1024 needs several hundred MB of
  memory while it is rebuilt (about 760 MB after one build and one rebuild; 512 x 512 about 190 MB). Terrains larger
  than 1024 x 1024 cannot have a body, whatever the shape.
- **Joints.** `entity2` 0 is the world. The points are world points; a point more than 100000 units from the centre
  of its entity's body (of either entity's) is an error. A fixed joint keeps the two as they stand. A spring joins the
  centres, its fixed end at 0,0,0 for the world; its length may be at most 100000, its frequency is in swings per
  second and damping 1 means no overshoot. The frequency used is between 0.001 and 120: less is treated as 0.001, more
  as 120. The hinge angle is right-handed about the axis as given: about 0,1,0 it is a negative yaw, so to open as
  `TurnEntity`'s yaw does, use 0,-1,0. Limits are counted from where the joint was made, and `JointLimits` again
  replaces them. A door struck once bounces off its limit and swings back, unless something slows it or keeps pushing
  it. Two joined bodies, springs included, never collide with or report each other. A joint to the world or to a
  static body needs the other body to have mass; such a body cannot be given mass 0 until the joint is freed. Hiding
  a body (or scaling it to no size) suspends its joints until it is back. `EntityBody` again keeps them. Freeing
  either entity or its body removes them, and `JointLimits` on that handle is then an error, and `FreeJoint` does
  nothing. `Graphics3D` forgets every joint handle. While any joint exists, the whole world is solved in at least 4
  substeps per step, which roughly doubles the cost of a physics step.

### Added commands: physics (2D)

Real Blitz3D has none of these; a program's own function of the same name replaces the command, as for any Blitz3D command.

| Command | Meaning |
|---|---|
| `CreateBody( image, mass# [, shape] )` | A body the size of the image. Shape 3 = box (default), 1 = circle. Mass 0 = static. |
| `CreateBoxBody( width#, height#, mass# )` | A box body with no image. |
| `CreateCircleBody( radius#, mass# )` | A circle body with no image. |
| `CreateLineBody( x1#, y1#, x2#, y2# )` | A static line: floors, walls, slopes. |
| `FreeBody body` | Removes the body and its joints. |
| `PositionBody body, x#, y#` | Puts it there: a body with mass jumps there; a static body is moved there by the next update. |
| `RotateBody body, angle#` | Sets its angle, degrees. |
| `BodyX( body )` | Where it is (x). |
| `BodyY( body )` | Where it is (y). |
| `BodyAngle( body )` | Its angle, degrees, from -180 up to 180. |
| `DrawBody body [, frame]` | Draws the body's image at its place and angle. |
| `UpdateBodies [elapsed#]` | Steps 2D physics by one frame. |
| `BodyGravity x#, y#` | Gravity, pixels per second squared. None until called. |
| `PushBody body, x#, y# [, px#, py#]` | An impulse, once. Optional point where it hits. |
| `ForceBody body, x#, y# [, px#, py#]` | A force for the next update only; call every frame while it acts. |
| `BodyVelocity body, x#, y#` | Sets the velocity, pixels per second. |
| `BodyVelocityX( body )` | Reads it (x). |
| `BodyVelocityY( body )` | Reads it (y). |
| `SpinBody body, degrees_per_second#` | Sets the turning speed. |
| `BodySpin( body )` | Reads it. |
| `BodyFriction body, friction#` | 0 = ice, 1 = rubber. Default 0.5. |
| `BodyBounce body, bounce#` | 0 = none, 1 = keeps bouncing. Default 0. |
| `BodyBullet body, enable` | A small fast body that must not pass through moving bodies. |
| `BodyAsleep( body )` | True when the body is at rest and not being simulated. |
| `WakeBody body` | Wakes it. |
| `CountBodyCollisions( body )` | How many bodies it touched in the last update. |
| `BodyCollisionBody( body, index )` | The other body. |
| `BodyCollisionX( body, index )` | The contact point (x). |
| `BodyCollisionY( body, index )` | The contact point (y). |
| `BodyPick( x1#, y1#, x2#, y2# )` | The first body the line meets, or 0. |
| `BodyPickX( )` | Where the last `BodyPick` hit (x). |
| `BodyPickY( )` | Where the last `BodyPick` hit (y). |
| `CreateBodyPin( body1, body2, x#, y# )` | Pins two bodies at a point. Returns the joint. |
| `CreateBodyWeld( body1, body2 )` | Welds them as they stand. Returns the joint. |
| `CreateBodySpring( body1, body2, length#, frequency#, damping# )` | A spring between their centres. Returns the joint. |
| `BodyJointLimits joint, min#, max#` | Limits a pin, degrees. |
| `FreeBodyJoint joint` | Removes a joint. |
| `PixelsPerUnit pixels#` | Pixels per physics unit. Default 32. Only while no body exists. |

- **Units.** Everything is in pixels, pixels per second, degrees and degrees per second, as on the screen: y grows
  downwards and a positive angle turns clockwise, as `RotateImage` turns. Inside, physics works in units of 32 pixels;
  `PixelsPerUnit` changes that, but only while no body exists ("PixelsPerUnit: it can only be changed while no body
  exists"). Bodies of about 3 to 320 pixels across behave best at 32 pixels per unit.
- **Limits.** A body moves at most 2 units a step: at 60 steps a second that is `2 x PixelsPerUnit x 60` = 3840 pixels
  per second at the default scale. It turns at most 90 degrees a step, 5400 degrees per second. Asking for more (with
  `BodyVelocity`, `SpinBody`, a push or a force) is not an error; the body simply goes no faster. Only a speed far
  beyond any use is refused: above 10^15 units (or radians) a second, or a force that could give one within an
  update (see **Numbers**).
- **Gravity.** There is none until `BodyGravity`: bodies made before it float. Changing it to a different value wakes
  every sleeping body.
- **Time.** `UpdateBodies` steps physics by 1/60 s for each unit of its argument (default 1; `UpdateBodies 2` is
  1/30 s), in at most 10 steps, so a huge argument cannot hang the program: it simply simulates less time. An
  argument below 0.01 (0 or less included) takes no step, as 0 does; an argument that is not finite is the error
  "UpdateBodies: every number must be finite". Keep the argument steady from frame to frame: an `UpdateBodies 1`
  alternating with 0.1 or less can topple a stack.
- **A window, not `Graphics`.** The commands work from the first line of a program, as images do, without a
  `Graphics` call. With no window at all (Bolt's console mode) they stop with "This command needs a window".
- **Mass** is a plain number. `PushBody b, x, y` changes the velocity by x / mass, y / mass pixels per second;
  `ForceBody` is mass times pixels per second squared and acts in every step of the next `UpdateBodies` only (forces
  given before one update add up). With px, py the push or force acts at that point of the screen and also turns the
  body; give both or none ("PushBody: give both px and py or none"). A static body (mass 0) cannot be pushed, forced,
  given a velocity or spun: "PushBody: a static body (mass 0) cannot be moved this way", and the same for `ForceBody`,
  `BodyVelocity` and `SpinBody`. Its velocity and spin read 0 and it is never asleep.
- **Shapes.** `CreateBody` reads the size of the image's first frame and its handle once, when the body is made: the
  handle is the body's origin, the point `PositionBody` puts and `RotateBody` turns about. A later `HandleImage` or
  `FreeImage` leaves the body as it is. Shape 1 is a circle of radius half the smaller side, on the middle of the
  image; another shape is "CreateBody: shape must be 1 (circle) or 3 (box)". `CreateBoxBody` and `CreateCircleBody`
  have their origin at their centre and start at 0,0. A line's origin is its middle, and its angle starts at 0.
- **Moving bodies by hand.** `PositionBody` and `RotateBody` on a body with mass teleport it there at once; it keeps
  its velocity, and it and what is near it before or after the move wake. On a static body or a line, `BodyX`,
  `BodyY` and `BodyAngle` read the new place at once, and the next `UpdateBodies` moves it there at the speed that gets
  it there within that update; after it the body is exactly there, at rest, an ordinary static again. So a platform
  moved a little every frame carries and pushes what touches it, and stops pushing when it stops. A box resting on it
  slips a little before it keeps up, as a real one does (about 12 of 240 pixels on a platform moved 2 pixels a frame,
  friction 1, gravity 600). A move of more than 2 units (64 pixels at 32 per unit) or 90 degrees in one step is a jump:
  the body is put there and pushes nothing, and what it left or lands on wakes; so is a move followed by
  an `UpdateBodies` below 0.01, which takes no step. Things asleep on a ground that was only
  put in place at the start stay asleep when something lands elsewhere on it.
- **`BodyFriction`** may be 0 or more. Where two bodies touch, the square root of the product of their frictions is
  used. A box on a 20 degree slope under gravity 313.9 (9.81 units) slides more than 150 pixels in 2 s with frictions 0
  and less than 3 with frictions 1.
- **`BodyBounce`** is from 0 to 1; where two bodies touch, the larger bounce is used. An arrival slower than
  `PixelsPerUnit` pixels per second (32 at the default scale) does not bounce, so that things come to rest. A ball
  arriving at about 200 pixels per second with bounce 0.8 comes back at more than 150. Bounce 1 may send a body off very
  slightly faster than it came (about 3% on a single hit), although a ball dropped with bounce 1 never rises above
  where it was dropped.
- Setting **`BodyFriction`** or **`BodyBounce`** applies at once, also to things already touching, and wakes the body
  and what touches it.
- **`BodyBullet`.** Every body is kept from passing through static bodies and lines. A bullet is also kept from
  passing through thin bodies with mass, moving or not, at some cost: a ball of radius 3.2 at 3200 pixels per second
  goes through a wall of mass 1, 3.2 pixels thick, without it and is stopped with it. It does nothing on a static
  body.
- **Collision reports.** After `UpdateBodies`, `CountBodyCollisions` is the number of other bodies the body touched in
  any step of that update: one record per other body, on both bodies. Index 1 is the first. The point
  (`BodyCollisionX`, `BodyCollisionY`) lies midway between the two surfaces. A record needs a body with mass that is
  awake, so a sleeping body reports nothing, also where it rests on a static body or a line.
  An `UpdateBodies` that takes no step leaves the records as they were; `FreeBody` removes every record naming the body
  at once. An index outside 1 to the count is "Collision index out of range".
- **`BodyPick`** finds the first body the line from x1,y1 to x2,y2 meets, static bodies and lines included (a static
  is seen where it was put, even before the next `UpdateBodies`). A body the line starts inside is passed through, so
  a pick from inside a body finds what lies beyond it. After a miss `BodyPick` returns 0 and `BodyPickX`, `BodyPickY`
  read 0, 0.
- **Joints.** For a pin or a weld, body2 = 0 means the world; a spring needs two bodies (a spring to a fixed point is
  made to a static body). At least one of the two bodies must have mass. Joined bodies do not collide with each other.
  `FreeBody` frees the body's joints, and their handles then give "Body joint does not exist"; `FreeBodyJoint` wakes the
  joint's bodies.
  - `BodyJointLimits joint, min, max` gives the degrees body1 may turn (clockwise positive) relative to body2, or to the
    world, from where it was when the pin was made. A plank driven into a limit rests on the asked angle; one that
    reaches a limit slowly may stop up to 2 degrees short of it. A range under 4 degrees locks the pin at its lower
    limit. Only a pin has limits ("BodyJointLimits: only a pin has limits").
  - `CreateBodySpring` pulls the two bodies' centres towards `length` pixels apart, swinging `frequency` times a second;
    `damping` 0 lets it swing on, 1 is just enough to stop it overshooting. Frequency 0 makes a rigid rod; a frequency
    above 30 (half the 60 steps a second) is used as 30.
  - Things that swing (a pendulum, a see-saw) lose only 3% of their speed a second, so they swing for a long time
    before they fall asleep, and keep costing step time all the while.
- **`DrawBody`** draws the image the body was made from (by `CreateBody`) on the current buffer, its handle at `BodyX`,
  `BodyY` rounded to whole pixels, turned by `BodyAngle`. `Viewport`, `Origin` and the mask colour act as for
  `DrawImage`, and at an angle of exactly 0 it draws exactly what `DrawImage` draws. Turned, it is one quad in the
  sprite batch: no turned copy of the image is made. Errors: "DrawBody: this body has no image; make it with
  CreateBody", "DrawBody: the body's image was freed", "Image frame out of range".
- **Lifetime.** `Graphics`, `Graphics3D`, `EndGraphics` and the end of the run free every body and joint; their
  handles then give "Body does not exist" and "Body joint does not exist". The next body starts a new world, with no
  gravity and 32 pixels per unit.
- **Numbers.** A number that is not finite (as `1/x` gives for a float `x` of 0) is the error
  `<Command>: every number must be finite`, for example "PositionBody: every number must be finite". A finite number
  the physics cannot take (a size, place, push, force or speed too large or too small for the scale or the mass) is
  the error `<Command>: a number is too large or too small for the physics`.
- **2D and 3D.** The 2D bodies and the 3D bodies of `EntityBody` live in separate worlds that never touch:
  `UpdateBodies` does not step the 3D world and `UpdateWorld` does not step the 2D one.

## Sound

Blitz3D played sound through FMOD 3; Bolt plays it through OpenAL (the `Bolt.Audio` library), with its own decoders.
Sound cannot be read back beyond `ChannelPlaying`, so apart from that value, and from what is listed as measured below,
the behaviour follows FMOD 3's documented rules and is judged by ear.

- **Formats.** `LoadSound`, `Load3DSound` and `PlayMusic` play WAV (PCM, 8 or 16 bits, mono or stereo, and MP3 data
  inside a WAV), MP3 (and MP2) and Ogg Vorbis. The file's content decides its kind, the extension only when the content
  does not say. A missing, unreadable or broken file gives 0; a file cut short plays up to where it ends.
  `LoadSound` and `Load3DSound` also give 0 for a file larger than 512 MB, or one that decodes to more than 2^28
  samples (about 50 minutes of 44.1 kHz stereo). `PlayMusic` streams MP3 and Ogg Vorbis of any length, and gives 0
  for a WAV file larger than 512 MB. An Ogg Vorbis file whose headers declare tables far beyond what encoders write
  (more than 2^18 codebook entries or 2^22 codebook lookup values in all, or a codeword of 32 bits) gives 0 as well.
- **What is silent.** Tracker music (`.mod`, `.s3m`, `.xm`, `.it`), MIDI (`.mid`, `.midi`, `.rmi`), `.wma`, `.asf` and
  `.raw` files are not played: `PlayMusic` returns 0 and, in debug mode, writes
  `PlayMusic cannot play .xm files in Bolt` (with the file's extension, or `extension-less`) once per extension. CD audio
  is not played: `PlayCDTrack` returns 0 and writes `PlayCDTrack has no effect in Bolt`; Blitz3D returns a CD channel
  that always counts as playing. A program waiting for such music to end goes on at once.
- **`PlayMusic` of the same file again returns the same channel handle and starts it over,** as in Blitz3D (the name is
  compared ignoring case). A program that calls `PlayMusic "level.ogg"` at each level does not pile up streams.
- **Pitch.** `ChannelPitch` 0 holds the channel still and it keeps counting as playing until the pitch is raised again,
  as measured on Blitz3D. A pitch below 0 does the same in Bolt; FMOD may have played backwards.
- **Pan of stereo sounds.** FMOD pans a stereo sound by turning the far side down; Bolt turns both sides of the stereo
  picture together, so both stay audible. Mono sounds pan the same way in both.
- **A paused channel counts as playing,** and `FreeSound` stops the sound's channels, as in Blitz3D.
- **Old channel handles.** A channel that has ended stays ended: its handle answers `ChannelPlaying` 0 and every other
  command does nothing. Blitz3D reuses its channel objects, so an old handle there can control a later sound. A number
  that never was a channel handle stops with `Channel does not exist`; Blitz3D crashes.
- **Running out of voices.** Bolt has 256 voices; when all are busy, a new sound takes the voice of the oldest sound that
  does not loop. When every voice is held by a looping sound, `PlaySound` and `EmitSound` return a handle to a channel
  that has already ended; FMOD returns 0 there.
- **3D sound.** `CreateListener`'s rolloff, doppler and distance factors and `EmitSound` follow FMOD 3's model: the
  loudness is 1 up to one unit away and falls as `1 / (1 + rolloff * (distance - 1))` beyond, with no cut-off; the
  doppler shift uses a speed of sound of 340 units a second times the distance factor, which changes only the doppler
  shift, never loudness. Positions and velocities of the listener and of emitting entities are taken at each
  `RenderWorld`, as in Blitz3D. A 3D channel ignores pan.
- **2D and 3D sounds are kept apart as in FMOD.** `EmitSound` of a sound loaded with `LoadSound` plays it unpositioned,
  as a 2D sound (FMOD ignores 3D for such a sound; inferred from FMOD's rules, not measured). `PlaySound` of a sound
  loaded with `Load3DSound` plays it as a 2D sound in Bolt; FMOD would place it at its default position.
- **Freeing.** A channel started by `EmitSound` keeps playing after its entity is freed, at the entity's position at the
  moment of `FreeEntity`, standing still. Freeing the listener (or a copy of it) puts the sound system's listener back at
  the origin, as Blitz3D does.
- **Listener checks in both modes.** `EmitSound` without a listener stops with `No Listener created`, and a second
  `CreateListener` with `Listener already created`, also in release mode. Blitz3D checks these in debug mode only; its
  release build plays against a default listener at the origin.
- **Muffling and reverb** are Bolt's own commands: see [Sound effects](#sound-effects).
- **No sound device, or `bolt run --mute`:** everything plays silently and every channel still ends when it would have,
  so `ChannelPlaying` loops behave the same.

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
- **Fonts on Linux and macOS.** The default font there is not Windows' bitmap Courier (the file belongs to Windows)
  but Bolt's built-in pixel font, ProggyClean, drawn pixel by pixel for this size, in the same cell: 13 pixels high and
  8 wide, so everything a program measures or positions is the same and only the letter shapes differ (its baseline is
  one pixel higher). Outline fonts lose strokes at this size when cut to whole pixels without Windows' hinting (Apple's
  Courier broke "e" and "n", Menlo dropped the left stem of "m", Courier New almost vanishes), so none is used for it.
  `LoadFont "courier"` (and Fixedsys, Terminal, Lucida Console, Consolas) gets the first installed of Liberation Mono,
  Cousine, DejaVu Sans Mono, Noto Sans Mono, Menlo, Courier and Courier New. `LoadFont` looks in the system's font folders; a family that is not installed is replaced by
  one drawn to the same widths where there is one (Arial by Liberation Sans or Arimo, Courier New by Liberation Mono
  or Cousine, Times New Roman by Liberation Serif or Tinos), then by the nearest common family (Helvetica, DejaVu,
  Noto), then by Arial's replacement, then by any installed font. `LoadFont` returns 0 only when the machine has no
  usable font at all.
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
- **JPEG pixels are not bit-identical.** Bolt and Blitz3D decode JPEG files with different decoders, so single pixels
  of a `.jpg` image or texture differ by 1 to 3 per channel, and Bolt's are slightly brighter on average (measured on
  OpenArena textures: 18.6 against 17.8, 44.3 against 43.5 mean channel value).

## File names on Linux and macOS

Blitz programs are written for Windows: `media\Ship.PNG` for a file called `Media/ship.png`, sometimes a drive
letter. They run unedited on Linux and macOS. Wherever a program, an `Include` or a model file names a file or a
directory:

- **Either separator.** `\` and `/` both separate directories, on every system.
- **Any case.** A name that exists as written is used as written. Otherwise each part of the path is looked for
  without regard to case, from the left; if two entries differ only in case (possible only off Windows), the one that
  sorts first by character code wins (capitals before small letters). A part that exists in no case is kept as
  written, so a new file gets the name the program wrote, inside the directories found.
- **Drive letters are dropped.** There are no drives: `C:\games\a.png` is `/games/a.png`, and `C:a.png` is `a.png`
  in the current directory. A network name (`\\server\share\a.png`) is `/server/share/a.png`. `ReadDir ""` lists `/`.
- **What a program gets back is the system's own form.** `CurrentDir()` ends with `/` there (with `\` on Windows),
  and `NextFile` gives names in the case they have. A program that adds a name to `CurrentDir()` works; one that
  searches the result for `\` does not.
- **Characters Windows refuses.** `WriteFile`, `OpenFile`, `ReadFile`, `CreateDir` and the target of `CopyFile` do
  nothing (and answer 0) for a name with `* ? " < > |` or a control character, as on Windows, although these systems
  would take it.
- **`DeleteFile` keeps Windows' two refusals:** a file the program itself has open, and a read-only file (one the
  user may not write), are not deleted. A file that another program has open is deleted on these systems and not on
  Windows.
- **The program's own main file** is named to `bolt` on the command line in the system's own way; nothing is mapped
  there.

## How an exported game saves

`bolt run` and the IDE read and write files beside the program, as Blitz3D does. An exported game cannot: an installed
app's folder is often read-only, and writing into a signed Mac app breaks its signature. So an exported game sees
**one folder**, its packed `game` folder, but **reads from the player's save folder first and writes only there**.
The game's code does not change. The save folder is named by the game's export id: `~/Library/Application
Support/<id>` on macOS, `%APPDATA%\<id>` on Windows, `$XDG_DATA_HOME/<id>` (or `~/.local/share/<id>`) on Linux. It is
made when the game first writes something.

| The game does | What happens |
|---|---|
| `ReadFile`, `LoadImage` and all other loading, `FileType`, `FileSize` | The saved file if there is one, else the packed one |
| `WriteFile`, `SaveBuffer`, `SaveImage`, `CreateDir` | In the save folder. Folders the game has are made there when needed |
| `OpenFile` (reads and writes) | A packed file is copied to the save folder first |
| `CopyFile` | Reads by the first rule, writes by the second |
| `ReadDir` | Both folders together, each name once |
| `DeleteFile`, `DeleteDir` | Only in the save folder. A packed file stays, as on a read-only disk |
| `CurrentDir`, `ChangeDir`, `SystemProperty("appdir")` | The packed `game` folder; moving about works as before. A full path into that folder follows these same rules |
| A full path elsewhere | Untouched (the save folder's own full path too) |

- Files that models name (textures, `.mtl` files, glTF buffers and images) follow the reading rule as well, so a
  texture put in the save folder replaces the packed one.
- So a game that writes `save.dat` and reads it back works unchanged; after `DeleteFile "save.dat"` it reads the
  packed `save.dat` again if the game shipped one.
- A runtime error in an exported game is shown in its window ("The game stopped", the message, the file and line)
  until a key is pressed, and written to `last-error.txt` in the save folder with the game's name, version and the
  time.
- Two copies of a game running at once share one save folder, as two copies of a program share its folder today.
- To look at what a game saved, or to test it with an empty save folder, set `BOLT_SAVES=<folder>` before starting the
  exported game: its start-up code takes the save folder from there. Hosts that run programs themselves set
  `BlitzRunOptions.SaveFolder`; null (the default) keeps files beside the program.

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

## Networking (TCP and UDP)

- **`SendUDPMsg` without a port** sends to the stream's own port, as the help says. Blitz3D's code byte-swaps that
  port and sends elsewhere (8080 goes to 36895).
- **Writes give up.** A TCP write gives up when no byte of it can go out for the read timeout of `TCPTimeouts`
  (10 seconds when it is 0 or less), and a `SendUDPMsg` when its message cannot go out for that long; either fails
  the stream: `Eof` gives -1 from then on. A peer that reads slowly but steadily never makes a write give up. Blitz3D
  can wait forever on a peer that stops reading.
- **`OpenTCPStream` gives up after 21 seconds** on every system and returns 0. Blitz3D waits as long as the system
  does (about 21 seconds on Windows, longer elsewhere). A refused port returns 0 without that wait, as in Blitz3D
  (on Windows after about 2 seconds, because the system tries again).
- **IPv4 only.** A name with no IPv4 address counts 0 in `CountHostIPs` and does not open, as in Blitz3D.
  `localhost` is 127.0.0.1 even where the system lists the IPv6 address first.
- **Sending to 0.0.0.0 fails** on every system, as on Windows (Linux would deliver it locally).
- **A negative accept timeout acts as 0.** In Blitz3D it breaks the server for good.
- **Bad handles are checked in release mode too**, with Blitz3D's debug texts (`TCP Stream does not exist`,
  `UDP Stream does not exist`, `TCP Server does not exist`, `Host index out of range`).
- **Ports keep their low 16 bits**, as in Blitz3D: `CreateTCPServer(port + 65536)` listens on `port`.

## Multiplayer (net game commands)

The 14 commands (`StartNetGame`, `HostNetGame`, `JoinNetGame`, `StopNetGame`, the player commands, `SendNetMsg`,
`RecvNetMsg` and the four `NetMsg...` functions) work between Bolt programs on Windows, Linux and macOS. They do not
use DirectPlay, so a Bolt program cannot play with a program running in real Blitz3D. What the program sees (return
values, message types 100, 101, 102 and 200, the order of `RecvNetMsg`) follows Blitz3D's source. Modem and serial
games are not offered.

- **No dialog.** `StartNetGame` names the game by `AppTitle` (else by the program's file name) and searches the local
  network for a game of that name for one second. None found: it hosts (2). One found: it joins (1). Several: it lists
  their addresses and asks for a number at the text cursor (in the console without a window); anything else returns
  0. `bolt run` changes this with `--net-host` (host without searching), `--net-join <address>` (join there without
  searching) and `--net-port <n>` (the first port). Two copies started on one machine within the same second both
  host, as neither has found the other yet.
- **`JoinNetGame`** with an empty address searches as `StartNetGame` does, but returns 0 when nothing is found. The
  address may be an IP or a host name, with or without `:port`. Without a port it asks that address which port its
  game is on, and when nothing answers in one second it tries the eight ports in turn. It can wait long: a host name
  is resolved by the system with no time limit of Bolt's. An IP without a port whose host does not answer costs one
  second of asking, then up to 5.25 seconds for each of the eight ports to refuse the connection: about 43 seconds.
  If something there accepts the connection but never answers, each port can cost up to another 5 seconds: about 83
  seconds. IPv6 addresses do not work with the default settings, since the game binds IPv4 only.
- **Ports and the firewall.** A host listens on TCP port 47700, or the next free one up to 47707, and answers searches
  on the UDP port of the same number. Every joiner listens too (on a port the system chooses), so that it can become
  host. Both bind every network interface, so Windows may show its firewall prompt on the host and on joiners. A
  joiner whose prompt was refused still plays but cannot become host: when it is the one that should take over, the
  others receive 200.
- **TCP underneath.** The host relays every message. `reliable=0` is accepted: such a message still arrives, in order,
  and is dropped only when a queue is full. When a reliable message or a system message no longer fits in a machine's
  inbox (its program has not called `RecvNetMsg` for a long time), that machine leaves the game and gets 200; the
  others get 101 for its players.
- **Player ids** are `machine * 65536 + n` (the host is machine 1). DirectPlay's ids are arbitrary numbers; programs
  that treat them as opaque see no difference.
- **A broadcast is handed out once on each machine**, not once per local player there, as DirectPlay may do. This only
  matters to a machine with several local players.
- **Host migration.** When the host leaves or its machine is lost, the remaining machine with the lowest number
  becomes host and gets 102, and the others reconnect to it within five seconds. Messages that were on their way
  through the old host are lost, reliable ones too. There is only one candidate: if it is gone too, everyone gets 200.
  A machine that alone lost its link to a host that is still there gets 200 and the game goes on without it.
- **Rare cases.** If a joiner loses its link and the host dies before that joiner has noticed, the game can split into
  two games, each with its own host; nobody crashes or waits forever. After a host change one machine can read 101
  and then 100 for the same player (when the old host died while passing that player on); the player tables agree in
  the end.
- **No authentication.** Anyone on the network who knows the game name can join and take the free places. Such a
  player cannot crash the others, stop them or use up their memory: every message is checked, every queue is
  bounded, and every connection has time limits that hold even when the other side stops reading. Two things such a
  player can do: machine numbers are never reused and end at 32767, so about 32,000 joins and leaves make a game
  refuse further joins until it is hosted again; and the cap of 16 unanswered connections also applies to a joiner's
  migration listener, so an outsider can make a migration fail for the honest machines, which then receive 200.
  Connections that are closing after a goodbye are bounded by time (one second each), not by count.
- **Limits.** What happens beyond each limit:

  | Limit | Value | Beyond it |
  |---|---|---|
  | Machines in a game | 32 | the join is refused |
  | Live players per machine | 64 (65535 ever, in one game) | `CreateNetPlayer` returns 0 |
  | Player name, game name | 255 bytes | the command returns 0 |
  | Message data | 1 MiB | `SendNetMsg` returns 0 |
  | Inbox of a machine | 4096 messages and 16 MiB | an unreliable message is dropped; otherwise this machine leaves with 200 |
  | Waiting to send, per connection | 4 MiB plus one message | an unreliable message is dropped; otherwise the host removes that machine (a joiner treats its link to the host as lost) |
  | Connect | 5 seconds per address | the join returns 0 |

## Errors

- **Checks are always on.** Bad image, font, buffer, entity, texture and brush handles, frame numbers, array
  subscripts and fast pixel coordinates stop the program with Blitz3D's debug-mode messages (`Image does not exist`,
  `Image frame out of range`, `Buffer does not exist`, `Font does not exist`, `Entity does not exist`,
  `Parent entity does not exist`, `Entity is not a model` and the like, `Texture does not exist`,
  `Brush does not exist`, `3D Graphics mode not set`, `Array index out of bounds`, `Pixel out of range`), in release
  mode too. Blitz3D's release builds skip these checks and crash or misbehave instead.
- **A loader that fails unexpectedly.** If reading a model file ever raises an error inside Bolt's own loader (a bug,
  not a bad file: a broken or truncated file simply fails to load), `LoadMesh`, `LoadAnimMesh` and `LoadAnimSeq` do
  not stop the program: they return 0 (or the unchanged sequence count), as for a file that cannot be loaded, and in
  debug mode write once `<Command> could not load "<file>": the loader failed unexpectedly (<error type>: <message>)`
  to the debug log.
- **Compile errors** are found at the same line as Blitz3D's, but a few are worded differently (for example a `Next`
  without `For` inside an unclosed `If` reports the missing `EndIf`; unbalanced brackets report `Expecting ')'` at the
  end of the expression instead of `Mismatched brackets`).

### Messages of Bolt's own

Where Blitz3D crashes, hangs, writes outside its memory or has no message, Bolt stops with one of these runtime errors.
A text marked "(Blitz3D's text)" is one Blitz3D uses elsewhere, applied here where Blitz3D has no check.

| Command | Text | What Blitz3D does |
|---|---|---|
| `ScaleImage`, `ResizeImage`, `RotateImage`, `TFormImage` with an empty (zero scale) or too big result; `Dim` with a negative size; a freed or invalid timer handle | `Memory access violation` | crashes or misbehaves |
| a string longer than 256 MB, a file read of a length that cannot be allocated, a huge bank; `CreateTexture`, `CreateTerrain` when memory runs out | `Out of memory` | crashes |
| `CreateBank`, `ResizeBank` with a negative size | `Illegal bank size` | crashes |
| `CopyStream` with a buffer size below 1 or above 1 MB | `Illegal buffer size` | crashes |
| `CreateTimer` with 0 or less | `Timer frequency must be positive` | crashes |
| an extreme number of `Insert` operations | `Too many objects of one Type (no room left in the list's order)` | no such limit |
| runaway recursion, more than a million pending `Gosub`s | `Stack overflow!` (Blitz3D's text) | crashes |
| `ExecFile` | `ExecFile is not supported` | starts the program |
| any drawing command, on a graphics device that cannot compile one of Bolt's shaders | `The graphics device could not build a shader: ` and the driver's message | does not arise (no shaders) |
| a graphics command on a host without a window (tests and tools only) | `This command needs a window` | (always has a window) |
| `CreateSphere` with segments outside 2 to 100; `CreateCylinder`, `CreateCone` outside 3 to 100 | `Illegal number of segments: <n> (allowed 2-100)` (or `3-100`) | debug build: `Illegal number of segments`; release build: a broken mesh or a crash |
| `GetMatElement` with a negative row or a column outside 0 to 2 | `GetMatElement index out of range` | reads outside the matrix |
| `DeltaYaw`, `DeltaPitch`, `AlignToVector` with a bad entity | `Entity does not exist` (Blitz3D's text) | crashes |
| any surface command with a bad surface handle, or a surface whose mesh every model has freed | `Surface does not exist` | crashes |
| `VertexCoords`, `VertexNormal`, `VertexColor`, `VertexTexCoords` with a bad index or set | `Vertex index out of range`, `Texture coordinate set out of range` (Blitz3D's texts) | writes outside its arrays |
| `TriangleVertex` with a bad triangle or corner | `Triangle index out of range`, `Triangle corner out of range` | reads outside its arrays |
| `TextureBuffer` with a frame the texture does not have | `Texture frame out of range` | stops with an error |
| `TextureWidth`, `TextureHeight` of the empty texture `GetBrushTexture` gives for an empty layer | `Texture has no frames` | crashes |
| `EntityTexture`, `BrushTexture`, `GetBrushTexture` with a layer outside 0 to 7 | `Texture index out of range` | writes outside its arrays |
| `CreateTexture` with a side below 1 or larger than the graphics card allows; a cube map (flag 128) whose sides differ, such as `CreateTexture(64,32,128)` | `Illegal texture size` | a cube map with unequal sides has no frames, and `TextureWidth` or `TextureBuffer` then crashes |
| `SetCubeFace` on a texture that is not a cube map | `Texture is not a cube map` | accepts it and crashes at the next use of the buffer |
| `SetCubeFace` with a face outside 0 to 5 | `Illegal cube face` | accepts it and crashes at the next use of the buffer |
| `Collisions` with a source or destination type outside 0 to 999 | `Collisions type must be in the range 0...999` | writes outside its table of rules |
| `CreateTerrain`, `LoadTerrain` with a size above 16384 | `Illegal terrain size` (Blitz3D's text) | accepts it and fails later |
| `CreatePlane` with segments outside 1 to 20, in release mode | `Illegal number of segments` (Blitz3D's debug text) | creates the plane |
| `StopChannel`, `PauseChannel`, `ResumeChannel`, `ChannelPitch`, `ChannelVolume`, `ChannelPan`, `ChannelPlaying` with a number that never was a channel | `Channel does not exist` | crashes |
| `EmitSound` with a bad sound handle | `Sound does not exist` (Blitz3D's text) | does not check; crashes |
| `SetAnimTime` with a sequence number equal to the number of sequences; `ExtractAnimSeq` from a sequence that does not exist (on an entity that has an animation) | `Animation sequence does not exist` | reads outside its list of sequences |
| `DrawMovie`, `MovieWidth`, `MovieHeight`, `MoviePlaying` with a number that is not an open movie | `Movie does not exist` | does not check; crashes |

## Movies

`OpenMovie`, `DrawMovie`, `MovieWidth`, `MovieHeight`, `MoviePlaying` and `CloseMovie` work, on every system.

- **Format.** Bolt plays MPEG-1 `.mpg` files (MPEG-1 video, MP2 sound) with its own decoder; a file must begin with an
  MPEG pack header or sequence header. Blitz3D plays whatever the machine's DirectShow decodes. Any other file gives 0
  from `OpenMovie`. To convert one: `ffmpeg -i in.avi -c:v mpeg1video -q:v 4 -c:a mp2 -f mpeg out.mpg`.
- **Time stamps are ignored.** Frame `n` shows at `n / rate` and the sound starts with the first frame, so an offset
  between them is lost; picture and sound keep their own clocks and are never brought back together.
- **`DrawMovie` never waits** for the next frame (a loop without `Flip` or a timer runs as fast as it can). It handles
  window events as `Flip` does, so a slow back-buffer loop may show a frame that is not finished yet (as input commands
  do in Bolt). After a stall of more than a second the picture jumps ahead to a key picture when the key pictures seen
  so far were at most a second apart, else it decodes through.
- **Pixel aspect ratio is ignored.** The program chooses the rectangle. Quantiser matrices that a repeated sequence
  header sets in the middle of a stream are ignored (as in the decoder Bolt's is ported from).
- **Limits.** A picture is 16 to 2048 pixels a side and no larger than the graphics card's largest texture; 64 movies
  can be open at once. `OpenMovie` gives 0 beyond a limit.
- **`Origin` and `Viewport` do not apply** to `DrawMovie`, as in Blitz3D's source; the picture is clipped to the buffer only.
- `Graphics`, `Graphics3D` and `EndGraphics` close every open movie. A movie's sound plays to its own end after the last
  frame unless `CloseMovie` is called.

## Not implemented

`CallDLL` and `RuntimeStats`. Programs that
use them still compile; they stop with `Command 'CallDLL' is not implemented yet` (with the command's name) at the
first such call. `bolt check program.bb` lists them in advance. The full list is in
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

## Commands Blitz3D does not have

Bolt has 175 commands of its own. The 61 for physics are described above, under
[Added commands: physics (3D)](#added-commands-physics-3d) and [(2D)](#added-commands-physics-2d); this section
describes the other 114 (50 for pictures and lighting, five for sound effects, `GetCameraZoom`, `ExitCode`, the
three that name the system, the seven for saved settings, 29 for a GUI, 14 for maths and
four for tweaks), and two of Blitz3D's commands that are given something more (`MoveEntity` an optional
origin, `TextureCoords` the values 2 and 3). Blitz3D users bolted these things on with add-on libraries;
here they are part of the engine. They are building blocks: there is no ready-made water object, but water, mirrors,
glass, heat haze and an underwater view are each a few lines.

- **Programs that do not use them are unchanged** (rule 7 of the policy above). A program that uses them does not run
  on real Blitz3D, which does not know the names. None of the names is a Blitz3D command or a name used by a program
  bundled with Blitz3D ([`reports/m5-command-names.md`](reports/m5-command-names.md)).
- **Errors** stop the program in debug and release mode, as Bolt's other checks do: a bad handle (`Entity does not
  exist`, `Texture does not exist`, `Camera effect does not exist`), a handle of the wrong kind (`Entity is not a
  camera`, `Entity is not a light`, `Entity is not a model`), a value out of range (the text names the command and
  the range). Every command that needs the 3D display stops with `3D Graphics mode not set` without it; a command
  that takes a handle checks the handle first, so a bad handle gives the handle's error even then.
- **Warnings** are for settings that can have no effect. They go to the debug log in debug mode only, once per run
  for each kind, and the program goes on.
- **Samples.** Six short programs in `samples/blitz` (each a folder with its `main.bb`) show the parts one at a time: `monitor`, `mirror`,
  `lake`, `bumps`, `shadows` and `effects`. The island in `samples/blitz/island` uses almost all of them
  together. The small test scenes in `tests/Bolt.Blitz.SmokeTests/EffectScenes` (one feature each, 320 x 240, about
  30 lines) show the commands the samples leave out. Each entry below names one place to look.

In the signatures, `#` marks a float, `$` a string and anything else an integer handle or number, as in Blitz3D's
manual; a part in `[ ]` may be left out.

### Lighting

- **`LightingMode mode`**: how the world is lit from the next render on: 0 per vertex (Blitz3D's way), 1 per pixel,
  with the same light formula. `Graphics3D` starts each world from `bolt run --pixel-lighting` (off by default).
  Error: `LightingMode must be 0 or 1`. Some surfaces are always lit per pixel whatever the mode says: those with a
  normal map, a specular map, a distortion or fresnel layer, a texture placed by screen or world position
  (`TextureCoords` 2 or 3), sway, or that receive shadows from a light reaching them. Sample: `bumps`.

### Rendering into textures, mirrors and water

- **`RenderCamera camera, texture [, frame]`**: draws what the camera sees into that frame of the texture (0 by
  default), now. The camera's viewport is in pixels of the texture and clipped to it; a camera whose viewport was
  never set fills the whole texture. It works on a hidden camera (`HideEntity` keeps a helper camera out of
  `RenderWorld`). The surfaces that show that frame of the texture are left out, and so are `CreateMirror` mirrors;
  the camera's own effects run. Pending 2D drawing and drawing into texture buffers reach the textures first, as for
  `RenderWorld`, and the texture's buffer reads the picture afterwards. Nothing on the display changes. Errors:
  `Entity is not a camera`, `Texture does not exist`, `The scene texture cannot be drawn into`, `Texture is a cube
  map` (use `RenderCubeMap`), `Texture frame out of range`. Sample: `monitor`.
- **`RenderCubeMap entity, texture`**: draws the world around the entity into the six faces of frame 0 of a cube
  texture (flag 128), now: each face is a 90-degree view from the entity's world position. The entity and its
  children are left out of their own map, hidden or not, and so are whatever shows the cube and mirrors. A camera
  gives its range, fog, clear colour and clear mode; any other entity sees 1 to 1000 without fog, cleared to black.
  Camera effects do not run. Errors: `Entity does not exist`, `Texture does not exist`, `Texture is not a cube map`.
  Sample: the island (the pool and the brook, drawn once while it is built); scene `rendercubemap.bb`.
- **`MirrorEntity entity, source, surface`**: places the entity at the mirror image of the source in the surface
  entity's plane: its local XZ plane through its position, its +Y side the front, as for `CreateMirror` and
  `CreatePlane`. The entity's transform becomes a true mirror image; a camera placed so draws the scene the right way
  out. It does not follow afterwards: call it again each frame, after the source moves. `ScaleEntity` on the entity
  ends the mirroring. The source may be the entity itself. With a scale of 0 on an axis or a position that is not a
  number there is no mirror image: the entity is left as it was and debug mode writes `MirrorEntity produced NaN: ...`
  once. Errors: `Entity does not exist` (for each of the three handles), `MirrorEntity: an entity cannot be mirrored
  in itself` (the surface is the entity). Samples: `mirror`, `lake`.
- **`CameraClipPlane camera, surface`**: from the next render on, the camera draws nothing below the surface entity's
  local XZ plane (the +Y side is drawn), in `RenderCamera` and mirror passes too. Any entity will do, hidden or not;
  moving it moves the plane. 0 switches clipping off, and so does freeing the surface entity. Errors: `Entity is not
  a camera`, `Entity does not exist`. Samples: `mirror`, `lake`.
- **`MoveEntity entity, x#, y#, z# [, origin]`** (Blitz3D's command with one more argument): with an origin entity,
  the entity is put at the point (x, y, z) measured from the origin's world position along the origin's world axes,
  scale ignored; the entity's own rotation is left alone (`PointEntity` does the looking). Origin 0, the default, or
  the entity itself is Blitz3D's `MoveEntity`. Error: `Entity does not exist`. No sample uses the origin; the tests
  `MoveEntityOriginTests` and `World3DEntityMoveOriginTests` show it.
- **`SceneTexture()`**: a texture that always shows the picture behind the surface being drawn: the refraction under
  water or behind glass. Put it on an entity or brush like any texture, usually with `TextureCoords tex, 2`. Surfaces
  that show it are drawn after the rest of their camera's picture, far to near, from one copy of the picture taken at
  that point, so two of them do not see each other. A transparent entity that one of them may stand in front of (the
  line from the camera to the entity's position passes through its box) is drawn before the copy and seen through it;
  any other transparent entity is drawn after them, over them, and so are entities with an `EntityOrder` below 0. So
  the beams of a lamp under water are drawn over the water's surface seen from below, and seen through it from above.
  It is the same handle every time until the 3D mode closes. The
  program does not own it: `FreeTexture` and `ClearWorld` leave it alone. `TextureWidth` and `TextureHeight` give
  the display's size. Error: `The scene texture cannot be drawn into` (`TextureBuffer`, `RenderCamera`,
  `SetCubeFace` on it). Sample: `lake`.

### Texture roles and placement

- **`TextureRole texture, role`**: what the texture does on every surface it is on (for every handle and frame of
  it): 0 colour (the default, Blitz3D's only kind), 1 normal map, 2 specular map, 3 distortion. Roles 1 to 3 add no
  colour and do not make a surface transparent. A layer with a role works only while its blend is not 0. Error:
  `TextureRole must be 0 to 3`. Warning: `TextureRole has no effect on a cube map` (a cube map always adds colour).
  - *Normal map* (1): bends the surface's normal per pixel, so the surface answers the scene's lights and its
    cube-map reflections follow the bumps. Red bends towards the texture's right (+U), green towards its top ("green
    up"), blue away from the surface, each read as (value - 128) / 127: (128,128,255) is flat. Only the first normal
    map of a surface counts. The strength is in the picture: there is no setting for it. `TextureBlend 4` (DOT3) is
    the older kind of bump mapping and stays as it was. Sample: `bumps`.
  - *Specular map* (2): scales the surface's shininess per pixel by the texture's red (255 full, 0 none). It does
    nothing while the shininess is 0, which is the default: debug mode warns once, `A specular map has no effect on a
    surface with shininess 0: give the surface some shininess`. Sample: the island (the cave and the wet stones);
    scene `specularmap.bb`.
  - *Distortion* (3): shifts where the screen-placed layers (`TextureCoords` 2) of the same surface are looked up:
    red to the right, green down the picture, read as (value - 128) / 127. Several distortion layers add up. Move it
    with `PositionTexture`, `ScaleTexture` and `RotateTexture` to make the ripples move. Sample: `lake`.
- **`TextureDistortion texture, amount#`**: how far a distortion texture moves the screen-placed layers: full red
  moves them by `amount` times the picture's width, full green by `amount` times its height. 0.02 by default; a
  negative amount moves the other way, 0 nothing. Where a shifted lookup leaves the shifted texture, its clamp flags
  (16, 32) repeat the edge; without them it wraps round. Error: `TextureDistortion: amount must be a number`.
  Sample: `lake`.
- **`TextureFresnel texture, facing#, power#`**: the texture's strength follows the viewing angle, as a reflection on
  water or glass does: `facing` (0 to 1, clamped) seen face-on, rising to full at grazing angles, the faster the
  smaller `power`. In numbers: strength = facing + (1 - facing) * (1 - c) ^ power, c the cosine between the normal
  (after any normal map) and the direction to the camera; the back of a two-sided surface counts as its front. A
  power of 0 or less switches it off (the default: full strength, as in Blitz3D). It works on cube maps too. Error:
  `TextureFresnel: facing and power must be numbers`. Sample: `lake`.
- **`TextureCoords texture, coords`** (Blitz3D's command, two more values): 2 is the **screen position**: the texture
  lies over the whole picture being drawn into (the window, or the texture `RenderCamera` draws into), (0,0) top left
  and (1,1) bottom right, whatever the camera's viewport. A texture rendered by a camera with the same view and the
  same size therefore lines up pixel for pixel: a reflection, or the scene behind. 3 is the **world position seen
  from above**: U is world X and V minus world Z, one repeat per world unit, for caustics and cloud shadows that stay
  put while things move through them. `ScaleTexture`, `PositionTexture` and `RotateTexture` apply to both; sphere and
  cube maps ignore the setting; any other value is Blitz3D's (its lowest bit picks the coordinate set). Samples:
  `mirror` and `lake` (2), the island (3, the caustics).
- **`EntitySway entity, amount#, speed#`**: the model sways in the wind, for plants, without animation data. Each
  vertex moves sideways (world X and Z) in proportion to its height above the entity's origin; nothing below the
  origin moves. `amount` is how far a vertex one unit above the origin moves at most, `speed` how fast, in radians per
  second of the program's time (`MilliSecs` at `RenderWorld`). Neighbours sway out of step. Amount 0, the default,
  stops it. Meshes, skinned meshes and MD2 models sway. Errors: `Entity does not exist`, `Entity is not a model`,
  `EntitySway: amount and speed must be numbers`, `EntitySway: amount and speed must be between -1000000 and
  1000000`. Warning: `EntitySway has no effect on a sprite, plane, terrain or BSP level`. Sample: the island (palms, shrubs,
  seaweed); scene `sway.bb`.

### Shadows

Shadows are led by the light: `LightShadows light, 1` and from then on every mesh casts and receives that light's
shadows, unless switched off per entity. See [Shadow limits](#shadow-limits) below.

- **`LightShadows light, on`**: whether the light casts shadows; off for a new light, any value but 0 is on. Where the
  light is blocked a receiver gets none of it and keeps its ambient light and its other lights. Errors: `Entity does
  not exist`, `Entity is not a light`. Sample: `shadows`.
- **`LightShadowSize light, pixels`**: the side of the light's shadow maps, 1024 by default, kept as the nearest
  power of two (halfway goes up): 64 to 2048. A directional light has three maps of this side, a spot light one, a
  point light six of half this side. Bigger is sharper and takes more of the shared atlas. Errors: `Entity does not
  exist`, `Entity is not a light`, `LightShadowSize must be 64 to 2048`. Sample: the island (the torches and the sun).
- **`LightShadowSoftness light, amount#`**: how soft the shadow edges are, in texels of the light's maps; 1 by
  default, 0 for hard edges. Above about 2 the edge shows steps; above 16 acts as 16. A softer shadow starts a little
  further from its caster on surfaces the light grazes. Errors: `Entity does not exist`, `Entity is not a light`,
  `LightShadowSoftness: amount must be 0 or more`. Sample: the island (the torches and the sun).
- **`LightShadowDistance light, distance#`**: how far from the camera, along its view, a directional light's shadows
  are drawn; 100 by default, fading out over the last tenth. Shorter gives sharper shadows near the camera. It is not
  the light's reach (`LightRange`) and does not apply to spot and point lights, whose shadows reach 10 times
  `LightRange`. Errors: `Entity does not exist`, `Entity is not a light`, `LightShadowDistance: distance must be more
  than 0`. Sample: the
  island (the sun).
- **`EntityCastShadows entity, on`**: whether the entity casts. Meshes, skinned and MD2 models in their current pose
  and terrain cast by default; a masked texture casts with its holes. Switching it on also makes a sprite cast and
  the entity's blended surfaces (alpha, `EntityBlend`). Planes, mirrors and entities with an `EntityOrder` other than
  0 (a sky) never cast. Error: `Entity does not exist`. Warning on a camera, light, pivot, mirror, listener or plane:
  `EntityCastShadows has no effect on a camera` (naming the kind). Sample: `shadows`.
- **`EntityReceiveShadows entity, on`**: whether the entity is darkened by shadows; on by default. Meshes, models,
  terrain and planes receive; sprites and full-bright surfaces (`EntityFX 1`) never do. Error: `Entity does not
  exist`. Warning on a camera, light, pivot, mirror, listener or sprite: `EntityReceiveShadows has no effect on a
  sprite` (naming the kind). Sample: `shadows`.

Both settings belong to the entity alone: children keep their own, as with `EntityFX`.

### Camera effects

A camera effect works on the picture a camera has drawn. Make one, change its settings with the commands named after
it, and attach it with `AddCameraEffect`. A camera's effects run in the order attached, each on what the one before
left, after that camera's part of `RenderWorld` (and in `RenderCamera`), inside the camera's viewport. They do not
run in `RenderCubeMap` or in the reflections of `CreateMirror`. One effect may be on several cameras (split screen).
A camera whose effects are all switched off draws exactly as one without effects. Effects are not entities:
`ClearWorld` leaves them (their handles stay valid) but frees the cameras they were on; all are freed when the 3D mode
closes. Radii are in pixels of a 480-pixel-high picture, scaled to the height of the picture drawn into (the display,
or for `RenderCamera` the texture), so an effect looks the same at any resolution. A radius must be 0 or more (NaN or
a negative radius stops with `<Command>: value must be 0 or more`); one above 64 acts as 64, without an error. Other
values an effect cannot take stop with `<Command>: value must be 0 or more`, `... must be
more than 0`, `... must be 0 to 1` or `... must be a number`. A setting command given another kind of effect stops
with `Camera effect is not a glow` (a blur, a depth of field, a colour filter, a wobble, god rays, a loaded effect).
Sample for all the built-in ones: `effects` (keys 1 to 7).

Any effect:

- **`AddCameraEffect camera, effect`**: runs the effect on the camera's picture, after those attached before it.
  Attaching it again to the same camera does nothing. Errors: `Entity does not exist`, `Entity is not a camera`,
  `Camera effect does not exist`.
- **`RemoveCameraEffect camera, effect`**: the effect no longer runs on that camera; it stays on others and is not
  freed. Nothing happens if it was not on the camera. Errors as `AddCameraEffect`. No sample uses it.
- **`FreeEffect effect`**: takes the effect off every camera and frees it. `FreeEffect 0` does nothing. Error:
  `Camera effect does not exist` (freeing it twice too). No sample uses it.
- **`EffectEnable effect, on`**: 0 switches the effect off on every camera it is on (it stays attached), anything else
  on. Effects start switched on. Error: `Camera effect does not exist` (also for handle 0).

Built-in effects (each `Create...` stops with `3D Graphics mode not set` before `Graphics3D`):

- **`CreateGlow()`**: bloom: the parts brighter than the threshold are blurred and added back.
  **`GlowThreshold glow, value#`**: by the brightest channel, 0 to 1; 0.8 by default (0 everything glows, 1 or more
  nothing). **`GlowStrength glow, value#`**: how much is added; 1 by default. **`GlowRadius glow, pixels#`**: how far
  it reaches; 8 by default.
- **`CreateBlur()`**: blurs the whole picture. **`BlurRadius blur, pixels#`**: 4 by default.
- **`CreateDepthOfField()`**: blurs what is out of focus: sharp within the range of the focus distance, full blur at
  twice the range from it, in front and behind; where nothing was drawn (the sky) counts as far.
  **`DepthOfFieldFocus dof, distance#`**: in world units along the view, 10 by default, more than 0.
  **`DepthOfFieldRange dof, range#`**: 5 by default. **`DepthOfFieldRadius dof, pixels#`**: 6 by default.
- **`CreateColorFilter()`**: multiplies by the brightness, pushes from middle grey by the contrast, changes the
  saturation, then multiplies by the tint, in that order; it changes nothing until a setting does.
  **`ColorFilterTint filter, red#, green#, blue#`**: 0 to 255 per channel as `EntityColor` (more than 255
  strengthens); 255,255,255 by default. **`ColorFilterBrightness filter, value#`**,
  **`ColorFilterContrast filter, value#`**, **`ColorFilterSaturation filter, value#`**: 1 by default each, 0 or more
  (brightness 0 black, contrast 0 middle grey, saturation 0 grey).
- **`CreateWobble()`**: the picture wavers as if seen through water or heat, changing with time (the clock of
  `RenderWorld`, `MilliSecs`). **`WobbleTexture wobble, texture`**: red and green say how far each pixel looks across
  and down (128 none, 255 the whole strength right or down, 0 left or up), stretched once over the viewport and
  drifting; 0, the default, uses the wobble's own waves, and so does freeing the texture. Errors: `Texture does not
  exist`, `Texture is a cube map`, `The scene texture cannot be used here`. **`WobbleStrength wobble, value#`**: the
  largest shift as a fraction of the display's width and height; 0.01 by default. **`WobbleSpeed wobble, value#`**:
  1 by default, 0 stands still, negative moves the other way. No sample uses `WobbleTexture`.
- **`CreateGodRays()`**: light streaming from a light through gaps to the sky: the sky seen around what stands in
  front of the light is smeared away from it. For a directional light the place is where its sun would be. Nothing
  is drawn without a light, or when it is hidden or behind the camera. **`GodRaysLight rays, light`**: 0, the
  default, for none; freeing the light leaves the rays without one. Errors: `Entity does not exist`, `Entity is not a
  light`. **`GodRaysStrength rays, value#`**: 0.5 by default (above about 0.5 a bright sky washes out).
  **`GodRaysLength rays, value#`**: as a fraction of the viewport's diagonal, 0.5 by default; 0 or more (NaN or a
  negative value stops with `GodRaysLength: value must be 0 to 1`), above 1 acts as 1.
- **`CreateEdgeSmoothing()`**: smooths jagged edges in the finished picture (FXAA). No settings. Attach it last; see
  `AntiAlias` under [Display and pictures](#display-and-pictures) for when to use which.

**Underwater** is put together by the program: fog, a blue-green colour filter and a wobble, switched on with
`EffectEnable` while the camera is below the water and off above it (the island's dive does this).

Your own effects:

- **`LoadEffect(file$)`**: a camera effect from a GLSL file of your own (relative to the current directory), or 0
  when it cannot be loaded; in debug mode the reason goes to the debug log as `LoadEffect: <file>: <reason>`, naming
  the line. Each load is a new effect with its own settings. The rules of the file are
  [below](#effect-files). Scene: `customeffect.bb` with `customeffect.glsl`.
- **`EffectFloat effect, name$, value#`**: sets the loaded effect's `float` parameter of that name (case-sensitive).
- **`EffectVector effect, name$, x#, y# [, z#, w#]`**: sets a `vec2`, `vec3` or `vec4` parameter; the file's
  declaration says how many components are used (z and w left out are 0).
- **`EffectColor effect, name$, red#, green#, blue#`**: sets a `vec3` parameter to a colour, 0 to 255 per channel
  (255 is 1.0 in the file), or a `vec4` one with alpha 1.
- **`EffectTexture effect, name$, texture`**: sets a `sampler2D` parameter to the texture's frame 0, or to white with
  0. The effect does not keep the texture: once freed, the parameter reads white. Extra errors: `Texture does not
  exist`, `Texture is a cube map`, `The scene texture cannot be used here`.

For these four: a name the effect has no parameter of (of that kind) is ignored, with one debug warning per effect,
command and name: `EffectFloat: the effect has no number parameter 'uAmount'` (`vector`, `colour`, `texture` for the
others). Errors: `Camera effect is not a loaded effect` (on a built-in effect), `<Command>: value must be a number`
(NaN or infinity). `EffectVector` and `EffectTexture` are used by no sample or scene; `EffectColor` and `EffectFloat`
by `customeffect.bb`.

### Many copies of one mesh

- **`CopyEntityInstance(entity [, parent])`**: an instance of the entity and of its whole hierarchy, under the parent,
  returned as `CopyEntity` returns a copy. The instances of one original that a camera sees cost one draw call per
  surface instead of one each: hundreds of trees or stones become cheap. Each instance has its own position,
  rotation, scale, parent, name, shown or hidden state, `EntityOrder`, `EntityAutoFade` and everything that is not
  drawing (`EntityType`, `EntityRadius`, `EntityBox`, `EntityPickMode` and the rest). Shared by the original and all
  its instances: the mesh and its surfaces, colour, alpha, shininess, blend, `EntityFX`, textures (and so their roles),
  sway, and whether they cast and receive shadows; setting one of these on any of them changes all. Children become
  instances too. `EntityClass` answers as for the original. Freeing the original leaves the instances.
  `CopyEntity` of an instance gives an ordinary copy; `CopyEntityInstance` of an instance gives another instance of
  the same original. Instances that fade or have an `EntityOrder` are drawn by themselves, and blended ones one by
  one (they must be sorted). Anything that is not a mesh gives what `CopyEntity` gives, and so does an animated model
  (bones or MD2), with a debug warning: `An instance of a model with bones is an ordinary copy: ...` (`... of an MD2
  model ...`). The one visible difference from `CopyEntity`: where two opaque surfaces of different entities are at
  exactly the same depth, which one shows may differ. Errors: `Entity does not exist`, `Parent entity does not
  exist`. Sample: `shadows` (the fence); the island (hundreds of plants, the seaweed and the stones).

### Sound effects

Five commands (added after Milestone 5) change how sound is heard, through OpenAL Soft's effects. Amounts run from 0
to 1; values outside are cut to that. Example: `samples/blitz/soundfx`.

- `ChannelLowPass channel, amount#` muffles a playing channel (its high sounds are turned down), and
  `ChannelHighPass channel, amount#` thins it (its low ones). Together they leave the middle. They are amounts, not
  frequencies: the filters turn down everything above 5000 Hz (below 250 Hz) by a gain of 10^(-2 x amount), sloping
  gently, so a low-pass of 1 is about -19 dB at 1.5 kHz and -31 dB at 3 kHz.
- `WorldReverb preset$ [, mix#]` is the reverb everything is heard in, one of OpenAL Soft's 26 presets by name
  (`"cave"`, `"underwater"`, `"hall"`, ...; `""` or `"off"` for none), in any case; `mix#` is its loudness, 1 by
  default. Another name stops with `WorldReverb: there is no reverb "<name>". The names are ...`.
- `ChannelReverb channel, amount#` and `SoundReverb sound, amount#` set how much of a channel goes into it (1 unless
  told otherwise). A movie's sound stays dry.
- A new channel starts unfiltered. The end of a run turns the reverb off.
- With no sound device or `--mute` the commands are accepted and nothing is heard. A sound system without effects
  (a different OpenAL library put in place of Bolt's) plays everything as it is, with one debug-mode warning.

### Reading a camera's settings

- **`GetCameraZoom#(camera)`**: the camera's zoom as `CameraZoom` last set it, 1 for a new camera; the number comes
  back as it was given. Blitz3D can set the zoom but not read it. `MirrorEntity` copies only the transform, so this
  is how a program gives a mirror camera the main camera's zoom: `CameraZoom eye, GetCameraZoom(cam)`. It sits with
  Blitz3D's camera commands (the Camera category). Errors: `Entity does not exist`, `Entity is not a camera`. Added
  on 2026-12-11 (decision 2 of [`reports/m5.md`](reports/m5.md)); the name was checked as the others were
  ([`reports/m5-command-names.md`](reports/m5-command-names.md)). No sample uses it.

### The exit code of a run

- **`ExitCode code`**: the exit code `bolt run` ends with when the program ends without an error, 0 to 255 (anything
  else: `ExitCode: the code must be from 0 to 255`). The last call counts; a runtime error still gives 2. For automated
  tests: an autotest that finds a failure calls `ExitCode 3` before `End`, and the script that ran it reads the code
  instead of searching the printed text. A game made with `bolt export` ends with the same code. It sits with Blitz3D's
  system commands. Blitz3D has nothing like it.

### Which system the program runs on

- **`IsWindows()`**, **`IsLinux()`**, **`IsMacOS()`**: 1 when the program runs on that system, otherwise 0; exactly
  one of the three is 1. For the few places a program must differ by system (a folder for saved games, a key one
  keyboard lacks). Blitz3D ran on Windows only. Sample: `files` (it prints the system's name); the games Cargo Hill
  and TENSILE choose their fonts by them.

### Saved settings

- **`SetPref key$, value$`**, **`Pref$(key$ [, fallback$])`**, **`PrefInt(key$ [, fallback])`**,
  **`PrefFloat#(key$ [, fallback#])`**, **`PrefExists(key$)`**, **`DeletePref key$`**, **`ClearPrefs`**: a game's
  settings as named text values that are kept from one run to the next, with no file code in the program. `PrefInt`
  and `PrefFloat#` convert the text as `Int` and `Float` do; the fallback is only for a name that has no value.
  Names are case-sensitive and cannot be empty or contain `=` or a line break (error: `A preference name cannot be
  empty or contain "=" or a line break: "<name>"`); a value cannot contain a line break (`A preference value cannot
  contain a line break`). Spaces at either end of a value and `=` inside it are kept.
- **Where the file is.** The values are kept in `.prefs`, in the program's start folder under `bolt run` and in the
  IDE, and in the save folder in a game made with `bolt export`. `ChangeDir` does not move it. Bolt reads it when the
  program first uses a preference. The file is one `key = value` line per value, sorted by name, in UTF-8; the engine
  class behind it is `Bolt.Preferences` ([engine](engine.md#preferences)).
- **When it is written.** On `Flip`, only when a value changed since the last save, so at most once a frame, and once
  more when the run ends; `ClearPrefs` makes the next save delete the file. A save that fails does not stop the
  program: the values stay, Bolt tries again after the next change and when the program ends, and the first failure
  of the run writes one line to the debug log. `bolt export` never packs `.prefs` (it leaves out hidden files), so the
  values set while making the game do not reach the players. Sample: `gui` (its options and the player's name); all six games keep their settings (and five their progress) this way (Emberwall keeps its campaign in `save.dat`).

### A GUI for menus and HUDs

- **`GuiBegin`** ... **`GuiEnd`**, every frame the GUI is shown, after the frame's own drawing and before `Flip`:
  an immediate-mode GUI with no handles. Blocks: **`GuiPanel id$, x#, y#, w#, h# [, anchor$]`** / `GuiEndPanel`,
  **`GuiRow`**, **`GuiColumn`**, **`GuiGrid columns`**, **`GuiScroll id$, height#`**, each with its end command.
  Controls: **`GuiLabel`**, **`GuiButton(text$)`** (1 in the frame it is pressed), **`GuiCheckBox(text$, value)`**,
  **`GuiSlider#(text$, value#, min#, max#)`** and **`GuiTextField$(text$, value$)`** (the new value), **`GuiProgress`**,
  **`GuiSpinner`**, **`GuiImage`**, **`GuiAnimImage`**. Input: **`GuiWantsMouse()`**, **`GuiWantsKeys()`**,
  **`GuiKeys on`**, **`GuiBack()`**, **`GuiFocused$()`**, **`GuiFocus id$`**. Looks: **`GuiTheme name$`** (`"dark"`, `"light"` or a theme file) and
  **`GuiStyle key$, value$`**. Each takes an optional last `class$` for the theme. Sizes are GUI units, pixels of a
  720-pixel-high picture, scaled up with `GraphicsHeight()` and never down; the mouse is where `MouseX`/`MouseY` say.
- **Input.** Keys and the gamepad move between controls unless `GuiKeys 0` (a HUD over gameplay). The GUI never
  consumes input: `KeyHit`, `GetKey`, `MouseHit` and the rest give the same results with or without it, so a program
  asks `GuiWantsKeys()` before acting on `KeyHit(1)`. A GUI that has just appeared (the first `GuiBegin` after a
  frame without one, and the run's first) takes no clicks, key presses or typing in that frame, and
  `GuiWantsKeys()`/`GuiWantsMouse()` give 0 until its first `GuiEnd`. `bolt run --input` drives it (`key` lines,
  whose letter, digit and space keys also type, and `type` lines).
- **Focus.** With `GuiKeys 1`, a panel shown for the first time (not drawn in the last frame; every panel of a GUI
  that has just appeared) gives its first control the focus at `GuiEnd`: the first such panel in drawing order that
  has a control, unless a key moved the focus or `GuiFocus` gave it in that frame. So a menu opens on its first choice
  and Enter alone takes it. The focus ring still shows only after a key was used, until the pointer moves.
  `GuiFocused$()` gives the focused control's id, `""` when none (and once a frame without `GuiBegin` has passed):
  its text after the ids of the panels around it, joined by `/` (`"options/audio/Volume"`), with `#2`, `#3` for the
  same text again in a frame and any `##` part kept. `GuiFocus id$` gives that control the focus when it is next
  drawn, this frame or the next; an id no control has by then is let go of without an error, and `""` takes the focus
  away. Both need a window.
- **Errors** stop the program: `Gui commands need GuiBegin first`, `GuiBegin without GuiEnd` (also at `Flip`),
  `GuiEnd without GuiBegin`, `GuiPanel "<id>" is not closed`, `GuiEndRow without GuiRow` and
  `GuiEndRow, but GuiPanel "<id>" is open` (the same for each end command), `GuiPanel needs an id`,
  `GuiScroll needs an id`, `GuiGrid needs at least 1 column`, `Unknown anchor "<text>": use ...`,
  `Theme file "<name>" not found`, `Theme file "<name>" could not be read`, `<file>(<line>): ...`,
  `Theme key "<key>": ...`, `Theme sound "<path>" could not be loaded`, `Image does not exist`.
- The engine's `Bolt.Ui` does the work ([engine](engine.md#gui)); the help guide "Menus and settings"
  (`docs/help/guides/menus-and-settings.md`) shows the patterns. Sample: `gui`; every menu, settings page and pause menu of the six games, and the island's loading card.

### Maths

- **`Clamp#(value#, low#, high#)`**, **`Lerp#(a#, b#, t#)`**, **`InvLerp#(a#, b#, value#)`**,
  **`Remap#(value#, fromLow#, fromHigh#, toLow#, toHigh#)`**, **`Wrap#(value#, low#, high#)`**: holding, mixing and
  moving values between ranges. `Clamp` and `Wrap` swap bounds given the wrong way round; `Wrap` gives `low#` up to,
  not including, `high#`; `InvLerp` gives 0 when `a#` = `b#`. `Lerp` and `Remap` are not clamped.
- **`SmoothStep#(edge0#, edge1#, value#)`** (GLSL's smoothstep), **`Approach#(current#, target#, stepSize#)`** (a
  step towards a target, never past it), **`Damp#(current#, target#, halfLife#, seconds#)`** (half the distance is
  left after `halfLife#` seconds, so it is the same at any frame rate; `target#` when `halfLife#` <= 0).
- **`AngleDiff#(from#, to#)`**: the shortest turn in degrees, from -180 up to, not including, 180.
  **`LerpAngle#(from#, to#, t#)`**: turns the short way; the result is not wrapped.
- **`Dist#(x1#, y1#, x2#, y2#)`**, **`Dist3#(x1#, y1#, z1#, x2#, y2#, z2#)`**: straight-line distances.
- **`Ease#(t#, kind$)`**: `t#` held in 0..1 and shaped by `"linear"`, or `in-`, `out-` or `in-out-` followed by
  `quad`, `cubic`, `quart`, `quint`, `sine`, `expo`, `circ`, `back`, `elastic` or `bounce` (any letter case). `out` is
  the mirror of `in`, `in-out` the two halves joined. Any other kind is the error `Unknown ease "<kind>": use ...`
  with the list.
- **`Noise#(x# [, y# [, z#]])`**: Ken Perlin's improved noise, between -1 and 1, 0 on whole-number points. Its
  permutation is made by a fixed integer generator, so the values are the same on every system and in every run;
  `SeedRnd` does not change them.
- All take and give floats; assigned to an integer variable, a whole-number result is exact. A program's own function
  of the same name wins, as for every command of Bolt's own, so programs that define their own `Clamp` or `Dist` run as
  before. Recipes built on them (frame time, camera shake, smooth follow, easing menus) are in the help's cookbook,
  `docs/help/cookbook/`. The games and the island use them instead of helper functions of their own.

### Tweaks

- **`Tweak#(name$, value#, low#, high#)`**, **`TweakInt(name$, value, low, high)`**, **`TweakOn(name$, value)`**:
  values tuned while the game is made, read where they are used. The value comes from the strongest source that has
  one: `bolt run --tweak name=value`, then the files of `--tweaks` (the last given wins), then `tweaks.cfg` in the
  program's start folder, then `value`. The files hold one `name = value` line each; blank lines, lines without `=`
  and lines starting with `#` or `;` are skipped. Numbers are read with a dot whatever the system's language;
  `TweakInt` rounds halves to even, as Blitz converts; a switch reads `1`/`0`, `on`/`off`, `true`/`false`, `yes`/`no`.
  Names are matched in any letter case and cannot be empty or contain `=` or a line break (error: `A tweak name cannot
  be empty or contain "=" or a line break: "<name>"`). `low#` and `high#` given the wrong way round are swapped.
- **Warnings**, in debug mode, once each in the debug log: a value outside its range (it is still used), text that is
  not a value (the next source is used), a default outside its range, and the same name asked for with another kind,
  default or range (the first is used). After a `bolt run`, each `--tweak` name the program never asked for is named
  on standard error. `bolt check` warns about a name not in quotes (BOLT108), a literal default outside its literal
  range (BOLT109) and a name declared differently in two places (BOLT110); `bolt check --tweaks` lists every call.
- **`Watch name$, value$`**: shows a value under a name; the latest is kept. `bolt run --json` reports the tweaks
  (name, kind, value, default, range, source) and the watched values.
- **Where the file is.** `tweaks.cfg` is read when the program first uses a tweak or `Watch`, from the program's start
  folder under `bolt run` and in the IDE, and from the game's folder in a game made with `bolt export`, which packs
  it: the tuned values ship with the game. The engine class behind it is `Bolt.Blitz.TweakTable`
  (`BlitzRunOptions.Tweaks`). Recipe: the help's cookbook page "Tuning with tweaks".
- **The F1 panel.** In debug runs, once the program has used a tweak or `Watch`, F1 belongs to Bolt and never reaches
  the program: it opens a panel of the tweaks as sliders and check boxes and the watched values (Up/Down choose,
  Left/Right change by a twentieth of the range, at least 1 for `TweakInt`, R resets to the default, Ctrl+S or
  Command+S saves `tweaks.cfg` in the start folder; F1 or Esc closes it, and that Esc does not reach the program
  either). While it is open the program keeps running but gets no key, button or wheel presses and no typed
  characters (releases still reach it, so no key stays down), its mouse position stays where it was (`MouseXSpeed` and
  the others read 0, and `MoveMouse` does not move the pointer), `GuiWantsMouse` and `GuiWantsKeys` are 0, and the
  pointer is shown even after `HidePointer`; on closing, a program that hid it gets it back where it left it. It is drawn over the window after `Flip`, never into the display, so
  `--shot`, `ReadPixel`, `CopyRect` and `SaveBuffer` do not see it, and it is not redrawn while the program does not
  flip. It closes by itself at `WaitKey`, `WaitMouse`, `Input`, the close prompt, the end of the program and the
  debugger (not at `Delay`). `--release` runs and exported games have no panel: F1 is an ordinary key there. The
  panel is `Bolt.Blitz.TweakOverlay`, drawn with the engine GUI (`Bolt.Ui.Gui`, its own instance, dark theme).
- Sample: `tweaks`; the games' feel and balance, and the island's free flight and sound mix, are tweaks too.

### Model formats Blitz3D does not read

`LoadMesh` and `LoadAnimMesh` (and, for glTF, `LoadAnimSeq`) also read some formats that real Blitz3D does not. For such a file Blitz3D returns 0, so
a program that loads one needs Bolt; nothing else about loading changes (`.x`, `.3ds`, `.b3d` and `.md2` files load as
described under [Loaded models](#loaded-models)). Each format has its own part below. All of them go through the same
loader as the others: textures are found as under "Texture names in model files" there, a file over 512 MB returns 0
without being read, and a bug in a reader gives 0 with a debug warning.

#### Wavefront OBJ (`.obj`)

The format every modelling tool and free-model site writes. `LoadMesh("chair.obj")` gives the chair as one mesh,
textured and the right way round, with no `LoaderMatrix` or `FlipMesh` needed. `LoadAnimMesh` gives a tree with one
child per object of the file (named as the file names it, in file order, the faces before the first `o` or `g` in an
unnamed child), without animation: `Animate` on it reports `Entity has no animation`, as on any model without one.
`LoadAnimSeq` with an `.obj` adds nothing and returns the number of sequences unchanged. Sample: the scene
`objmodel.bb` in `tests/Bolt.Blitz.SmokeTests/EffectScenes` (an L-shaped model with an asymmetric texture, which would
show a mirror or an upside-down texture).

- **What is read.** `v`, `vt`, `vn` and `f` (triangles, quads and polygons of any size; the corner forms `v`, `v/vt`,
  `v//vn` and `v/vt/vn`; negative indices counted back from the newest element); `o` and `g` (a `g` starts an object
  only in a file that has had no `o` line: Blender writes `o`, and its `g` lines are then labels); `usemtl`, `mtllib`
  and `s`. Text is UTF-8, or Latin-1 when it is not valid UTF-8; a byte-order mark is skipped; lines end with LF, CR LF
  or CR; a backslash at the end of a line joins the next one. A line that starts with `#` is a comment, and on number
  lines (`v 1 2 3 # note`) a `#` starts a comment to the end of the line. In names a `#` is part of the name:
  `o`, `g`, `usemtl` and `mtllib`, and in the `.mtl` file `newmtl`, `map_Kd` and `map_d` (3ds Max names its materials
  `Material #25`, and texture files can be called `wood#2.png`). So a comment after a name is read as part of it.
- **Polygons.** A larger face is cut into triangles by ear clipping on its own plane, so a concave quad or polygon (Blender
  writes them uncut) comes out right. A face of more than 1,024 corners, or one that ear clipping cannot finish
  (corners on a line, an outline that crosses itself, or more than 4 times the square of the corner count point tests)
  is cut as a fan from its first corner instead. A triangle is dropped only when its area is negligible next to its own
  size. Two corners with the same position, texture coordinate and normal share one vertex of the object.
- **Axes.** An OBJ point (X, Y, Z) becomes Blitz (X, Y, -Z), each face's corners are taken in the opposite order, and
  texture coordinates (u, v) become (u, 1 - v), in both coordinate sets (a third number of a `vt` is ignored). This is
  what a model exported from Blender (forward -Z, up Y, its defaults) needs to look in Bolt as it looks in Blender.
  The Z mirror is the default `LoaderMatrix "obj"`, rows (1,0,0), (0,1,0), (0,0,-1); a program with files from a
  Z-up tool can set another matrix, as it can for `.3ds`, and `Graphics3D` (a new 3D world) resets it with the others. A matrix that
  mirrors reverses each face's corners, as it does for `.3ds`.
- **Normals.** A corner with a `vn` uses it (through the matrix, made unit length; a `vn` of length 0 counts as
  absent). A corner without one gets a computed normal: after `s off` or `s 0` the face's own (flat shading); after
  `s N` the sum of the unit normals of the faces of group N that touch that position; in a part of the file with no
  `s` line yet, smooth, as if there were one group. The format's own default is "off", but every other loader of
  Bolt smooths a mesh without normals (as `UpdateNormals` does), and a ball that came out faceted would surprise
  more than a cube that comes out rounded. A normal is never NaN: a zero sum gets the face's normal.
- **Materials (`.mtl`).** `mtllib` names one or more `.mtl` files, each looked for by its file name alone in the
  model's folder, then as written from the model's folder, then as written from the current folder. A name with spaces
  is tried whole first, then split at spaces. A network name is never opened. `newmtl` makes a brush that `usemtl`
  gives to the faces that follow; a later `newmtl` of the same name replaces the earlier one. Faces without a material,
  or with a name no `.mtl` defines, get a plain white brush. The keywords of the `.mtl` match whatever their case
  (`map_Kd`, `map_kd` and `Map_Kd` are the same; the `.obj` keywords are exact). A material's brush, and its texture,
  are made when a `usemtl` first names it, so a library of 200 materials costs the textures of the ones the model uses.
  A library name that cannot be found is looked for once; after 16 such names in one load the rest are not looked for
  (each line still counts as skipped), so a file naming a hundred thousand missing libraries loads at once. A texture
  of a material is looked for by its file name alone in the model's folder, then as written from the folder of the
  `.mtl` file that names it, then as written from the current folder.

  | In the `.mtl` | Becomes |
  |---------------|---------|
  | `Kd r g b` | the brush colour; white when the material has a `map_Kd`, whatever `Kd` says (tools disagree on whether `Kd` tints the texture, and Blender writes no `Kd` for a textured material) |
  | `d a`, `Tr t` | the brush alpha, clamped to 0..1; `Tr` is alpha 1 - t and is used only when there is no `d` |
  | `map_Kd [options] file` | the texture of layer 0 (options such as `-s` and `-clamp` are skipped with their arguments) |
  | `map_d file` | when it names the same file as `map_Kd`, the texture is loaded with its alpha channel (texture flag 2); otherwise ignored |
  | `Ks r g b`, `Ns n`, `illum i` | shininess = average(Ks) * min(Ns, 1000) / 1000; 0 when `illum` is 0 or 1, or `Ks` or `Ns` is missing. Blender's default material (`Ks 0.5`, `Ns 250`) gives 0.125 |

- **What is ignored.** In the `.mtl`: everything not in the table (`Ka`, `Ke`, `Ni`, `Tf`, `map_Ks`, `map_Ka`,
  `map_Bump`/`bump`, `map_Ns`, `disp`, `refl`, and the PBR extension `Pr`, `Pm`, `map_Pr` and the like). In the
  `.obj`: curves and surfaces (`vp`, `cstype`, `curv`, `surf` ...), points (`p`) and lines (`l`), and vertex colours
  (the extra numbers of a `v x y z r g b` line). A normal or specular map is something the program sets after loading,
  with `TextureRole`. Writing OBJ files is not possible.
- **Damaged files** load what is valid. An unreadable `v`, `vt`, `vn` or `f` line, a face with fewer than 3 corners or
  with a corner that cannot be read, a face naming a position that does not exist, a `usemtl` of an undefined material
  and a `mtllib` that cannot be read are skipped and counted; a skipped `v`, `vt` or `vn` line still takes its number,
  so later faces keep pointing at the right elements. A `vt` or `vn` index that does not exist counts as absent for
  that corner. `LoadMesh` returns 0 only when no triangle was made (an empty file, a text file that is not an OBJ, a
  file of positions only); then the load gives 0, with the warning below when anything was skipped (an empty file or a
  file of positions only skipped nothing, and writes none). Nothing is sized by what the file claims, so a line that
  claims a huge index costs nothing. A face that names a `vt` or `vn` whose own line was skipped is itself skipped. A
  smoothing group (`s N`) does not cross objects: the faces of group 3 in one object are not smoothed with those of
  group 3 in the next. Spaces repeated in the name of an object (`o  a   b`) collapse to one (`a b`).
- **The warning.** When anything was skipped, one line goes to the debug log in debug mode, once per command and
  file per run, and the program goes on:
  `LoadMesh "chair.obj": 3 lines skipped; line 17: the face names position 99 of 8` ("1 line skipped" for one).
  The text gives the first skipped line with its number and the reason; text quoted from the file is cut to 64
  characters.

#### glTF 2.0 (`.gltf` and `.glb`)

No new command, but a format Blitz3D does not read: `LoadMesh`, `LoadAnimMesh` and `LoadAnimSeq` read `.gltf` and
`.glb` files. Animated, skinned characters with several animations load, each animation a sequence at 60 frames a
second. What is read, what is ignored and the limits are under [glTF models](#gltf-models-gltf-and-glb) in "Loaded
models".

### Things to know about Bolt's own commands

These are the places where Bolt's own commands are not what a reader might expect, each checked in the code.

#### Pictures and lighting

- **At most 7 cube-map layers per surface** (Bolt keeps room for the shadow maps). A surface with 8
  cube layers draws the first 7, and debug mode warns once: `A surface can show at most 7 cube-map layers: the eighth
  is not drawn`. A cube map in the eighth layer place with fewer than 8 cube layers in all is drawn. Blitz3D draws
  all 8.
- **Shadows smooth the lighting of receivers.** A light's shadow must dim that light alone, so a surface that receives
  shadows is lit per pixel while a shadow-casting light reaches it, whatever `LightingMode` says. Its lighting looks
  smoother than Blitz3D's per-vertex lighting: a big, coarse floor under a point light is visibly brighter. A program
  with lights but no `LightShadows` looks as before.
- **The undrawn band of a rounded-up render texture.** In the default compatibility mode, `CreateTexture` rounds sizes
  up to powers of two, as Blitz3D does: `CreateTexture(800, 600)` is 1024 x 1024. Two consequences for `RenderCamera`:
  give the camera `CameraViewport eye, 0, 0, 800, 600` (without it, it fills the whole 1024 x 1024 texture at the wrong
  shape), and show the texture with `ScaleTexture tex, TextureWidth(tex) / 800.0, TextureHeight(tex) / 600.0` so that
  `TextureCoords 2` picks out the drawn corner (`SceneTexture()` needs neither). The rest of the texture stays as it
  was made, black. A distortion layer can shift a screen-placed lookup past the drawn corner into that black band,
  which shows as a dark sliver at the right or bottom edge of the screen. Ways round: shift one way only (towards the
  top left, so lookups stay inside), or draw the picture a little larger than the view and leave a margin, as the
  island's sea does (`MIRROR_MARGIN` in `src/world.bb`: the mirror camera zoomed out by 6% and the texture scaled to
  match). `bolt run --no-compat-3d` makes textures their asked size and the band goes away.
- **`MirrorEntity` sets only the transform** (position, angles and scale, mirrored); the camera's own settings are
  not copied. The mirrored camera is a separate camera: set its
  `CameraZoom`, `CameraViewport`, `CameraClsColor` (and range and fog, if used) to the main camera's yourself. Blitz3D
  has no command that reads a camera's zoom; Bolt's own `GetCameraZoom` does (`CameraZoom eye, GetCameraZoom(cam)`).
  A program written before it keeps the number itself (the island keeps it in `SetIslandZoom`).
- **Mirrored angles.** Angles read back from an entity placed by `MirrorEntity` are whatever the mirrored matrix
  gives: for a source turned (pitch, yaw, 0) above a level surface, (-pitch, yaw, 0), with the Y scale negative. Do not
  feed them back into `RotateEntity` and expect the same placement.
- **A wall mirror is built facing up.** `MirrorEntity` and `CameraClipPlane` use the surface entity's local XZ plane
  with +Y to the front, so a standing mirror is a quad built in that plane and turned upright with
  `RotateEntity mirror, -90, 0, 0` (as `mirror` does).
- **A role belongs to the texture, not to its file.** Two `LoadTexture` calls of one file share the pixels but not the
  role, as with `TextureBlend`. To use one picture both as a normal map and as a distortion, load it twice and give
  each its role (as `lake` does).
- **Sway is not seen by collisions.** The swaying is drawn only: collisions, picks, `VertexX` and the rest see the
  unmoved mesh, and culling uses the unmoved bounds, so a strongly swaying plant at the very edge of the view can
  vanish a moment early.
- **A lit surface that shows `SceneTexture()` darkens the picture again**: the picture behind is already lit, and the
  surface's own lighting multiplies it a second time (in shade, water turns almost black). Draw such a surface full
  bright (`EntityFX 1`), as `lake` does, and add highlights with a second, additive copy of the mesh, as the
  island's water does. A reflection that ripples bend (`TextureRole 3`) needs a margin: draw it a little wider than
  the view (`CameraZoom` below the main camera's) and fit it back with `ScaleTexture` and `PositionTexture`, so
  that the look-ups near the screen's edges still find picture (both samples do).

#### Instances

- **Instances share shadow settings; copies do not.** `EntityCastShadows` or `EntityReceiveShadows` on any instance
  made with `CopyEntityInstance` changes the original and all its instances. `CopyEntity` copies the settings into a
  new, independent entity. The same holds for sway, colour, textures and the other shared parts listed above.

#### Shadow limits

- **At most 4 lights cast shadows at a time**, with **at most 12 shadow maps** between them: a directional light
  takes 3 (its cascades), a spot light 1, a point light 6. Of the 12, at most 6 may belong to directional and spot
  lights: one sun and three spot lights, or two suns. Two point lights, or one sun and one point light, also fit;
  three point lights do not. Directional lights are served first, then the lights nearest the camera. A light that
  does not fit lights without shadows, and debug mode warns once: `More lights cast shadows than can be drawn at once
  (...)`. All maps share one atlas, 4096 x 4096 (2048 x 2048 on a graphics card whose largest texture is smaller), so
  large map sizes can also run out of room: `A light's shadow maps did not fit in the shadow atlas, so it lights
  without shadows. ...`
- **Only the lights that light the world cast**: the first 8 in compatibility mode, else 32.
- **Spot and point light maps are made once a frame** and shared by every render of that frame: an entity moved
  between `RenderCamera` and `RenderWorld` in one frame casts where it was at the first render. Directional light maps
  are made for each camera, fitted to its view, so split-screen cameras each get their own.
- **`CreateMirror` reflections** show spot and point light shadows but mostly no directional ones (the directional
  maps are fitted to the camera's own view, not the reflected one). A camera placed by `MirrorEntity` and drawn with
  `RenderCamera` gets maps fitted to itself, so its picture has all of them.
- **What is counted.** `TrisRendered` counts the triangles of `RenderWorld`'s own camera passes. It does not count
  what is drawn into shadow maps, nor `RenderCamera` and `RenderCubeMap`.

#### Effect files

What a file for `LoadEffect` may hold, in short (the full rules, with examples, are in the engine's `CustomEffect`
class, `src/Bolt/Scene/Effects/CustomEffect.cs`):

- **One function** `vec4 effect(vec2 uv)` that returns the new colour at `uv`, with uniform declarations (the
  parameters), helper functions and `#define` constants, in any order. No `#version` line and no `main`: Bolt
  supplies both (GLSL 3.30). Ready to use without declaring: `picture(uv)` (the picture so far), `sceneDepth(uv)` (the
  distance in world units), `topDown(uv)` (the same place counted from the top-left corner), `uPictureSize` (vec2, in
  pixels) and `uTime` (float, `RenderWorld`'s clock in seconds).
- **Parameters** are uniforms of type `float`, `vec2`, `vec3`, `vec4` or `sampler2D`, one value each, at most 64, of
  them at most 6 textures, with or without a starting value. A texture never set, or freed, reads white. The picture
  keeps its own alpha: the alpha `effect` returns is ignored.
- **Loops** are `for` loops only, of the form `for (int i = A; i < B; i++)` (or `<=`, `++i`, `i += C`), A, B and C
  whole numbers, `#define` constants or a global `const int` declared once before the loop; A from -256 to 256, B at
  most 256, C at least 1; `i` not changed inside. No `while`, no `do`, no recursion.
- **Caps**, all checked before the graphics driver sees the file:

  | Limit | Cap |
  |---|---:|
  | File size | 64 KB |
  | Parameters (uniforms) | 64 |
  | Of them textures | 6 |
  | Loop bound | 256 |
  | Loops nested | 16 deep |
  | Loop runs and calls for one pixel, all loops together | 16,384 |
  | Texture reads for one pixel (`picture`, `sceneDepth`, `texture...` calls times their loops' runs) | 4,096 |
  | Texture reads written in the file | 500 |
  | Statements | 2,000 |
  | Words and signs in one statement | 2,000 |
  | Statements of one function after its loops are unrolled | 100,000 |
  | Elements of one array; numbers in one struct | 256 |
  | Numbers in all the arrays of the file together (elements times the numbers of one: a `vec4` 4, a `mat4` 16; every name declared with a sized type counts, brackets of its own or not, parameters and struct fields included, so `mat4[4] a, b` is 128) | 16,384 |
  | Functions | 256 |
  | Depth of function calls | 64 |
  | Depth of brackets; of `if`/`else` without braces; `else if` in one chain | 64 |

- **Refused**: every directive but `#define NAME value` (with a constant value, defined once, before its use);
  characters beyond ASCII outside comments; a backslash; `discard`; `out` and `inout` parameters; `layout`, global
  `in`, `gl_FragDepth`, `gl_FragData`, `gl_SampleMask`; uniform arrays, structs and blocks; declaring `texture`,
  `textureLod`, `textureSize`, `clamp`, `mix` or the built-in names above; any mention of `main`, `uTexture0` to
  `uTexture7` or the engine's other internal names; and a text the graphics driver does not compile (the reason is
  then the driver's log, with the file's line numbers).
- **What the checker promises.** It refuses what it cannot prove bounded, and it was attacked by two reviews looking
  for ways round it. It is a guard against mistakes and against the known ways of hiding an endless loop, not a
  promise that no file can stall a graphics card: an effect file is part of the program, and its author answers for
  it as for the program's own code. The worst files we could build within the caps took 0.8 to 1.8 seconds to compile
  on the test machine; other drivers may take longer.

#### Testing and clocks

- **Moving effects follow the program's clock.** Wobble, sway and `uTime` in effect files take their time from
  `MilliSecs` at each `RenderWorld` (and `RenderCamera`, `RenderCubeMap`): the real clock, or with `bolt run
  --fixed-time` one that advances 1/60 s a frame, so that screenshots of a frame repeat exactly. A program that wants
  them still sets their speed to 0 (`WobbleSpeed`, `EntitySway`), as the island does in its test mode.
