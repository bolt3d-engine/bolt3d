# Quake 3 BSP levels: report

Design: [`../superpowers/specs/2026-12-06-bsp-levels-design.md`](../superpowers/specs/2026-12-06-bsp-levels-design.md).
Plan: [`../superpowers/plans/2026-12-06-bsp-levels.md`](../superpowers/plans/2026-12-06-bsp-levels.md). Branch
`claude/bsp-loader-aa0fcc`, 2026-12-06. What a program sees is described in
[`../blitz-differences.md`](../blitz-differences.md#quake-3-bsp-levels).

## What was built

- **The reader** (`src/Bolt/Scene/Loading/BspFile.cs`, `BspPatch.cs`, `BspData.cs`): bytes to data, no graphics.
  The tree walk of `q3bsprep.cpp` (front child first, explicit stack, each node once), Blitz3D's face rules (types,
  solid and sky/no-draw bits, cluster -1 leaves collide but are not drawn), surfaces grouped by (texture, lightmap)
  in first-met order, patches refined as `average()`/`subdivide()` do (drawn at level 1, colliding at level 0, colour
  rounding kept), lightmaps through the gamma table, coordinates `(x, y, z) -> (-y, z, x)`. Every malformed file is
  refused with a named reason before any geometry is built; nothing it reads can throw, hang or allocate out of
  proportion to the file.
- **Three material abilities** (`Material.Ambient`, `MaterialEffects.NoDirectionalLights`, `VertexGlow`, shader
  feature bit 256): a level's own ambient, no directional lights, vertex colour as glow. Programs that use none of
  them compile the same shaders as before (the pinned shader tests are unchanged).
- **The entity** `BspModel` (`src/Bolt/Scene/BspModel.cs`, `World.Bsp.cs`): one draw item per surface, the level's
  own brush (entity settings ignored, as in Blitz3D), state shared by copies, GPU objects released with the last
  copy; collisions and picks through Blitz3D's mesh collider over the collision triangles (`MeshCollider` gained a
  constructor from vertices and triangles).
- **The commands** `LoadBSP`, `BSPLighting`, `BSPAmbientLight` (`src/Bolt.Blitz/Runtime/Commands/BspCommands.cs`)
  and `EntityClass$` "BSP". All 234 of Blitz3D's 3D commands are now implemented
  ([`command-coverage.md`](command-coverage.md)).
- **Tests**: the fixture writer `BspWriter` (Room, Gallery, knobs to break every field), the reader's rules and a
  hostile-file suite (every truncation, every header byte corrupted, every index out of range, loops, huge counts,
  non-finite numbers, the geometry budget), scene and GPU tests of the entity, collisions and picks, the Blitz
  programs recorded from real Blitz3D (`tests/Bolt.Blitz.SmokeTests/World3DBsp/*.txt`), and four picture baselines.

Commits: `27ca27a` writer and flat faces, `c6126e8` patches, lightmaps and gamma, `19a6a17`, `f35eb6c`, `9d310ef`
hostile files, `9dfec6b` material abilities, `6b64b95` the entity, `55372fb` collisions and picking, `913bf30` the
commands, `0411a54` the tighter geometry budget, then the pictures, documents and this report.

## Pictures against real Blitz3D

The four programs are `tests/Bolt.Blitz.SmokeTests/Scenes/bsp-*.bb`, 640x480, on the generated level
`BspWriter.Gallery()`: the room of the tests (brick-like walls, checkerboard floor and ceiling, 64x64 textures made
in code) with a second lightmap (a gradient with four coloured squares, on the front wall and the arch) and an arch
(a 3x3 patch). Real Blitz3D 1.98 drew them through the oracle
(`dotnet run --project tools/BlitzOracle -- --files <folder> --picture <out.bmp> <program.bb>`, the folder holding
`gallery.bsp`, `wall.png` and `floor.png` as the test writes them); the BMPs were converted to PNG losslessly. Bolt's
pictures are its per-vertex baselines.

Compared with `PictureBaseline`'s measure (a pixel differs when a channel differs by more than 4):

| Program | Blitz3D | Bolt | Pixels beyond 4 | beyond 16 | beyond 32 | Mean brightness, Blitz3D / Bolt |
|---|---|---|---:|---:|---:|---|
| `bsp-lightmaps-on` | [png](bsp-side-by-side/bsp-lightmaps-on-blitz3d.png) | [png](bsp-side-by-side/bsp-lightmaps-on-bolt.png) | 15.99% | 3.48% | 1.49% | 57.7 / 57.7 |
| `bsp-lightmaps-off` | [png](bsp-side-by-side/bsp-lightmaps-off-blitz3d.png) | [png](bsp-side-by-side/bsp-lightmaps-off-bolt.png) | 15.38% | 4.68% | 1.74% | 76.6 / 76.6 |
| `bsp-gamma` | [png](bsp-side-by-side/bsp-gamma-blitz3d.png) | [png](bsp-side-by-side/bsp-gamma-bolt.png) | 18.21% | 3.98% | 1.79% | 83.2 / 83.2 |
| `bsp-patch` | [png](bsp-side-by-side/bsp-patch-blitz3d.png) | [png](bsp-side-by-side/bsp-patch-bolt.png) | 17.30% | 5.01% | 2.11% | 121.9 / 121.9 |

The mean difference of the largest channel is 2.7 to 3.2 per pixel. Every pixel beyond the tolerance lies on an edge:
brick mortar, checker squares, the borders of the lightmap squares, polygon edges, and the thin stripes of the arch
seen almost edge-on (enlarged eight times, the edges sit within one pixel of each other; Bolt's pictures sit half a
pixel up-left of Blitz3D's, as for every 3D picture, and the two filter minified textures differently). Lighting
level, lightmap placement, the arch's shape and the set of faces drawn are the same: the mean brightness agrees to
0.1 in all four. Per pixel (`PixelLighting`), the first three pictures are identical to per vertex (no dynamic light
reaches them); `bsp-patch` is brighter where its point light falls (mean 133.2), as per-pixel lighting is meant to
be, and Blitz3D has no such mode.

## A real level

The owner approved one real level (2026-12-06): OpenArena's `oa_dm1` ("Place of Two Deaths (converted from q1
sources)"), GPL-2+, copyright 2005-2012 OpenArena Team and others. Downloaded from Debian's source packages, version
0.8.5split-14: `oa_dm1.bsp` (1,404,976 bytes, `openarena-maps`, `pak1-maps/maps/`) and the 25 texture pictures its
faces name (23 `.jpg`, 2 `.tga`, 2,440,560 bytes; `openarena-textures` `pak4-textures/textures/...`, and `torch.jpg`
from `openarena-data` `pak0/models/mapobjects/torch/`). They are in `samples/blitz/level/`, unchanged and flattened,
with [`CREDITS.md`](../../samples/blitz/level/CREDITS.md) (every file's source address) and the GPL's text
(`COPYING`); 3.85 MB in all. The sample [`level.bb`](../../samples/blitz/level.bb) glides through it.

**What the reader made of it** (`tests/Bolt.Tests/Scene/BspRealLevelTests.cs`): loaded with no problem text; 44
texture names, 14 lightmaps, 97 surfaces, 7,376 triangles, 7,376 collision triangles (every drawn face is solid and
every solid face is drawn), 8,000 collision vertices; a pick straight down from each of the seven spawn points hits a
floor facing up exactly 24 units below (the player box's foot). 24 of the 27 textures drawn faces use are found
beside the level; the three without a picture (`mkc_evil_e3window`, `portal`, `flame1side`) are shader-only and draw
untextured. Neither safety limit comes near: the leaves name the leaf face lump's 4,103 entries exactly once
(limit 8 times), and the kept faces describe 22,128 geometry units, 0.016 per file byte (limit 1).

**How a q3map-compiled file differs from the generated fixtures:**

- **Lightmap index -3.** Faces lit by vertex (the torches, flames, lava, beams, the portal) carry lightmap index -3,
  not -1. The reader already turns every index outside the lightmaps into -1 (departure 2 below), so these surfaces
  glow with their vertex colours with lightmaps on, as in Blitz3D, which tests `lm_index>=0`.
- **Baked models.** The ten mesh faces are the `misc_model` torches q3map pasted into the world: 3,100 of the 7,376
  triangles (42%), in one surface without a lightmap.
- **Most leaves are empty.** 692 of the 1,123 leaves have cluster -1 (solid space); none of their faces matter.
- **Many textures are never drawn.** 44 names, 27 used by drawn faces: tool textures (`common/caulk`, `clip`,
  `nodraw`, `trigger`, `donotenter`, `nodrop`) are not in the drawn faces at all, `textures/NULL` and `noshader` are
  listed but unused. Only the drawn ones are looked for, as `BspModel` already does.
- **What Blitz3D's rules leave out of a real level** (Bolt the same): the lava (`liquids/lavahell`, contents without
  the solid bit) and the light beams (`sfx/beam`, `beam_dusty2`) are skipped entirely, so the lava pit is an empty
  hole; the six doors and buttons are sub-models, never drawn or collided with (so `atech3_a.jpg`, used only by a
  door, is shipped but never loaded); the ten flame-flare billboards are skipped; the flames (`sfx/flame2`,
  `flame1side`) are drawn as plain solid quads that collide, as Quake 3 shader flags are not read. There is no sky
  and no patch in this level.
- The level is dark as compiled (Quake 3 doubles lightmaps with its overbright bits); the sample loads it with
  `LoadBSP`'s gamma 0.5, which Blitz3D offers for this.

**Pictures against real Blitz3D.** Three programs, `tests/Bolt.Blitz.SmokeTests/Scenes/bsp-oa_dm1-*.bb`, 640x480,
run in `samples/blitz/level` (Bolt: the test `World3DSceneTests.The_real_level_scene_looks_as_recorded`; Blitz3D:
`BlitzOracle --files samples/blitz/level --picture ...`). 1: from the second spawn point (the hall with the pillars),
gamma 0.5, lightmaps on; 2: from the first spawn point (the low corridor), gamma 0, lightmaps on, `BSPAmbientLight
40,30,20`; 3: as 1 with `BSPLighting level,False`. Same measure as above:

| Program | Blitz3D | Bolt | Pixels beyond 4 | beyond 16 | beyond 32 | Mean brightness, Blitz3D / Bolt |
|---|---|---|---:|---:|---:|---|
| `bsp-oa_dm1-1` | [png](bsp-side-by-side/oa_dm1-1-blitz3d.png) | [png](bsp-side-by-side/oa_dm1-1-bolt.png) | 8.06% | 0.46% | 0.01% | 13.7 / 14.3 |
| `bsp-oa_dm1-2` | [png](bsp-side-by-side/oa_dm1-2-blitz3d.png) | [png](bsp-side-by-side/oa_dm1-2-bolt.png) | 7.29% | 0.40% | 0.07% | 9.8 / 10.3 |
| `bsp-oa_dm1-3` | [png](bsp-side-by-side/oa_dm1-3-blitz3d.png) | [png](bsp-side-by-side/oa_dm1-3-bolt.png) | 2.97% | 0.19% | 0.02% | 6.7 / 7.0 |

(Mean brightness: the mean of all channels of all pixels; the mean difference of the largest channel is 1.1 to 2.0.)
Geometry, lightmap placement, texture assignment and the faces drawn are the same: the pictures differ by a few
levels per pixel, and almost nothing reaches 32. Bolt is brighter by about 4 to 5% of these dark pictures, with lightmaps
off as well as on, so not from the lightmaps. The cause is the JPEG decoder, not the level: the same `.jpg` files read
pixel by pixel (`LoadImage`, `ReadPixelFast`) give a mean of 17.8 in Blitz3D and 18.6 in Bolt (`dark_block.jpg`),
43.5 and 44.3 (`largerblock3b3dim.jpg`), 31.3 and 32.1 (`proto_brik.jpg`), 33.0 and 33.8 (`wood2.jpg`); single
pixels differ by 1 to 3. This is now a line in `blitz-differences.md` (Images and pixels). Per pixel the three
pictures are the same as per vertex (no dynamic light).

## Measured on real Blitz3D 1.98

- **Gamma table** (`LoadBSP` second parameter), lightmap byte to drawn value: at 0.5, 0 -> 0, 1 -> 15, 64 -> 127,
  128 -> 180, 200 -> 225, 255 -> 255; at 1, every byte (0 included) -> 255; at 0, unchanged. This is
  `trunc(255 * (v/255)^(1-gamma))`; Bolt prints the same.
- **Ambient truncation**: `BSPAmbientLight 127.6,0.9,255` draws 127,0,255 (each channel cut down to whole 255ths).
- **Ambient out of range**: `300,-5,127.6` draws 255,251,127 (the packed colour spills between channels); Bolt
  clamps and draws 255,0,127 (a deliberate difference).
- **Texture preference order**: with `wall.tga` (green), `wall.jpg` (blue) and `wall.png` (red) beside the level,
  the wall is green; without the `.tga`, blue; with the `.png` alone, red. So `.tga`, then `.jpg`, then `.png`, as
  `q3bsprep.cpp` reads; Bolt draws the same three colours.
- **Lights**: a directional light and `AmbientLight 255,255,255` leave a black level black; the vertex colour with
  lightmaps off is a glow (10,100,200 plus ambient 20 gives 30,120,220); an ambient set while lightmaps are off
  stays when they are switched on; `EntityColor`, `EntityFX 1` and `EntityAlpha 0.5` change nothing, `EntityAlpha 0`
  hides the level; a copy shares the lightmap switch and the ambient.
- **Loading, collisions, picks**: a missing file, a text file and version 47 give 0; `EntityClass$` is `BSP`; a
  sphere stops at the wall and a pick hits the floor with surface 0 and triangle 0. All recorded in
  `tests/Bolt.Blitz.SmokeTests/World3DBsp/`.

## Where the code departs from the plan or the design

1. **Collision vertices are compacted**: only those the collision triangles use, in order of first use (Blitz3D
   keeps every file vertex). The triangles, and so every hit, are the same.
2. **Negative texture indices become -1, and lightmap indices outside the lightmaps become -1**, before surfaces are
   grouped. Both cases are untextured or unlit, so the picture is the same.
3. **Surface order counts drawn faces only** (Blitz3D makes a surface at a face's first mention even if it is never
   drawn). Only surfaces Blitz3D never draws are affected.
4. **Only the lumps the reader uses are checked** against the file length; a bad entry for planes, brushes or the
   visibility data does not refuse the file.
5. **Negative counts are refused** with the range texts rather than skipped as Blitz3D's loops would.
6. **More refusals than the design names**, each with its own text: non-finite vertex data, a patch whose refinement
   leaves the float range, leaves naming the leaf face lump more than 8 times over, and a geometry budget of one unit
   per file byte (first 16, lowered to 1 in the final wave: a real level needs about 0.25, and 16 let a 1 MB file
   build about 1 GB).
7. **Directional lights under `NoDirectionalLights`** are sent as point lights of colour 0 and range 0 (no diffuse
   and no specular; the shader text is unchanged). The design said "colour zero", which would have left specular.
8. **Level textures go through `TextureFilter`** (colour + mipmap by default), not "colour only", because Blitz3D's
   `Texture(name,1)` runs its filters too; a power-of-two option was added for compatibility mode, as `LoadMesh` has.
9. **A level surface with a single alpha texture is blended in Bolt's transparent queue**; Blitz3D draws it in place
   in tree order. A masked layer 0 is alpha-tested, as in Blitz3D.
10. **`BSPLighting pivot,1`** gives `Entity is not a model` (the plan said `Entity is not a BSP Model`): Blitz3D's
    `debugBSP` checks the model first, as the plan's own order says.
11. **`BSPAmbientLight` out of range is clamped** per channel (approved design row), where Blitz3D spills channels;
    this case is a Bolt-only test.
12. **Picture scenes at 640x480** sit in `Scenes/` with the Milestone 2 scenes, so `tools/SideBySide` skips names
    starting with `bsp-` for Milestone 2's page, and their side-by-side pictures were made with the oracle tool
    directly rather than as a page.

Tests that used `LoadBSP` as the example of a missing command (the CLI, IDE and scope tests, `README.md`,
`docs/bolt-cli.md`, `docs/blitz-differences.md`) now use the movie commands (`OpenMovie`, `DrawMovie`). The sibling
movies branch may implement those; that branch then needs another example (a merge-time edit).

## Not covered

- **One real map only.** Besides the levels `BspWriter` generates, one real level has been loaded and pictured,
  OpenArena's `oa_dm1` ([A real level](#a-real-level)). It has no patches (curved surfaces), no sky and no `.dds`
  textures, so those are still checked on generated levels only.
- **Visibility data and the per-frame tree walk** are not used: all drawable faces are drawn, culled by the level's
  box only. The picture is the same; a very large map draws more than Blitz3D would.
- **`EntityOrder` on a level** draws surfaces in load order, not Blitz3D's camera-dependent walk order.
- **Levels as physics body shapes** (the physics commands) are not supported.
- **`.dds` textures** are tried as in Blitz3D, but Bolt's texture loader cannot decode DDS today, so a level shipped
  with only `.dds` textures draws untextured (Blitz3D 1.98 loads them).
- Shader scripts, sky, fog volumes, billboards, sub-models, entity lists, other BSP versions and `.pk3` archives are
  ignored, as in Blitz3D (the first six; sky faces still collide) or out of scope (the last two).

## Open points for the owner

1. A real map with patches, if curved surfaces should be seen on a real level too (`oa_dm1` has none).
2. The out-of-range `BSPAmbientLight` difference: kept as clamping per the design; imitating Blitz3D's spill is one
   function if wanted.
3. The `OpenMovie`/`DrawMovie` example in tests and documents, if the movies branch lands first.
