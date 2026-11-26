# Milestone 2: 3D basics

Date: 2026-11-26. Builds on Milestone 1 (merged into `main` at `67c8562`).
Overall design: `2026-11-23-blitz-engine-design.md`. Things marked
**(decided)** are the owner's; **(my call)** are mine and open to correction.

## Intent

Blitz programs that build a 3D scene from primitives and hand-made meshes
run in a window and look like they do in Blitz3D. The engine gains its
first two 3D layers, public to C# users, and the Blitz commands are thin
calls onto them.

## Goals

1. `bolt run` runs, unchanged, these seven programs from `samples/mak`:
   `primitives`, `lights`, `multicam`, `multi_tex`, `detailtex`,
   `fakelight`, `flag`. Six of them include the shared launcher
   `start.bb` (a 2D mode picker that then calls `Graphics3D`), which must
   work too; `multicam` calls `Graphics3D` itself.
2. Every 3D command in the groups listed under "Commands" exists.
3. **Same maths, near-match pictures (decided).** Everything a program can
   read back (positions, angles, sizes, transformed points, projected
   coordinates) equals real Blitz3D's value as Blitz prints it. Lighting,
   fog, blending and draw order follow Blitz3D's formulas. Screenshots are
   compared with real Blitz3D under the tolerance defined below.
4. The engine has a public mesh layer and a public world layer, each with a
   C# sample, documented in the README in the existing style.
5. Programs that need a command outside this milestone still compile and
   stop at the first such call with the existing clear message.

## Non-goals (later milestones)

Loading models; animation; collisions and picking; terrain; sprites;
planes and mirrors; listeners and audio; the Modern look; cube-map
textures; speed work beyond the naive path.

## Anti-goals

- No second implementation of 3D inside `Bolt.Blitz`: a Blitz command that
  needs logic the world layer lacks gets that logic added to the world
  layer, where C# users get it too. The engine still knows nothing of
  handles or of Blitz's command names.
- No hard performance limits and no batching or instancing work
  **(decided earlier for 2D; applied here as my call)**: one draw call per
  surface, with draw calls and frame time measured and written down.
- No imitation of driver accidents. Where real Blitz3D's picture depends on
  the graphics driver (for example table fog against vertex fog), we match
  what the owner's machine shows and record it in
  `docs/blitz-differences.md`.

## Constraints

- .NET 10, Silk.NET, OpenGL 3.3 core kept within what GL ES 3.0 can do.
- Each layer is built only on the public API of the layer below.
- Left-handed coordinates, Y up, Z into the screen, clockwise front faces,
  degrees at the world layer, as the overall design says.
- The compiler stays on expression trees; nothing in this milestone changes
  the compiler except the command table growing.
- All rules for using the real Blitz3D installation stand: programs sent to
  it use `Graphics3D w,h,0,2`, stay small and end by themselves; nothing in
  `Original/` is modified or run in place; no process is killed by name.

## Approaches considered

**The classic look.**
(a) One shader that reproduces Blitz3D's fixed-function maths, driven by
uniforms: chosen. One place to compare with `gxscene.cpp`.
(b) A generated shader per material combination: faster, many variants to
verify; a later optimisation behind the same material type.
(c) Lighting on the CPU: exact but slow and useless for the Modern look.

**Numbers a program reads back.**
(a) A line-by-line port of Blitz3D's `geom.h` (Vector, Matrix, Quat,
Transform) in single precision, same operations in the same order: chosen.
(b) `System.Numerics` throughout: less code, but Euler angles and chained
transforms differ in printed digits. `System.Numerics` types remain the
public surface; the ported maths is internal to the world layer.

**Checking pictures.**
(a) The test program calls `SaveBuffer` itself on both sides; a comparer
masks triangle edges and applies a tolerance: chosen.
(b) Capturing the real window from outside: fragile and intrusive.

## Design

### 1. Draw layer additions (engine, public)

What the mesh layer needs and the Draw layer lacks today:

- Uniform arrays (float, vector, matrix) on `Shader`.
- Separate clearing of colour and depth on `Frame`, restricted to the
  viewport.
- A line topology next to triangles (wireframe is drawn as lines built
  from the triangles **(my call)**: GL ES has no polygon mode).
- Texture wrap chosen per axis; mipmaps kept current when pixels change.
- Depth on the render target a Blitz display uses.
- Whatever else the classic shader turns out to need is added here as a
  general feature, never as a private hook.

### 2. Mesh layer (engine, public, namespace `Bolt`)

Immediate 3D drawing with everything passed explicitly.

- `Vertex3D`: position, normal, colour, two texture coordinate sets.
- `Mesh`: vertices and triangles on the GPU with a CPU copy; can be
  rebuilt or updated every frame (the `flag` sample does).
- `Material`: colour, alpha, shininess, blend (replace, alpha, multiply,
  add), effect flags (full bright, vertex colour, flat shaded, no fog,
  two-sided, vertex alpha), and up to 8 texture layers. A layer has a
  texture, a blend (alpha, multiply, add, dot3, multiply 2x), a coordinate
  set, a 2D transform (scale, offset, rotation), and flags (alpha, masked,
  sphere map, clamp per axis).
- `Camera`: view transform, projection (perspective by zoom, or
  orthographic), near and far range, viewport, fog (off or linear, colour,
  range).
- `Light`: directional, point or spot; colour; range; inner and outer cone.
- `SceneSettings`: ambient colour and the lights in effect.
- `frame.DrawMesh(mesh, material, transform, camera, scene)`.

The classic shader reproduces, from `gxruntime/gxscene.cpp` and
`gxlight.cpp`:

- Per-vertex lighting, interpolated; flat shading uses the first
  vertex's lit colour for the face, as Direct3D does (GL ES takes the
  last, so the mesh layer reorders or duplicates vertices for flat
  materials). Diffuse and ambient material colour come from the material colour;
  vertex colour replaces it only with the vertex-colour flag.
- At most 8 lights; when more are given, the first 8 are used.
- Point and spot attenuation is `range / distance`. `LightRange` only
  scales this falloff; it never cuts the light off (Blitz3D leaves
  Direct3D's cut-off range at its maximum). Whether the factor is clamped
  near the light, and what happens at distance 0, is measured on the
  oracle and matched.
- Spot cones: the angles given are full cone angles (Direct3D's theta and
  phi), so the shader works with half of each; falloff 1; defaults inner
  0, outer 90 degrees; clamped to 0..180 with outer at least inner.
- Hidden lights give no light.
- Specular only when shininess > 0: colour `min(shininess, 1)`, power
  `shininess * 128`, white light, added after texturing.
- Default ambient 0.5 grey; full bright means white ambient and no lights.
- Texture layers combine in order with Blitz's stage formulas, all in one
  pass; a new texture's blend is multiply; a layer with blend 0 is
  skipped; sphere maps take coordinates from the camera-space normal.
- Alpha test happens only when layer 0's texture is masked: a pixel is
  kept when its alpha is greater than `128/255 * alpha` (reference 0 with
  vertex alpha).
- A surface is transparent when its blend is not replace after Blitz3D's
  rules (`brush.cpp`): an alpha texture without the mask flag, entity
  alpha below 1, or vertex alpha force alpha blending.
- Linear fog between the fog range. Whether it is evaluated per pixel or
  per vertex is measured on the owner's real Blitz3D and matched.
- Projection: `frustum width = near * 2 / zoom`, height by the viewport's
  aspect; depth mapped for OpenGL.

### 3. World layer (engine, public, namespace `Bolt.World` **(my call)**)

Blitz3D's scene model as ordinary C# objects.

- `World`: owns entities, ambient light, wireframe switch; `Update()`;
  `Capture()`; `Render(frame, tween)`.
- `Entity` (base): parent and children, name, visible/hidden, order,
  local position, rotation and scale with the world values derived;
  move, turn, translate, point at, align to vector; copy; free.
  Kinds in this milestone: `Pivot`, `Model` (a mesh with surfaces),
  `CameraEntity`, `LightEntity`.
- `Model`: a list of `Surface`s (vertices, triangles, a brush), entity
  colour, alpha, shininess, blend, effects, textures per layer; the mesh
  operations (fit, scale, rotate, position, flip, update normals, add
  mesh, paint, measure width/height/depth, count and read surfaces,
  vertices and triangles). A copy shares its surfaces with the original
  for good, as in Blitz3D: editing the mesh of one changes all copies.
  Also `LightMesh` (bakes a light into vertex colours; `fakelight` uses
  it), `MeshCullBox` (accepted; culling is ours to do or not),
  `MeshesIntersect` and `EntityAutoFade`.
- `Brush` and `WorldTexture` (an engine texture plus Blitz's per-texture
  settings: flags, blend, coordinate set, scale, position, rotation).
- Primitive builders: cube, sphere, cylinder, cone with Blitz3D's exact
  vertex counts, sizes, default segments and texture coordinates
  (`meshutil.cpp`).
- Render order, from `world.cpp`: cameras by `EntityOrder`, highest
  first; per camera the viewport is cleared according to its clear mode;
  then entities with order above 0, highest first, each drawn with depth
  off, its transparent surfaces straight after its opaque ones; then
  unordered opaque surfaces with depth; then unordered transparent ones
  far to near by entity distance with depth test only; then entities with
  order below 0 like those above 0. Where Blitz3D leaves the order among
  equal values unspecified we use creation order **(my call)**. Entities
  with alpha 0 or less are skipped. Lights are taken in entity-tree order.
- Maths: the internal port of `geom.h` described above. Everything is
  computable without a window, so the world layer is unit-tested headless;
  only `Render` needs a device.

### 4. Blitz layer

- `Graphics3D` opens the display as `Graphics` does, with a depth buffer,
  and creates the run's `World`. The mode-query commands the launcher uses
  already exist.
- `RenderWorld` flushes pending 2D drawing and renders into the current
  back buffer; 2D commands after it draw on top; `Flip` is unchanged.
- Entities, textures, brushes and surfaces are integers from the handle
  table, with the same always-on handle checks and Blitz debug-mode
  messages as the 2D commands.
- `TextureBuffer` exposes a texture as a 2D buffer, so `SetBuffer`,
  drawing, text, pixel commands and `CopyRect` work on textures through
  the existing surface machinery.
- `LoadTexture` uses the existing image loading; flags as in Blitz3D
  (colour and mipmap always added for files; alpha from the mean of red,
  green and blue when the file has none; black is transparent when
  masked). Textures are stretched up to power-of-two sizes exactly as
  Blitz3D does, since that changes both the picture and what
  `TextureWidth`, `TextureHeight` and the texture buffer report.
- Accepted with no effect and listed in the differences document
  **(my call)**: `HWMultiTex`, `AntiAlias`, `Dither`, `WBuffer`. With
  `HWMultiTex` off real Blitz3D draws extra layers as separate unlit
  passes, which changes the picture (`multi_tex` toggles it with Space);
  we always draw as with it on. `HWTexUnits` answers 8;
  `GfxDriverCaps3D` answers as a card with cube maps absent. A texture
  asked for with the cube-map flag is created as a plain texture.
- Wireframe keeps back-face culling, as Direct3D does: edges of
  triangles facing away are not drawn **(my call on doing it where the
  lines are built)**.

### Commands

In scope, by group (the plan lists them by name from the command table):

- World and setup: `Graphics3D`, `RenderWorld`, `UpdateWorld`,
  `CaptureWorld`, `AmbientLight`, `WireFrame`, `ClearWorld`, statistics
  (`TrisRendered`).
- Entities: create pivot, camera, light, cube, sphere, cylinder, cone,
  mesh; position, move, translate, turn, rotate, scale, point, align;
  parent and hierarchy queries; all getters; show, hide, free, copy, name,
  order; colour, alpha, shininess, effects, blend, texture, paint;
  `TForm…`, `EntityDistance`, `DeltaYaw/Pitch`, `VectorYaw/Pitch`,
  `EntityInView`, `EntityVisible` is out (it needs picking).
- Cameras: viewport, clear colour and mode, range, zoom, projection mode,
  fog mode, colour and range, `CameraProject` and `Projected…`.
- Lights: colour, range, cone angles.
- Textures and brushes: all of them except cube-map face selection.
- Mesh building and editing: all surface, vertex and triangle commands
  and the mesh operations above.

Out of scope commands keep their "not implemented" stop.

### Checking against real Blitz3D

- **Numbers.** Conformance programs print values; the existing oracle
  compares text. They open `Graphics3D 320,240,0,2` on the real side.
- **Pictures.** The oracle tool gains a mode in which the program ends by
  `SaveBuffer`-ing its back buffer to a file the tool collects. Reference
  pictures are recorded only behind `BOLT_RECORD_ORACLE=1` and checked in;
  normal test runs compare our picture with the recorded one.
- **The comparer** **(my call on the starting numbers; tuned by ruling and
  recorded)**: a pixel is an edge pixel if, in the reference, any of its 8
  neighbours differs from it by more than 16 in a channel. Non-edge pixels
  must be within 2 per channel for untextured scenes and within 8 for
  textured ones, for at least 99.5% of them; no more than 2% of the
  picture may be edge pixels that differ by more than 64. A failing
  comparison writes both pictures and a difference picture next to the
  test output.
- Scenes: each light type alone and combined, more than 8 lights, range
  and cone falloff, shininess, every effect flag, every entity blend,
  alpha ordering, entity order, each texture blend and flag, texture
  transforms, two coordinate sets, fog, zoom and range, several viewports,
  clear modes, wireframe, each primitive at default and odd segment
  counts, hierarchy with scale.

### Tracks

Three tracks can run side by side, then two more in sequence
**(my call)**:

1. **Engine**: Draw additions, mesh layer, classic shader, C# sample.
2. **World**: maths port, entities, models and mesh operations, primitives,
   brushes; headless, no rendering.
3. **Oracle**: picture mode and the comparer.
4. **World rendering**: `World.Render` on the mesh layer; C# sample.
5. **Blitz**: commands, `Graphics3D`, texture buffers, picture and number
   conformance, the seven programs, reports, documents.

## Done when

- The seven programs run unchanged through `bolt run`, each with a smoke
  test that scripts the launcher and checks the scene drew.
- Number conformance and picture comparison pass against real Blitz3D for
  the scene list above; every remaining difference is in
  `docs/blitz-differences.md`.
- The corpus compile report still shows 325 of 328; the command coverage
  report shows the new counts.
- A report gives draw calls and frame time for the seven programs and a
  stress scene, with improvement ideas noted, not built.
- Build with 0 warnings; all test projects pass.

## Left to the builder

File layout inside the layers; exact C# member names beyond those above;
shader source organisation; test names; how copies share surfaces; the
order of tasks inside a track.
