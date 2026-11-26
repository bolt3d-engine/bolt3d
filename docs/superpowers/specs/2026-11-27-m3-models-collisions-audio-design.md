# Milestone 3: models, animation, collisions, terrain, sprites, sound

Date: 2026-11-27. Builds on Milestone 2 (merged into `main` at `7591826`).
Overall design: `2026-11-23-blitz-engine-design.md`. Things marked
**(decided)** are the owner's; **(my call)** are mine and open to correction.

## Intent

The rest of what Blitz3D games are made of: loaded models, animation,
collisions, picking, terrain, sprites, planes, mirrors and sound. At the
end all 21 programs in `samples/mak` run unchanged, which was the overall
design's first finish line.

## Goals

1. `bolt run` runs, unchanged, the 14 remaining `samples/mak` programs:
   `anim`, `castle`, `collide`, `createanim`, `dragon`, `driver`,
   `firepaint3d`, `insaner`, `insectoids`, `pick`, `teapot`, `tex_render`,
   `tron`, `xfighter`; the 7 from Milestone 2 keep running.
2. The 75 remaining 3D commands and the 17 audio commands exist, except
   the BSP commands (see non-goals), which keep their "not implemented"
   stop.
3. Everything a program can read back in these areas matches real Blitz3D
   as Blitz prints it, within the variance the owner accepted for 3D
   (last-digit differences are documented, not chased): collision and
   pick results, entity positions after `UpdateWorld`, terrain heights,
   animation times, and the surfaces, vertices and sizes of loaded models.
4. Each feature is in the engine's public C# API (scene layer and a new
   audio package) with documentation; the Blitz commands stay thin.

## Non-goals

Quake 3 BSP levels (`LoadBSP`, `BSPLighting`, `BSPAmbientLight`: no
bundled program ships a `.bsp`); tracker music and MIDI;
CD audio; a physics library; speed work beyond what is named here; the Modern look;
modern model formats (glTF and the like).

## Anti-goals

- No "improved" collision response for Blitz programs: Blitz3D's rules
  exactly, because game logic is built on them. **(decided)** A real
  physics library (Jolt, Bullet or similar) is a desired later step for
  the engine, beside Blitz3D's collisions, not instead of them; it is
  recorded in the roadmap.
- No native model-import library. **(decided)** Modern formats, when they
  come, come through a managed glTF library; Assimp is dropped from the
  roadmap.
- No 3D logic in `Bolt.Blitz`, and nothing audio in the graphics engine:
  `Bolt` gains no audio dependency.
- No hard performance limits; naive first, measured, ideas written down.

## Constraints

- .NET 10, Silk.NET, OpenGL 3.3 core kept within GL ES 3.0. New NuGet
  packages are allowed only for sound: `Silk.NET.OpenAL`, an OpenAL Soft
  native package, and managed decoders for MP3 and OGG. **(my call on
  the exact packages: `NLayer` and `NVorbis`, both managed and
  permissively licensed; the plan confirms licences before adding.)**
- Layering as before: Draw → mesh → scene → Blitz commands. Sound is a
  separate assembly `Bolt.Audio` that `Bolt.Blitz` references and `Bolt`
  does not.
- Owner's standing rulings: 2D exact; 3D variance acceptable and
  documented; NaN behaviour kept with a debug warning; no-effect commands
  warn once in debug mode; checks always on with Blitz3D's debug-mode
  messages; real Blitz3D runs only windowed, small and self-ending.

## Approaches considered

**Model loading.** (a) Own loaders following Blitz3D's: chosen
**(decided)**; same surfaces, counts and animation as real Blitz3D, no
native dependency. (b) Assimp: more formats, but its own vertex merging
and a native library per platform.

**Collisions.** (a) Line-by-line port of `collision.cpp`,
`meshcollider.cpp` and the collide loop in `world.cpp`: chosen
**(decided)**. (b) A physics library now: cannot reproduce stop and
slide; wanted later as a separate feature.

**Animation.** (a) In the shader **(decided)**: bone skinning and the
blend between two MD2 frames happen on the GPU; the mesh layer gains
bone weights and a second position stream. (b) Animated vertices
computed on the CPU each frame: simpler, slower with many models.

**Mirrors.** (a) The scene drawn a second time, reflected, into a
smaller picture that becomes the background of the normal pass
**(decided: re-render, at lower resolution)**. (b) Blitz3D's way, the
reflected pass at full resolution straight into the display: twice the
drawing cost for something usually seen through a tinted floor.

**Terrain.** (a) Full detail in chunks with view culling: chosen. (b)
Port of Blitz3D's per-frame re-triangulation: faithful popping, complex,
pointless on modern cards.

**Sound.** (a) `Bolt.Audio` over OpenAL with managed decoders: chosen.
(b) A Windows-only library: redone for the later Linux and macOS pass.

## Design

### 1. Scene layer additions (engine, `Bolt.Scene`)

**Loaded models.** `ModelLoader` reads a file into a tree of entities
exactly as Blitz3D's loaders build it:

- `.x`: our own parser for the text and binary forms (versions 0302 and
  0303; compressed forms are refused with a clear message), then the
  logic of `loader_x.cpp`: frames, meshes, materials, texture file names,
  normals, texture coordinates, animation keys.
- `.3ds`: port of `loader_3ds.cpp` (chunk parser, materials, keyframer).
- `.b3d`: port of `loader_b3d.cpp`, including bones and weights.
- `.md2`: port of `md2rep.cpp` with its normals table.
- Three ways in, as Blitz3D's loader hints: `Load` (as `LoadMesh`: no
  animation is read, every mesh is moved by its world transform and
  merged into one model with Blitz3D's merge, so surface counts match);
  `LoadAnimated` (as `LoadAnimMesh`: hierarchy kept, every `.x` frame an
  entity, animation read, the model posed at frame 0); `LoadSequence` (as
  `LoadAnimSeq`: geometry skipped, keys matched to existing nodes by
  name, unmatched nodes get an empty sequence).
- The `.x` parser handles what the sample files contain: text and binary,
  files that declare their own templates, unknown data objects skipped
  (`VertexDuplicationIndices`), materials given inline or by name;
  normals and texture coordinates used only when their count equals the
  vertex count; key types 0, 1 and 2; material textures loaded with
  flags 0.
- The loader transform matrix (`LoaderMatrix`); textures found relative
  to the model file through the existing texture loader and its filters.
- A missing or unreadable file gives null (the Blitz command returns 0).

**Animation.** `Animator` on an entity: key arrays for position, scale
and rotation per node; sequences (`AddSequence`, `ExtractSequence`,
`LoadSequence` from a file); `Animate(mode, speed, sequence, transition)`
with modes loop, ping-pong and one-shot and transition blending as
`animator.cpp`; `SetTime`, and the getters. Manual keys (`SetAnimKey`)
on any entity. Node animation (`.x`, `.3ds`, manual keys) only moves
entities and needs nothing from the shader. Bones (`.b3d`) deform the
mesh in the shader: the scene layer hands the mesh layer the bone
matrices each frame. MD2 models are their own entity kind; the shader
blends between the two frames around the current time. What a program
reads back from an animated mesh (`VertexX` and the like) is the
unanimated mesh, as in Blitz3D, and collisions and picks use it too. Tweening (`Capture`) covers bones; MD2 frames are not
tweened, as in Blitz3D.

**`World.Update(elapsed)`** works as Blitz3D's: it goes through enabled
(not hidden) entities in tree order and for each one advances its
animation, then runs its collisions, then sets its velocity from the
distance moved. Animation and collisions are interleaved per entity, not
two passes; results depend on that order, and the velocity feeds 3D
sound.

**Copying.** `Copy` works for every new kind as `Object::copy` does:
children first; an animator on the copy drives the copied nodes, not the
originals (bones likewise); loaded and skinned models, MD2 models,
sprites, planes and terrain copy with their type, radius, blend and
settings; copies are shown and reset.

**Collisions.** Entity type, radius (with the separate y radius), box;
`World.Collisions(sourceType, destType, method, response)` and
`ClearCollisions`; `World.Update` runs Blitz3D's collide loop: a moving
sphere against spheres, triangles (through the existing triangle tree,
completed with the sweep tests) and boxes; responses stop, slide and
slide without climbing; the per-entity list of collisions with position,
normal, time, entity, surface and triangle; `ResetEntity`.

**Picking.** Pick mode per entity (sphere, polygon, box) and the
"obscurer" flag; `EntityPick`, `LinePick`, `CameraPick` on the same hit
tests; the picked result; `EntityVisible`.

**Terrain.** A terrain entity created empty or from a heightmap image.
Heights are stored as Blitz3D stores them (one byte, `height * 255`
truncated) and grid indices wrap at the edge, so reads after
`ModifyTerrain` and at the border match; `TerrainHeight`, the
`TerrainX/Y/Z` conversions (bilinear over the grid) and `TerrainSize` as
Blitz3D computes them; its own collision as `terrainrep.cpp`, so
collisions and picks against it match. Drawn as full-detail chunks
**(my call: 64x64 cells per chunk)**, each cell split along the same
diagonal Blitz3D's collision uses so picture and collisions agree,
texture coordinates `(x, size - z)`, chunks outside the view skipped;
shading on or off. `TerrainDetail` is accepted, stored and has no effect
on the picture, heights or collisions (debug warning).

**Sprites.** `Sprite` entity: view modes 1 camera-facing, 2 fixed,
3 upright, 4 yaw-only; rotation, scale, handle; tweening covers rotation
and scale. A created sprite is full bright; a loaded one is full bright
with its blend chosen from the texture flags (masked: replace; alpha:
alpha; otherwise additive), as `bbLoadSprite`. A sprite is an ordinary
model for ordering: it goes through the same opaque and far-to-near
transparent queues as everything else. Drawn as a quad built at draw
time, one draw call each.

**Planes.** `Plane` entity: an infinite plane in its own space, so moving,
rotating or scaling the entity slides, turns or stretches its texture
(texture coordinates are the plane's local x and z). One-sided: nothing
is drawn when the eye is on or below it. Drawn as one large quad covering
the part of the plane inside the view up to the far range **(my call: no
grid; Blitz3D's grid exists for per-vertex fog and lighting; ours is lit
at the quad's corners and fogged per pixel, noted as a difference)**.
Collisions and picks against it are exact.

**Mirrors.** `Mirror` entity. For a camera with visible mirrors,
`World.Render` first draws the scene once per mirror with the camera
reflected through the mirror's plane and triangle winding flipped, as
`world.cpp` does, but into a smaller render target (`World.MirrorScale`,
**my call: default 0.5 of the viewport in each direction**, settable up
to 1), and puts that picture in the camera's viewport as the background
of the normal pass. As in Blitz3D there is no clipping at the mirror
plane, so geometry below it shows in the reflection. Unlike Blitz3D the
reflection does not share the depth buffer with the normal pass, so
reflected geometry can never hide real geometry (in Blitz3D it can;
noted as a difference). Planes follow their eye-side rule in the
reflected pass and sprites swap their winding.

**Render list.** Gains the new kinds and the mirror passes; ordering
rules unchanged.

### 1b. Mesh layer additions (engine)

- Skinned meshes: per-vertex bone indices and weights (up to 4 bones a
  vertex, as `.b3d` allows) and an array of bone matrices passed with the
  draw; the classic shader applies them before lighting, in both lighting
  modes. **(my call: a limit of 128 bones a mesh, more is an error naming
  the limit.)**
- Morphed meshes: a second position and normal per vertex and a blend
  factor, for MD2.
- Both are optional parts of the vertex data, so ordinary meshes cost
  what they cost today.
- A camera-facing quad and a clipped large quad need nothing new.

### 1c. Cube maps **(decided: wanted, in a modernised way; the shape below is my call)**

- Draw layer: a cube-map texture kind (six faces, mipmaps, seamless
  filtering across face edges), usable as a shader texture and as a
  render target one face at a time.
- Mesh layer: a texture layer may hold a cube map, with a mode as
  Blitz3D's `SetCubeMode`: reflection (1, the default), normal (2) and
  refraction (3). The lookup direction is computed per pixel from the
  surface normal and the view direction, in both lighting modes; Blitz3D
  computes it per vertex, so reflections on coarse meshes are smoother
  here. That, the seamless edges and the mipmaps are the modernisation.
- Scene layer: a texture created or loaded with the cube-map flag (128)
  is a real cube map; a loaded file holds the six faces side by side in
  one row, as Blitz3D expects. `SetCubeFace` chooses which face the
  texture's 2D buffer and `CopyRect` address, so Blitz3D programs that
  render six views and copy each into a face work as written.
- One addition for C# users: `World.RenderCubeMap(texture, position)`
  renders the six views around a point into a cube map in one call (the
  usual way to get a live reflection of the surroundings). A Blitz
  command for it waits for Milestone 5's new commands.
- The no-effect warnings for `SetCubeFace`, `SetCubeMode` and the flag
  are removed.

### 2. `Bolt.Audio` (new engine package)

A small public API over OpenAL, with no dependency on `Bolt`:

- `AudioDevice` (opened on first use; if no device can be opened,
  everything becomes silent and nothing throws).
- `Sound.Load(path)`: WAV (PCM 8/16-bit, mono/stereo), MP3 and OGG,
  decoded to memory; `Loop`, default `Pitch`, `Volume`, `Pan`.
- `sound.Play()` → `Channel`: `Stop`, `Pause`, `Resume`, `Pitch` in Hz,
  `Volume` 0..1, `Pan` -1..1, `IsPlaying`.
- `Music.Play(path)` → `Channel`, streamed.
- 3D: `Listener` (position, velocity, orientation; rolloff, doppler and
  distance scale) and `sound.Play3D(position, velocity)` with a channel
  whose position can be updated.
- A null backend for tests, so sound logic is unit-tested without a
  device.

### 3. Blitz layer

- Thin commands for every group, in their own files, with the handle
  kinds and checks as in Milestone 2.
- `UpdateWorld` drives collisions and animation.
- `Load3DSound` loads as mono. `CreateListener`'s rolloff, doppler and
  distance factors map onto OpenAL's inverse-distance model **(my call:
  the plan states the formula; judged by ear at the end)**. A channel
  started by `EmitSound` keeps playing at its last position after its
  entity is freed.
- Sound: sound and channel handles; `PlayMusic` returns 0 for tracker and
  MIDI files with a debug warning naming the format; `PlayCDTrack`
  returns 0 with the no-effect warning; `CreateListener`/`EmitSound` map
  to the 3D API with entity positions and velocities taken at
  `RenderWorld`, as Blitz3D does; a WAV holding MP3 data is decoded as
  MP3.
- `bolt run --mute` and `BlitzRunOptions.Mute` **(my call)**, so tests
  and unattended runs are silent; tests always run muted or on the null
  backend.

### Checking against real Blitz3D

- **Numbers** through the existing oracle: loaded-model counts, sizes and
  sample vertices for every model file in the samples; collision
  sequences (scripted movements, then every `Collision…` value and the
  final positions) for each method and response; picks; terrain heights
  and conversions; animation times and animated vertex positions at
  chosen frames; `ChannelPlaying` over time.
- **Pictures**: our own baselines for new scenes (sprites in each view
  mode, plane, mirror, terrain, an animated model at fixed times), and
  the side-by-side page extended with the 14 programs and the new scenes
  for the owner's review at the end.
- **Sound** has no read-back beyond `ChannelPlaying`: the decoders are
  unit-tested on sample data, the mixing parameters on the null backend,
  and the owner listens at the end.

### Tracks

Side by side **(my call)**:

1. **Loaders**: the `.x` parser, then `.x`, `.3ds`, `.b3d`, `.md2`.
2. **Collisions and picking**.
3. **Terrain**.
4. **Sprites, planes, mirrors**.
5. **Audio** (`Bolt.Audio`).

Also side by side: **mesh-layer skinning and morphing**, and **cube maps**. Then:
**Animation** (needs the loaders and the skinning), then the **Blitz commands** per
group, then the **14 programs**, reports, documents and the side-by-side
page.

## Done when

- All 21 `samples/mak` programs run unchanged through `bolt run`, each
  with a smoke test, and someone has looked at a picture of each.
- Number conformance passes against real Blitz3D for the groups above;
  every known difference is in `docs/blitz-differences.md`.
- Command coverage: 3D 231 of 234 (all but BSP), audio 17 of 17; cube maps work.
- A report gives frame times and draw calls for the 14 programs and for
  stress scenes (many sprites, a 1024x1024 terrain, 50 animated models),
  with improvement ideas.
- The roadmap in the overall design is updated: Assimp removed, glTF
  through a managed library noted as the route to modern formats, a
  physics library (Jolt, Bullet or similar) noted as a desired later
  step, the first finish line reached.
- Build with 0 warnings; all test projects and oracle passes green.

## Left to the builder

File layout; C# member names beyond those above; chunk size tuning;
internal data layout for keys and bones; test names; the order of tasks
inside a track.
