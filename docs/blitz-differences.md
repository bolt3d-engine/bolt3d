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

- **`.x` files** are read in the text and binary forms, versions 0302 and 0303, with 32- or 64-bit floats. Compressed
  `.x` files (`tzip`, `bzip`) are not read: the load returns 0.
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
  make Bolt contact another machine. On a file system where case counts (Linux), a texture whose name differs from
  the file's in case is not found yet (Blitz3D runs only on Windows, where case does not count); known work for
  those systems.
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
- Cube maps drawn with `World.RenderCubeMap` (C# only) do not show mirrors.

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
- **Shapes** 2 (polygons) and 5 (hull) of `EntityBody` are not implemented yet: they are a runtime error.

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

## Not implemented

Quake 3 BSP levels (`LoadBSP`, `BSPLighting`, `BSPAmbientLight`: no program bundled with Blitz3D ships a `.bsp` file),
networking, movies (`OpenMovie` and the others), `CallDLL`, DirectInput switches and `RuntimeStats`. Programs that
use them still compile; they stop with `Command 'LoadBSP' is not implemented yet` (with the command's name) at the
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
