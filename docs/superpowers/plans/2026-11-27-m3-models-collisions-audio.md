# Milestone 3: Models, Animation, Collisions, Terrain, Sprites, Sound Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** All 21 `samples/mak` programs run unchanged through `bolt run`: loaded models, animation, collisions, picking, terrain, sprites, planes, mirrors, cube maps and sound.

**Architecture:** The scene layer (`src/Bolt/Scene`) gains our own model loaders, an animator, a line-by-line port of Blitz3D's collisions and picking, terrain, sprites, planes and mirrors; the mesh layer gains shader skinning, frame morphing and cube-map layers; sound is a new assembly `Bolt.Audio` over OpenAL. `Bolt.Blitz` adds thin commands.

**Tech Stack:** .NET 10, C#, Silk.NET (OpenGL 3.3 core within GL ES 3.0; `Silk.NET.OpenAL` + OpenAL Soft), managed MP3/OGG decoders, xUnit, the Blitz3D oracle.

**Spec:** `docs/superpowers/specs/2026-11-27-m3-models-collisions-audio-design.md` (approved 2026-11-27). Overall design: `docs/superpowers/specs/2026-11-23-blitz-engine-design.md`.

## Global Constraints

- **Layering.** Draw → mesh → scene → Blitz commands, each on the public API of the one below. No Blitz concept in `src/Bolt`; no 3D logic in `src/Bolt.Blitz`; `Bolt` has no audio dependency (`Bolt.Blitz` references `Bolt.Audio`).
- **Authority for numbers:** real Blitz3D 1.98 (oracle), then the manual, then the C++ under `%LOCALAPPDATA%/Bolt/corpus/6beb288cb5962393684a59a4a44ac11524894939/` (`blitz3d/`, `bbruntime/`, `gxruntime/`). Follow `.superpowers/sdd/rules-blitz3d.md`: programs sent to real Blitz3D open the display as a literal `Graphics3D w,h,0,2` at most 640x480, end by themselves, run only through the oracle tool; never modify or run anything in `Original/` or the corpus (copy to a temp folder); never kill a process by name.
- **Owner's rulings.** 2D stays exact. In 3D, last-digit differences from real Blitz3D (x87 precision) are documented, not chased; pictures are never a pass/fail gate against real Blitz3D. A command that produces NaN keeps Blitz3D's result and warns once in debug mode (`<Command> produced NaN: <why>`). A command with no effect warns once in debug mode (`<Command> has no effect in Bolt`). Checks always on with Blitz3D's debug-mode messages; no CLR exception escapes a command. A finding from real Blitz3D that would change how valid programs behave is reported to the controller before a task is spent on it.
- **Collisions are Blitz3D's, ported line by line** (`collision.cpp`, `meshcollider.cpp`, the collide loop of `world.cpp`), same operations in the same order, single precision, comparisons that real Blitz3D evaluates as "true on NaN" through `BGeom.LessX87` where measured.
- **Animation runs in the shader** for bones and MD2 frames; what a program reads back from an animated mesh, and what collisions and picks use, is the unanimated mesh.
- **Mirrors** are a second, reflected render into a smaller target (`World.MirrorScale`, default 0.5), used as the background of the normal pass; no clipping at the mirror plane.
- **Terrain** is drawn at full detail in chunks of 64x64 cells; heights stored as one byte (`height*255` truncated) with wrapping grid indices; `TerrainDetail` has no effect (warning).
- **Sound:** WAV (PCM 8/16-bit, mono/stereo), MP3, OGG. Tracker music, MIDI and CD audio do nothing and warn. No device, or `Mute`, means silence without errors. Tests never make sound: null backend or mute.
- **Not in scope:** `LoadBSP`, `BSPLighting`, `BSPAmbientLight` keep the "not implemented" stop.
- **No speed work, no hard limits** beyond those named (128 bones a mesh). One draw call per surface, sprite or chunk. Measure and write down.
- New NuGet packages only for sound, after checking licences (permissive only) and recording them in `docs/third-party.md`. .NET 10, 0 warnings, existing tests keep passing. Tests first; say which runs were red. Commit after each task with the attribution line your session specifies; never commit `.superpowers/`, `Original/`, `External/`.
- On-screen tests open windows on the owner's desktop: use `--filter` while working and run a smoke project in full once per task.

## Review Focus

1. Broken or hostile files: a truncated `.x`, `.3ds`, `.b3d`, `.md2`, WAV, MP3 or OGG, a `.x` with a huge count field, a heightmap of 1x1 or 5000x3: the load returns nothing (the Blitz command 0) quickly, without a CLR exception and without allocating by the file's claim. Tests in X1-X5, T1, A1, A2.
2. Freeing and copying in the middle of things: `FreeEntity` on an entity during `UpdateWorld` aftermath (a collided-with entity freed, then `CollisionEntity` read), a sound freed while its channel plays, an animated model copied mid-transition, a mirror or terrain freed between `RenderWorld` calls: Blitz behaviour or a Blitz error, never a CLR exception or a GPU/audio object used after disposal. Tests in C2, N1, A1, S3, B-tasks.
3. Degenerate motion: an entity that does not move, moves by NaN, starts inside a wall or another sphere, radius 0, a collision rule of a type with itself, 100 iterations of the loop exhausted: results as real Blitz3D, no hang. Tests in C1, C2.
4. Time: `UpdateWorld` with elapsed 0 or negative, `Animate` with speed 0 or negative, a transition longer than the sequence, `SetAnimTime` beyond the end, sequence numbers that do not exist: as real Blitz3D. Tests in N1.
5. Sound without a device, and many sounds: 300 `PlaySound` calls in a loop, a channel handle used after its sound ended, `ChannelPitch 0`: silence or Blitz3D's behaviour, no exception, no leak of sources. Tests in A1, B4.

---

## File Structure

```
src/Bolt/Graphics/…                  cube-map textures (G2)
src/Bolt/Mesh/…                      skinning and morph streams, cube layers (G1, G3)
src/Bolt/Scene/
  Loading/XFile.cs, XLoader.cs, Loader3ds.cs, LoaderB3d.cs, Md2Data.cs, ModelLoader.cs, MeshCollapse.cs
  Animation/AnimationKeys.cs, Animator.cs, Bones.cs, Md2Model.cs
  Collision/Collision.cs, CollideLoop.cs, Picking.cs, Geom additions (BLine, BPlane)
  Terrain.cs, TerrainRender.cs, Sprite.cs, Plane.cs, Mirror.cs
src/Bolt.Audio/                      AudioDevice, Sound, Channel, Music, Listener, decoders, NullBackend
src/Bolt.Blitz/Runtime/Commands/     LoadingCommands, AnimationCommands, CollisionCommands, PickCommands,
                                     TerrainCommands, SpriteCommands, AudioCommands (+ edits to TextureCommands)
tests/…                              mirrors of the above; tests/Bolt.Audio.Tests (new project)
```

## Tracks and order

`U0` first, alone. Then side by side in worktrees (at most four at a time): `X` loaders, `C` collisions and picking, `T` terrain, `S` sprites/planes/mirrors, `A` audio, `G` mesh layer and cube maps. Then `N` animation (needs X and G1). Then `B` commands (B1-B5 side by side), then B6, B7.

---

### Task U0: update order and extension seams

**Files:** Modify `src/Bolt/Scene/World.cs`, `Entity.cs`, `Model.cs`, `RenderList.cs`, `WorldRenderer.cs`. Test: `tests/Bolt.Tests/Scene/UpdateOrderTests.cs`, `RenderSeamTests.cs`.

**Produces (so that every later track adds files instead of editing shared ones):**
- `World.Update(float elapsed = 1)` as `World::update` in `world.cpp`: enabled (not hidden, own or ancestor) entities in tree order; for each: `BeginUpdate(elapsed)`, then the world's collide step for that entity (an internal `World.Collider` object with `void Collide(Entity e, float elapsed)`, a no-op implementation until C2 replaces it), then `EndUpdate(elapsed)`; afterwards `Entity.Velocity` (`Vector3`, public getter) is the distance moved in world space divided by elapsed (as `object.cpp endUpdate`; 0 when elapsed is 0 — confirm in source).
- `Entity`: `private protected virtual void BeginUpdate(float elapsed)`, `EndUpdate(float elapsed)`; `private protected virtual bool HitTest(in HitQuery query, ref HitResult result)` (types defined in C1; declare the virtual with placeholder struct types in `Scene/Collision/HitTypes.cs` now: `HitQuery` {line origin, direction, radius}, `HitResult` {time, normal, surface, triangle index}).
- Render seam: an entity kind contributes its own draw items: `private protected virtual void CollectDrawItems(RenderCollector collector)` on `Entity` (existing `Model` moves its logic into its override, behaviour unchanged); a draw item may carry its own engine `Mesh` and `Material` provider and per-draw extras (bone matrices, morph factor) through a small `IDrawSource` interface the renderer calls at draw time; a hook for pre-passes per camera (`RenderList` gains `IReadOnlyList<PrePass>`, empty for now; S3 fills it for mirrors).
- All existing tests and the 38+16 picture baselines unchanged.

- [ ] Tests first: update order over a three-level tree with a hidden branch (a recorded sequence of Begin/Collide/End calls through test subclasses); velocity after a move with elapsed 1, 2, 0; a test entity kind that contributes a draw item with its own mesh and is drawn; baselines still pass.
- [ ] Implement; run all four test projects; commit.

---

## Track X: loaders

Expected numbers come from real Blitz3D loading the same file (`CountSurfaces`, `CountVertices`, `CountTriangles`, `MeshWidth/Height/Depth`, sample `VertexX/Y/Z/NX/U/V`, child names and counts, brush colours, `TextureName`). Model files are in the corpus (`_release/samples/**`); tests copy what they need to a temp folder and are skipped with a reason when the corpus is absent.

### Task X1: `.x` file parser
**Files:** Create `Scene/Loading/XFile.cs`. Test: `tests/Bolt.Tests/Scene/Loading/XFileTests.cs`.
**Produces:** `internal sealed class XFile { static XFile? Parse(ReadOnlySpan<byte> data, out string? error); IReadOnlyList<XObject> Objects; }`, `XObject { string Template; string Name; IReadOnlyList<XValue> Values; IReadOnlyList<XObject> Children; references by name }`: text and binary forms, headers `xof 0302txt`, `0303txt`, `0302bin`, `0303bin` (32- and 64-bit float sizes as the header says); `tzip`/`bzip` give `error = "compressed .x files are not supported"`; built-in templates (Frame, FrameTransformMatrix, Mesh, MeshNormals, MeshTextureCoords, MeshMaterialList, Material, TextureFilename, AnimationSet, Animation, AnimationKey, …) plus templates declared in the file; unknown data objects kept as opaque children so loaders can skip them.
- [ ] Tests first: tiny hand-written text and binary files for each construct; every `.x` in the corpus parses (theory over files) with the object counts by template printed to a checked-in expectation; Review Focus 1 (truncated file, count field of 2^31).
- [ ] Implement; commit.

### Task X2: `.x` loader, `LoadMesh` collapse, `ModelLoader`
**Files:** Create `XLoader.cs`, `MeshCollapse.cs`, `ModelLoader.cs`. Test: `tests/Bolt.Tests/Scene/Loading/XLoaderTests.cs`.
**Produces:** `public static class ModelLoader { static Entity? Load(World world, string path, Entity? parent = null); static Entity? LoadAnimated(World world, string path, Entity? parent = null); static Matrix4x4 GetLoaderMatrix(string extension)/SetLoaderMatrix(string extension, Matrix4x4) on World }` by extension; the logic of `loader_x.cpp` and of `bbLoadMesh`/`bbLoadAnimMesh`/`collapseMesh` in `bbblitz3d.cpp` (hints: collapse skips animation and merges every mesh by its world transform with `MeshModel::add`; animated keeps every Frame as a mesh entity). Animation keys are parsed into a neutral `LoadedAnimation` structure handed to track N (key types 0, 1, 2); materials inline or by name; textures with flags 0 through `World.Textures`, relative to the model file.
- [ ] Tests first, oracle values, for `teapot.x`, `car.x`, `biplane.x`, `CASTLE1.X`, `mariorun.x`, `mak_robotic.x`: the numbers listed above for `LoadMesh` and for `LoadAnimMesh` (child tree names and counts); missing file → null.
- [ ] Implement; commit.

### Task X3: `.3ds` loader
**Files:** Create `Loader3ds.cs`. Test: `Loader3dsTests.cs`. Port of `loader_3ds.cpp` (chunks, materials, keyframer tracks into `LoadedAnimation`). Oracle values for the makbot `.3DS` files and two others from the corpus. Review Focus 1.

### Task X4: `.b3d` loader
**Files:** Create `LoaderB3d.cs`. Test: `LoaderB3dTests.cs`. Port of `loader_b3d.cpp`: textures, brushes, node tree, meshes, bones with weights (into a neutral `LoadedSkin`: per vertex up to 4 bone indices and weights, as `skinmodel.cpp`/`loader_b3d.cpp` reduce them), keys, animation length and fps. No `.b3d` exists in the corpus: build three small files in tests with a test-only writer (static mesh with two brushes; a two-bone bending strip with keys; a hierarchy), and check against real Blitz3D loading the same generated files (the oracle run copies them).

### Task X5: MD2 data
**Files:** Create `Md2Data.cs`. Test: `Md2DataTests.cs`. Port of `md2rep.cpp` + `md2norms.cpp`: frames (decompressed positions, normals by table index), triangles, texture coordinates, the vertex set Blitz3D builds. Oracle: `MD2AnimLength`, and through a later task picture baselines. Review Focus 1.

---

## Track C: collisions and picking

### Task C1: sweep tests
**Files:** Create `Scene/Geom/BLine.cs`, `BPlane.cs`, `Scene/Collision/Collision.cs`; extend `MeshCollider.cs`. Test: `tests/Bolt.Tests/Scene/Collision/CollisionTests.cs`.
**Produces:** ports of `geom.h` `Line`, `Plane` and of `collision.cpp` (`Collision` with `time`, `normal`, `surface`, `index`; `update`, `sphereCollide`, `triangleCollide` with edge tests, `boxCollide`) and `MeshCollider::collide(line, radius, …)`; final `HitQuery`/`HitResult`.
- [ ] Tests first: hand cases with exact results (head-on sphere, grazing, triangle face, each edge, each vertex, box face/edge/corner, start inside), plus Review Focus 3 (zero-length line, radius 0, NaN).
- [ ] Implement; commit.

### Task C2: the collide loop
**Files:** Create `Scene/Collision/CollideLoop.cs`; modify `Entity.cs` (type, radius x/y, box, collision list), `World.cs` (rules). Test: `tests/Bolt.Tests/Scene/Collision/CollideLoopTests.cs`.
**Produces:** `Entity.CollisionType` (int 0..999 as Blitz3D checks), `SetRadius(x, y)`, `SetBox(x,y,z,w,h,d)`, `Reset()`, `Collisions` (`IReadOnlyList<CollisionInfo>`: position, normal, time, other entity, surface, triangle); `World.Collisions(sourceType, destType, method 1/2/3, response 1/2/3)`, `World.ClearCollisions()`; the real `World.Collider` (port of `World::collide`, including the 100-iteration limit, the y-scale of ellipsoids, the two-plane slide and response 3); `Entity.Collided(type)`.
- [ ] Tests first, expected values from real Blitz3D (scripted movements, then every `Collision…` value and the final `EntityX/Y/Z`): sphere→sphere, sphere→polygon (cube, sphere, a ramp), sphere→box, each response, sliding along a wall into a corner, a slope with response 3, a type colliding with itself, moving and scaled targets, parent-child order (a child colliding after its parent moved); Review Focus 2 and 3.
- [ ] Implement; commit.

### Task C3: picking
**Files:** Create `Scene/Collision/Picking.cs`; modify `Entity.cs` (pick mode, obscurer). Test: `PickingTests.cs`.
**Produces:** `Entity.PickMode` (0..3), `Entity.Obscurer`; `World.LinePick(origin, direction, radius)`, `CameraEntity.Pick(x, y)`, `Entity.Pick(range)`, `Entity.IsVisibleFrom(Entity)` → `PickResult?` (position, normal, time, entity, surface, triangle), ports of `World::traceRay`, `checkLOS` and the command bodies.
- [ ] Tests first, oracle values: each pick mode, misses, nearest of several, radius picks, `EntityVisible` with and without an obscurer between, picks through a scaled and rotated parent.
- [ ] Implement; commit.

---

## Track T: terrain

### Task T1: terrain data and collision
**Files:** Create `Scene/Terrain.cs`. Test: `tests/Bolt.Tests/Scene/TerrainTests.cs`.
**Produces:** `World.CreateTerrain(int size, Entity? parent)` (size a power of two as `bbCreateTerrain` checks), `World.LoadTerrain(path, parent)` (image → heights as `bbLoadTerrain`: which channel, scaling to size, flip), `Terrain : Entity` with `Size`, `GetHeight(x, z)`, `SetHeight(x, z, height, realtime)`, `TerrainX/Y/Z(worldX, worldY, worldZ)`, `Detail`, `Shading`; `HitTest` as `terrainrep.cpp` collide; draws nothing yet.
- [ ] Tests first, oracle values: heights after create, after `ModifyTerrain` (including 0.5 stored as a byte, values above 1 and below 0), reads at and beyond the edge (wrap), `TerrainY` between grid points on a scaled terrain, a loaded `heightmap_256.BMP` and the 8-bit `hmap_1024.bmp` at twenty points, collisions of a sphere dropped on a slope (through C2 if merged, otherwise through `HitTest` directly with hand values and an oracle test added at merge); Review Focus 1 (1x1 and 5000x3 images).
- [ ] Implement; commit.

### Task T2: terrain rendering
**Files:** Create `Scene/TerrainRender.cs`. Test: `tests/Bolt.SmokeTests/Scene/TerrainSmokeTests.cs` + baselines.
Chunks of 64x64 cells built lazily and rebuilt when their heights change; each cell split along the diagonal `terrainrep.cpp`'s collision tree uses; texture coordinates `(x, size - z)`; normals from heights when `Shading`, otherwise unlit as Blitz3D draws unshaded terrain (confirm in source); chunks whose box is outside the camera frustum are not submitted; entity brush and textures apply as for a model.
- [ ] Tests first: a 2x2-chunk terrain with one raised cell: the pixel above it shows the lit slope; a chunk behind the camera adds no draw call (`TrianglesRendered`); `SetHeight` changes the picture next frame and rebuilds only its chunk (an internal rebuild counter); baseline pictures (textured, shaded on and off).
- [ ] Implement; commit.

---

## Track S: sprites, planes, mirrors

### Task S1: sprites
**Files:** Create `Scene/Sprite.cs`. Test: `tests/Bolt.Tests/Scene/SpriteTests.cs`, smoke + baselines.
**Produces:** `World.CreateSprite(parent)`, `World.LoadSprite(path, TextureFlags flags = Color, parent)` (defaults as `bbCreateSprite`/`bbLoadSprite`: full bright; blend by texture flags: masked → replace, alpha → alpha, otherwise additive), `Sprite : Model` with `ViewMode` 1..4, `Rotation`, `ScaleX/ScaleY`, `HandleX/HandleY`; quad built at draw time as `sprite.cpp` (each view mode's matrix), winding swapped in reflected passes; tween covers rotation and scale; `Copy`.
- [ ] Tests first: the four corner positions in world space for each view mode with a turned camera (hand-derived from `sprite.cpp`), handle and rotation; defaults; smoke: additive sprite over a background adds colours; baselines for the four modes.
- [ ] Implement; commit.

### Task S2: planes
**Files:** Create `Scene/Plane.cs`. Test: `PlaneTests.cs`, smoke + baselines.
**Produces:** `World.CreatePlane(int divisions = 1, Entity? parent)` (divisions accepted 1..20 as `bbCreatePlane` checks, stored, no effect on drawing), `Plane : Model`: one quad covering the visible part of the plane up to the far range, built per camera in the plane's own space with texture coordinates local x and z; nothing when the eye is on or below it in plane space; `HitTest` as `planemodel.cpp` (infinite plane); `Copy`.
- [ ] Tests first: moving the entity slides the texture and scaling stretches it (pixel checks on a checker texture); one-sided (eye below → no draw; rotated 180 → visible from below); horizon stays put when the camera pitches; a sphere dropped onto the plane stops on it (with C2 at merge); baselines with fog.
- [ ] Implement; commit.

### Task S3: mirrors
**Files:** Create `Scene/Mirror.cs`; fill the pre-pass hook. Test: `MirrorTests.cs`, smoke + baselines.
**Produces:** `World.CreateMirror(parent)`, `Mirror : Entity`, `World.MirrorScale` (default 0.5, clamped 0.1..1); per camera and visible mirror a pre-pass: scene rendered with the reflected camera (`t * scale(1,-1,1) * -t * camera`) and flipped winding into a target of viewport size × scale, drawn into the viewport as the normal pass's background (after the camera's clear); several mirrors draw in entity order, later over earlier.
- [ ] Tests first: reflection matrix values for a mirror at y=0 and a tilted one; smoke: a red sphere above a mirror with a half-transparent floor shows a reflected red area below the horizon line, upside down and at half resolution (pixel block size); with `MirrorScale = 1` the reflection of a vertical edge is sharp; freeing the mirror between frames releases its target (Review Focus 2); baseline.
- [ ] Implement; commit.

---

## Track A: `Bolt.Audio`

### Task A1: device, sounds, channels, WAV, null backend
**Files:** Create `src/Bolt.Audio/` (project, in `Bolt.sln`), `tests/Bolt.Audio.Tests/`; `docs/third-party.md`.
**Produces (namespace `Bolt.Audio`):** `AudioDevice` (`static AudioDevice Default`, `IsAvailable`, `static void UseNullBackend()`, `Mute`), `Sound : IDisposable` (`static Sound? Load(string path, bool forceMono = false)`, `Loop`, `Pitch` Hz (0 = file's), `Volume`, `Pan`, `Channel Play()`), `Channel` (`Stop()`, `Pause()`, `Resume()`, `Pitch`, `Volume`, `Pan`, `IsPlaying`), an internal `IAudioBackend` with OpenAL and null implementations (the null one advances channels by a settable clock so `IsPlaying` can be tested), WAV reader (PCM 8/16, mono/stereo; format tag 0x55 handed to the MP3 decoder in A2; anything else → null).
- [ ] Tests first (null backend): a 0.5 s sound plays then stops by the clock; loop never stops; stop/pause/resume; volume/pitch/pan reach the backend with Blitz3D's ranges; 300 plays do not exhaust sources (finished channels are recycled; an OpenAL source limit is handled by stealing the oldest finished or quietest); a disposed sound's channels stop; Review Focus 1 and 5. One opt-in test (`BOLT_AUDIO_TESTS=1`) plays a real 100 ms tone through OpenAL.
- [ ] Add packages after the licence check; implement; commit.

### Task A2: MP3, OGG, streamed music
**Produces:** decoders behind `Sound.Load`; `Music.Play(string path, bool loop = false)` → `Channel?` streamed in the background (a small buffer queue refilled from a timer or thread owned by the device; stopped and joined at device disposal); unsupported kinds (`.mod`, `.xm`, `.s3m`, `.it`, `.mid`) → null with the kind reported through `Music.LastError`.
- [ ] Tests first: checked-in tiny MP3 and OGG files (generated, a 0.2 s tone; say how they were made) decode to the expected sample count and dominant frequency; streamed music on the null backend reports playing then finished; truncated files.

### Task A3: 3D sound
**Produces:** `Listener` (`Position`, `Velocity`, `Forward`, `Up`, `Rolloff`, `Doppler`, `DistanceScale`), `sound.Play3D(Vector3 position, Vector3 velocity)` → `Channel` with `SetPosition(position, velocity)`; mapping to OpenAL's inverse-distance-clamped model with reference distance `DistanceScale`-scaled as FMOD 3's defaults (state the formula in the XML docs: FMOD min distance 1 unit, rolloff factor as given, doppler factor as given).
- [ ] Tests first (null backend records what it is given): gain at distances 1, 2, 10 with rolloff 1 and 2 follows the stated formula; left/right placement gives the expected pan sign in a left-handed world with the listener turned; a mono requirement for 3D sounds.

---

## Track G: mesh layer and cube maps

### Task G1: skinning and morphing in the classic shader
**Files:** Modify `src/Bolt/Mesh/Mesh.cs`, `Vertex3D.cs` (optional streams), `ClassicShader.cs`, `Frame.cs`. Test: `tests/Bolt.SmokeTests/Mesh/SkinningSmokeTests.cs`, unit tests.
**Produces:** `Mesh.CreateSkinned(vertices, ReadOnlySpan<BoneWeights> weights, indices)` (`BoneWeights { byte B0..B3; float W0..W3 }`), `Mesh.CreateMorphed(vertices, ReadOnlySpan<MorphTarget> second, indices)` (`MorphTarget { Vector3 Position, Normal }`) and `UpdateMorph(...)` to swap frame pairs; `DrawMesh(..., ReadOnlySpan<Matrix4x4> bones = default, float morph = 0)`; at most 128 bones (`ArgumentException` naming the limit); ordinary meshes unchanged in cost and behaviour (existing baselines pass).
- [ ] Tests first against `ClassicReference` extended with skinning and morphing: a strip bent by two bones (lit colour and position of a vertex weighted 50/50), morph 0, 0.5, 1 between two frames, both lighting modes, flat shading and wireframe with skinning.
- [ ] Implement; commit.

### Task G2: cube-map textures (Draw layer)
**Produces:** `CubeTexture` (`Create(int size, bool mipmaps)`, `SetPixels(CubeFace face, ReadOnlySpan<Color>)`, `GenerateMipmaps`, usable in `Frame.Draw` texture lists for `samplerCube` uniforms), `RenderTarget.CreateCubeFace(CubeTexture, CubeFace, bool depth)`; seamless filtering enabled where the API has it (always on in ES 3.0); `CubeFace` order and orientation documented against Blitz3D's `SetCubeFace` 0..5 (left, forward, right, backward, up, down).
- [ ] Tests first (smoke): six differently coloured faces sampled along the six axes give the six colours; rendering into a face and sampling it; mip refresh.

### Task G3: cube layers in the mesh layer
**Produces:** `TextureLayer.Cube` (a `CubeTexture` instead of `Texture`) and `CubeMode { Reflection = 1, Normal = 2, Refraction = 3 }`; lookup per pixel from the world-space normal and view direction (reflection: `reflect(-view, normal)`; normal: the normal; refraction: as Blitz3D's mode 3 — read `gxscene.cpp`/`texture.cpp` for the texgen it sets and use its index of refraction if any); layer blends as for 2D layers.
- [ ] Tests first: a sphere with a six-colour cube in each mode: the pixel facing the camera shows the expected face colour for a camera on +z, -z and above; blend multiply with a lit base.

### Task G4: cube maps in the scene layer
**Produces:** `WorldTexture` created or loaded with `TextureFlags.CubeMap` is a cube map (a loaded image holds six faces side by side in one row, as `bbLoadTexture` with flag 128; a wrong layout → the load fails as Blitz3D does: probe), `WorldTexture.CubeFace` (as `SetCubeFace`) selecting the face that `GetPixels/SetPixels` address, `WorldTexture.CubeMode`; renderer maps to `TextureLayer.Cube`; `World.RenderCubeMap(WorldTexture cube, Vector3 position, Entity? hide = null)` renders six 90-degree views into the faces.
- [ ] Tests first: scene-level picture test of a reflective sphere between a red and a green wall after `RenderCubeMap` (red on one side, green on the other, the sphere itself hidden while rendering); face selection for pixel access; size reports.

---

## Track N: animation (after X and G1)

### Task N1: keys, sequences, the animator
**Files:** Create `Scene/Animation/AnimationKeys.cs`, `Animator.cs`. Test: `tests/Bolt.Tests/Scene/Animation/AnimatorTests.cs`.
**Produces:** ports of `animation.cpp` and `animator.cpp`: `Entity.SetAnimKey(frame, pos, rot, scale flags)`, `Entity.AddAnimSeq(length)` → sequence index, `Entity.ExtractAnimSeq(first, last, sequence)`, `Entity.LoadAnimSeq(path)`, `Entity.Animate(mode = 1, speed = 1, sequence = 0, transition = 0)`, `SetAnimTime(time, sequence)`, `AnimSeq`, `AnimLength`, `AnimTime`, `Animating`; driven from `BeginUpdate`; loaders' `LoadedAnimation` attached by `LoadAnimated` (posed at frame 0); `Copy` gives the copy an animator over the copied nodes (`getLastCopy` remapping); tween with `Capture`.
- [ ] Tests first, oracle values: the `createanim` shape (manual keys on a pivot, positions at several `UpdateWorld` steps for each mode, speeds 1, 0.5, -1, a transition of 10 frames); `mak_robotic.x` + `LoadAnimSeq mak_running.x`: `AnimLength`, child positions at frames 0, 10, 25; `.3ds` likewise; copy mid-transition; Review Focus 2 and 4.
- [ ] Implement; commit.

### Task N2: bones and MD2 models on screen
**Files:** Create `Scene/Animation/Bones.cs`, `Md2Model.cs`. Test: `tests/Bolt.SmokeTests/Scene/AnimationSmokeTests.cs` + baselines.
**Produces:** a `.b3d` skinned model draws through `Mesh.CreateSkinned` with bone matrices from the animated bone entities each frame (as `skinmodel.cpp`: bone world transform × inverse bind transform, relative to the model); `World.LoadMd2(path, parent)`, `Md2Model : Model` with `Animate(mode, speed, firstFrame, lastFrame, transition)`, `AnimTime`, `AnimLength`, `Animating` (as `md2model.cpp`), drawn through `Mesh.CreateMorphed` with the two frames around the current time; MD2 textures applied with `EntityTexture` as for any model; reads of vertices return the unanimated mesh.
- [ ] Tests first: the generated two-bone `.b3d` strip bends on screen (pixel at the tip moves between two poses); `dragon.md2`: `MD2AnimLength` and times against the oracle, baselines at frames 0, 10.5, 40; a copy animates independently.
- [ ] Implement; commit.

---

## Track B: Blitz commands

Shared rules as in Milestone 2 (the file `.superpowers/sdd/track-b-context.md` is rewritten by the controller for this milestone): thin commands, exact signatures from `blitz3d-commands.txt`, always-on checks with Blitz3D's texts, own command file and own test file per task, 3D number conformance tests in `tests/Bolt.Blitz.SmokeTests` compared with real Blitz3D under `BOLT_ORACLE=1`.

### Task B1: loading and animation commands
`LoadMesh`, `LoadAnimMesh`, `LoadAnimSeq`, `LoaderMatrix`, `LoadMD2`, `AnimateMD2`, `MD2AnimTime`, `MD2AnimLength`, `MD2Animating`, `SetAnimTime`, `Animate`, `SetAnimKey`, `AddAnimSeq`, `ExtractAnimSeq`, `AnimSeq`, `AnimTime`, `AnimLength`, `Animating`. Conformance: the X2/N1 value sets through commands; handle bookkeeping for loaded trees (`FindChild`, `GetChild`, `FreeEntity` of a loaded model); a missing file returns 0.

### Task B2: collision and pick commands
The 19 collision and 15 pick commands. Conformance: the C2/C3 value sets through commands; `CollisionEntity`/`PickedEntity` return the same handle the program holds; bad indices in `CollisionX(entity, index)` raise Blitz3D's text; Review Focus 2.

### Task B3: terrain, sprite, plane, mirror commands
`CreateTerrain`, `LoadTerrain`, `TerrainDetail` (stored; warn no effect), `TerrainShading`, `TerrainX/Y/Z`, `TerrainSize`, `TerrainHeight`, `ModifyTerrain`; `CreateSprite`, `LoadSprite`, `RotateSprite`, `ScaleSprite`, `HandleSprite`, `SpriteViewMode`; `CreatePlane`; `CreateMirror`. Conformance for terrain numbers; smoke pictures for the rest; `EntityClass` names for the new kinds.

### Task B4: sound commands
The 17 audio commands plus `CreateListener` and `EmitSound`; `BlitzRunOptions.Mute`, `bolt run --mute`; sound and channel handle kinds; `PlayMusic` of an unsupported kind returns 0 with `WarnOnce("PlayMusic", "PlayMusic cannot play <ext> files in Bolt")`; `PlayCDTrack` returns 0 with the no-effect warning; listener and emitter positions and velocities pushed at `RenderWorld` for visible entities; a channel from `EmitSound` survives its entity. Tests on the null backend: `ChannelPlaying` over `Delay`s against the oracle for a WAV of known length; Review Focus 5.

### Task B5: cube map commands
`SetCubeFace`, `SetCubeMode` and texture flag 128 become real (remove their warnings and the differences-document entries); `TextureBuffer` of a cube texture addresses the selected face; the six-`CopyRect` pattern from the manual's `SetCubeFace` example works (smoke test with that program, picture baseline).

### Task B6: the 14 programs, scenes, reports, documents
As Milestone 2's B6: `MakProgramsTests` extended to all 21 (unchanged files, scripted launcher, 60 frames, muted, a saved picture each, LOOKED at; failures reduced, fixed in the owning layer and regression-tested); new scene files with baselines (sprites per view mode, plane with fog, mirror, terrain, an animated `.x` at fixed frames, MD2, cube map); reports: command coverage (3D 231 of 234, audio 17 of 17), corpus compile, `docs/reports/m3.md` with frame times and draw calls for the 14 programs and stress scenes (2000 sprites, a 1024x1024 terrain, 50 animated models) and improvement ideas; `docs/blitz-differences.md` (collisions exactness and known variance, terrain detail, planes, mirrors, cube maps, sound formats and what is silent, BSP not implemented); README sections for the new scene features and `Bolt.Audio`; `docs/bolt-cli.md` (`--mute`); the roadmap in the overall design (first finish line reached).

### Task B7: side-by-side page and a listening list
The capture tool extended to the 14 programs and the new scenes (`docs/reports/m3-side-by-side/`); notes on visible differences, fixing none. A short `docs/reports/m3-listening.md`: commands for the owner to run `insectoids`, `castle` and a three-line 3D-sound test by ear, and what to listen for.
