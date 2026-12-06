# Quake 3 BSP levels: `LoadBSP`, `BSPLighting`, `BSPAmbientLight`

Date: 2026-12-06. Branch `claude/bsp-loader-aa0fcc`, cut from `main` at `8f5debc`. Things marked **(decided)** are
the owner's; **(my call)** are mine and open to correction. The reference for behaviour is Blitz3D's own loader,
`blitz3d/q3bsprep.cpp`, `q3bspmodel.cpp` and `bbruntime/bbblitz3d.cpp` (`bbLoadBSP`, `bbBSPLighting`,
`bbBSPAmbientLight`) in the corpus, with `gxruntime/gxscene.cpp` for what its two private render flags do.

## Intent

The three BSP commands are the last 3D model commands of Blitz3D that Bolt only declares. A program that calls
`LoadBSP` stops with `Command 'LoadBSP' is not implemented yet`. This work makes them real, with a custom reader (no
Assimp), so that a valid Blitz3D program that loads a Quake 3 level draws, lights, collides and picks as it does in
Blitz3D 1.98. **(decided)**

## Goals

1. `LoadBSP(file$[,gamma_adjust#][,parent])`, `BSPLighting bsp,use_lightmaps`, `BSPAmbientLight bsp,red#,green#,blue#`
   behave as in Blitz3D for valid programs.
2. A reader for IBSP version 46 that never crashes, hangs or allocates out of proportion to the file on malformed or
   truncated input.
3. The level entity behaves like Blitz3D's for parenting, positioning, drawing order, collisions, picking and copying.
4. Tests: reader tests on generated files, Blitz command tests, Bolt picture baselines, and side-by-side pictures
   against real Blitz3D through the oracle tool for a generated level (lightmaps on, lightmaps off, a gamma value, a
   curved patch).
5. The scene-layer entry point (`World.LoadBsp`) is public C# API with documentation; the Blitz commands stay thin.

## Non-goals

Quake 3 shader scripts, sky, fog volumes, billboards (flares), the entity list (spawn points, lights), sub-models
(doors, platforms), light volumes, other BSP versions (Quake 1/2, RTCW, Half-Life), reading levels out of `.pk3`
archives. Blitz3D ignores all of these too. The file's visibility data is not used for drawing (see Approaches).
Using a level as a physics body shape (the physics commands keep refusing it; a possible follow-up). A real
downloaded map **(my call: generated levels only for now; a download would be proposed to the owner first)**.

## Anti-goals

- A program that uses none of the three commands must not change: same pictures, same shader programs compiled. The
  shader gains abilities (below) that must cost nothing when unused.
- Imitating Blitz3D's memory accidents. Where real Blitz3D reads outside a buffer or crashes, Bolt returns 0 with a
  warning or behaves sensibly, and `docs/blitz-differences.md` says so.
- "Weird string constants" in code: lump numbers, face types, flag bits and file extensions get names.

## Constraints

The standing project rules apply (nothing under `Original/` touched; oracle programs open `Graphics3D w,h,0,2` at most
640x480, are small, end by themselves, make no sound and run only through the oracle tool; no downloads or new NuGet
packages without the owner's OK; nothing pushed or merged). The compiler is not touched: the commands are ordinary
`[BlitzCommand]` methods. GL stays within OpenGL 3.3 core / GL ES 3.0. Build with 0 warnings; the full test run green.

## Approaches

How the level is drawn was the one real choice.

- **A. Fixed surfaces (chosen by the owner, 2026-12-06).** At load, the faces Blitz3D would ever draw are sorted into
  one surface per (texture, lightmap) pair; the entity is culled as a whole against the view frustum by the box of
  its drawn vertices. The file's tree is walked once at load, only to find which faces Blitz3D keeps and in which
  order. Visibility data is read past, not used. Pictures match because potentially-visible-set data only hides what
  opaque walls hide anyway. Least code; a whole Quake 3 map is a small load for a current GPU.
- **B. Port the tree and visibility data.** Walk the tree every frame, test node boxes against the frustum, draw only
  faces of leaves visible from the camera's cluster. Closest to the original, but needs a per-frame index list and
  more code to test, for a gain only on very large maps. Not chosen; can be added later behind the same entity
  without changing behaviour.
- **C. Convert to an ordinary mesh entity.** Dropped: Blitz3D's level is not a mesh (`CountSurfaces` on it is an
  error in debug mode, entity colour and texture do not reach it, its lighting rules are its own), so this would make
  valid programs behave differently.

## What Blitz3D does (the behaviour to match)

### Reading the file

- Header: magic `IBSP`, version 46 (0x2e), 17 directory entries of (offset, length). A missing file, wrong magic or
  wrong version makes `LoadBSP` return 0. A lump with offset 0 or length 0 is absent.
- Lumps used: 1 textures (72 bytes: name[64], flags, contents), 2 planes (16), 3 nodes (36), 4 leaves (48),
  5 leaf faces (4), 10 vertices (44: position 3f, texture uv 2f, lightmap uv 2f, normal 3f, colour 4 bytes),
  11 mesh vertices (4), 13 faces (104), 14 lightmaps (128x128 RGB, 49152 bytes each), 16 visibility data. Lumps 8, 9
  (brushes) are read by Blitz3D's code but never used. Counts are lump length divided by record size, rounded down.
- Coordinates: every position, normal and box corner goes through `(x, y, z) -> (-y, z, x)`. No scaling. Triangle
  winding is kept as in the file.

### Which faces are kept

The tree is walked from node 0, front child (index 0) before back child, depth first; in each leaf its leaf faces in
order. A face is handled the first time a leaf mentions it; later mentions reuse it (Blitz3D adds the collision
triangles of a solid face it does not draw once per mention; no program can tell, so Bolt adds them once). For each
face:

- type 1 (polygon) and 3 (mesh): skipped if `n_meshverts` is 0 or not a multiple of 3. Type 2 (patch): kept.
  Any other type (4 billboard): skipped.
- if the face has a texture (index >= 0): skipped entirely unless the texture's `contents` has bit 1 (solid); not
  drawn, but still solid for collisions, if the texture's `flags` has any bit of 0x84 (sky 0x4, no-draw 0x80).
- a face with texture index < 0 is drawn untextured and is solid.
- faces that no leaf reachable from node 0 mentions are never drawn and never collide.
- a leaf with `cluster` < 0 is never drawn by Blitz3D, but its faces still collide. So: drawn faces are those kept
  faces mentioned by at least one leaf with cluster >= 0; collision faces are all kept faces. **(my reading of
  `render(Q3BSPLeaf*)` and `createLeaf`; the builder checks it against the source.)**

Drawn faces are grouped into surfaces by (texture index, lightmap index), in the order each pair is first met.

- Polygon and mesh faces: triangles are `meshvert[i] + face.vertex` for each mesh vertex; vertices are shared within
  one face only.
- Patch faces, drawing: the `patch_size[0] x patch_size[1]` control grid (rows of `patch_size[0]`) is refined once
  ("level 1"), giving a grid of `(w-1)*2+1` by `(h-1)*2+1` points: every pair of control spans (3 control points) is a
  quadratic bezier evaluated at t = 0, 1/4, 1/2, 3/4, 1, first along rows, then along columns. Every vertex field is
  interpolated by repeated averaging, exactly as `average()`/`subdivide()` do: positions, normals (not renormalised),
  both uv sets as floats; colour bytes as `(a+b+1)/2` in integers. The repeated-averaging order must be kept so colour
  rounding matches. Two triangles per grid cell: `(n, n+w, n+1)` and `(n+w+1, n+1, n+w)`.
- Patch faces, collisions: a coarser grid, the control grid itself with each middle control point replaced by the
  curve's midpoint ("level 0"), same two triangles per cell.
- Vertex colour: bytes 0, 1, 2 are red, green, blue; alpha is forced to 255.

### Textures and lightmaps

- For each texture record, the name (up to 64 bytes, zero-terminated) is tried with `.tga`, `.jpg`, `.png`, `.dds`
  in that order; the first that loads wins; none loading leaves the surface untextured. Each is looked up as Blitz3D
  looks up any model's texture while a model loads: first the level file's folder plus the name's last path part,
  then the name as written, relative to the current directory. Texture flags: colour only (flag 1): no mipmaps, no
  clamping. The texture uses the second uv set (the file's texture uv).
- Each lightmap becomes a 128x128 texture with flags colour + mipmap + clamp u + clamp v (1+8+16+32), layer blend
  **add**, first uv set (the file's lightmap uv). Each byte v becomes `trunc(pow(v/255, 1-gamma) * 255)`, with
  `gamma` the second parameter of `LoadBSP` (default 0: unchanged; 1 makes every lightmap white). Float arithmetic
  as in C (`pow` on float promoted to double, result truncated to a byte).

### Lighting

A level surface is never lit by directional lights or the scene's `AmbientLight`. Its lit colour is
`clamp(level ambient + sum of point and spot lights)` using the vertex normals, material colour white. The level
ambient is `BSPAmbientLight`'s colour (given 0 to 255, default black; each channel is truncated to a whole number
of 255ths, `int((v/255f)*255f)`, not rounded).

- Lightmaps on (the state after loading) and the surface has a lightmap (index >= 0):
  `clamp(lit + lightmap) * texture`. Layer 0 is the lightmap (add), layer 1 the texture (multiply).
- Lightmaps off (`BSPLighting bsp,False`), or the surface has no lightmap: `clamp(lit + vertex colour) * texture`.
  The vertex colour acts as glow (emissive), not as the surface colour. Layer 0 is the texture.
- A surface without a texture leaves that layer out.

Fog applies as to any entity. The surfaces are opaque (blend replace), single-sided, smooth-shaded.

### The entity

- The level is a model but not a mesh: mesh commands report `Entity is not a mesh`; `EntityClass$` is `BSP` (check
  how Bolt reports classes today and add it). Position, rotation, scale, parenting, `HideEntity`, `EntityOrder`,
  `EntityAutoFade` (skip when fully faded) and mirrors work as for any model.
- `EntityColor`, `EntityTexture`, `EntityFX`, `EntityBlend`, `EntityShininess` and `PaintEntity` are accepted and
  have no effect on how the level is drawn. `EntityAlpha` has one effect: at 0 the whole level is not drawn
  (`Model::beginRender` returns `alpha>0` and `World::render` drops the model); any value above 0 draws it fully
  opaque.
- Collisions and picking: the level takes part as a polygon target (`Collisions` method 2, `EntityPickMode` 2) with
  its collision triangles. Every hit reports surface 0 and triangle index 0 (`CollisionSurface`, `PickedSurface`,
  `CollisionTriangle`, `PickedTriangle`). Sphere and box methods work from the entity's radius and box as for any
  entity.
- `CopyEntity` gives a second entity that shares the level data, including the lightmap switch: `BSPLighting` on
  either changes both. `BSPAmbientLight` is stored in the shared data too (Blitz3D's `Rep`).
- `BSPLighting` and `BSPAmbientLight` on something else: `Entity does not exist`, `Entity is not a model`, then
  `Entity is not a BSP Model` (Blitz3D's text), following the pattern of `Md2Commands.M`.

## Where Bolt deliberately differs (goes into `docs/blitz-differences.md`)

| Case | Blitz3D | Bolt **(my calls)** |
|---|---|---|
| File is malformed after a good header (lump outside the file, index out of range, tree with a loop, patch size not odd or not matching its vertex count, and the like) | reads outside its buffers; crashes or draws garbage | `LoadBSP` returns 0 and warns once, naming the reason |
| No visibility lump | crashes at load | loads normally |
| No lightmap lump, or a face's lightmap index beyond the lightmaps present | crashes or reads garbage | that surface is treated as having no lightmap |
| No nodes lump (empty tree) | crashes | returns 0 with the warning |
| `gamma_adjust` above 1 (negative power of 0) | undefined byte from infinity | exponent is used as given; results are clamped to 0..255 |
| `EntityOrder` on a level (drawn without the depth buffer) | surfaces are drawn in the order a walk of the tree from the camera's position first reaches them, so with no depth test the picture changes as the camera moves | surfaces are drawn in their fixed load order; the level is still drawn in the ordered pass without the depth buffer |
| `BSPAmbientLight` outside 0..255 | channels overflow into each other | each channel clamped to 0..255 |
| Visibility | faces hidden by the file's visibility data are not drawn | all drawable faces are drawn; the picture is the same because the data only hides what walls hide |
| `CopyInstance` on a level | (not a Blitz3D command) | an ordinary copy with a warning, as for MD2 |

File size is capped by `ModelLoader.ReadFile` (512 MB) as for the other loaders; every allocation is bounded by
counts that were checked against lump lengths, so a small hostile file cannot ask for a large buffer. The tree walk
uses an explicit stack and marks visited nodes (a node met twice is a malformed file).

## Design in Bolt

### Reader: `src/Bolt/Scene/Loading/BspFile.cs` (new) **(my call on names throughout)**

A pure function from bytes to data, no GL and no world: `BspData? BspFile.Parse(ReadOnlySpan<byte>, float gamma, out
string? problem)` and `BspData? BspFile.Load(string path, float gamma)` through `ModelLoader.ReadFile`. `null` with
`problem == null` means "not a BSP" (missing, magic, version: silent 0, as Blitz3D); `null` with a problem text means
malformed (the warning). `BspData` holds, already in Bolt coordinates:

- `Textures`: the names, in file order.
- `Lightmaps`: 128x128 RGBA pixels, gamma applied.
- `Surfaces`: per (texture, lightmap) pair, vertices (position, normal, colour, lightmap uv, texture uv) and
  triangle indices, in Blitz3D's order.
- `CollisionVertices` and `CollisionTriangles`.
- `Box`: around the drawn vertices (for culling); and around the collision vertices if the entity's box needs it.

How the reader reports a problem to the Blitz layer follows what the other loaders do (`ModelLoader.UnexpectedFailure`
or a dedicated channel): the builder picks the one that gives the warning text
`LoadBSP could not load "<file>": <reason>` once per command, without throwing.

### Shader and material: three abilities

`Material` gains, and `ClassicShader` honours:

1. an optional ambient colour of its own, used instead of the scene's;
2. "no directional lights": directional lights contribute nothing to this material;
3. "vertex colour as glow": the vertex colour is added to the lit colour (before the texture layers) instead of
   replacing the material colour.

These are engine-level (`MaterialEffects` bits or `Material` fields: builder's choice, following how `ShaderFeatures`
keeps unused paths out of compiled programs). They are not exposed as Blitz FX values; only the level entity uses
them. Layer 0 with blend add already gives `lit + texel` clamped, and layers already choose uv set 0 or 1.

### Entity: `src/Bolt/Scene/BspModel.cs` (new), `World.Bsp.cs` (new)

`public sealed class BspModel : Model, IDrawSource`, modelled on `Md2Model`: `IsMeshModel => false`; a shared,
reference-counted `BspLevel` (GPU meshes per surface, textures, lightmap textures, the collider, `UseLightmaps`,
`Ambient`); `Clone` shares it; `OnFreed`/`ReleaseGraphics` release it when the last entity goes.
`CollectDrawItems`: auto fade, one `InView` test with the drawn box, then one item per surface with a brush built
from the level's own state only (the entity's brush is not combined in). `HitTest`: a private `MeshCollider` over the
collision triangles (or `HitResult.TriangleCollide` with a tree: builder's choice), then surface and index forced to
0. `public BspModel? World.LoadBsp(string path, float gammaAdjust = 0, Entity? parent = null)`; textures are found
with the same search the B3D loader uses for a model's textures.

### Commands: `src/Bolt.Blitz/Runtime/Commands/BspCommands.cs` (new)

```
[BlitzCommand] public static int LoadBSP(BlitzRuntime runtime, string file, float gamma_adj = 0, int parent = 0)
[BlitzCommand] public static void BSPLighting(BlitzRuntime runtime, int bsp, int use_lightmaps)
[BlitzCommand] public static void BSPAmbientLight(BlitzRuntime runtime, int bsp, float red, float green, float blue)
```

`LoadBSP` checks the parent first, then goes through `LoadingCommands.Guarded` like `LoadMD2`. Signatures already
exist in `blitz3d-commands.txt`.

### Tests

- `tests/Bolt.Tests/Scene/Loading/BspWriter.cs`: a fixture builder (textures, vertices, faces of each type, a
  one-node tree with leaves, lightmaps, visibility lump) producing valid files that real Blitz3D can load, plus knobs
  to break each field. `BspFileTests`: face selection rules, grouping order, coordinates, patch refinement numbers
  (positions and colour rounding against hand-worked values), gamma table values, and a hostile-file suite (every
  truncation length of a small file; each index out of range; looped tree; huge counts) asserting null, no exception,
  bounded time.
- Scene tests: draw items, shared state across copies, release of GPU objects, collisions and picks reporting
  surface 0 / triangle 0, entity colour/alpha/texture having no effect.
- Shader tests for the three abilities, and a check that programs for materials not using them are unchanged.
- Blitz smoke tests (`World3DBspTests`): printed-text recordings checked against real Blitz3D with `BOLT_ORACLE=1`
  (handle 0 for missing/bad files, entity class, collision and pick numbers, error texts), using the generated level
  written to a temporary folder with small generated textures.
- Pictures: Bolt baselines for the generated level in four states (lightmaps on; off; gamma 0.5; patch close-up), and
  the same four programs run through real Blitz3D with the oracle tool, both sets committed side by side under
  `docs/reports/bsp-side-by-side/` with the measured differences in the report. The first task of the plan proves
  early that real Blitz3D loads a generated file at all; if it does not within the 10-minute rule, that is reported
  to the owner before going on. Oracle picture programs must not draw a mesh with `EntityFX 2` (vertex colours)
  next to a level with lightmaps off: Blitz3D's glow flag leaves vertex colouring switched off for the next mesh, an
  accident of its render-state cache that Bolt does not imitate.

### Documents

`docs/blitz-differences.md`: BSP leaves "Not implemented"; a section on BSP levels (what is ignored as in Blitz3D,
and the table above). `docs/reports/command-coverage.md` regenerated with `BOLT_WRITE_CORPUS_REPORT=1`, keeping its
hand-written note. `CliTests` expectation of `missing: LoadBSP` updated. `docs/testing.md` if a new environment
switch or folder appears. A short report `docs/reports/bsp.md`.

## Left to the builder

Names of private types, how the three shader abilities are represented, the collider's structure, the picture
programs' camera positions, and anything the code shows to be different from this document (follow the code and
Blitz3D's source, and note it in the report). Anything that would change how a valid Blitz program behaves beyond
what is written here goes back to the owner first.
