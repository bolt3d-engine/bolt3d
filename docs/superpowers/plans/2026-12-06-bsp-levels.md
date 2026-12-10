# Quake 3 BSP Levels Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement Blitz3D's `LoadBSP`, `BSPLighting` and `BSPAmbientLight` with a custom Quake 3 BSP reader, matching real Blitz3D 1.98 for valid programs.

**Architecture:** A pure reader (`BspFile`) turns the file's bytes into fixed surfaces (one per texture and lightmap pair) and collision triangles, already in Bolt coordinates. A new entity kind (`BspModel`, modelled on `Md2Model`) draws those surfaces with the level's own lighting rules through three small additions to the material/shader, and answers polygon collisions and picks from its own collider. Thin Blitz commands sit on top.

**Tech Stack:** C# / .NET 10, Silk.NET OpenGL 3.3 core (within GL ES 3.0), xUnit; real Blitz3D 1.98 through `tools/BlitzOracle` for recordings and pictures.

**Spec:** `docs/superpowers/specs/2026-12-06-bsp-levels-design.md` (the authority; read it first). Behaviour reference: `%LOCALAPPDATA%/Bolt/corpus/6beb288cb5962393684a59a4a44ac11524894939/blitz3d/q3bsprep.cpp`, `q3bspmodel.cpp`, `gxruntime/gxscene.cpp`, `bbruntime/bbblitz3d.cpp` (read only).

## Global Constraints

- Never modify, move, run inside, or commit anything under `Original/`, `My Code/`, `External/`, `.superpowers/`. Never run programs inside the corpus. Push nothing; do not merge into `main`.
- Real Blitz3D runs only through the oracle tool (`dotnet run --project tools/BlitzOracle -- [--files <folder>] [--picture <out.bmp>] program.bb`, or `Blitz3DOracle.Run`/`RunPicture` from tests with `BOLT_ORACLE=1`). Oracle programs open the display as a literal `Graphics3D w,h,0,2` at most 640x480, are small, end by themselves, make no sound. Never `blitzcc -d`.
- Never kill, signal or count processes by name. Tests make no sound, do not move the real mouse pointer.
- No downloads, no new NuGet packages. Nothing fetched from the web.
- The compiler (`System.Linq.Expressions` trees) is not touched; commands are ordinary `[BlitzCommand]` methods.
- No "weird string constants": lump numbers, face types, flag bits, sizes and file extensions are named constants or enums.
- A program that uses none of the three commands must not change: the pinned shader hash tests (`tests/Bolt.Tests/Mesh/ShaderFeaturesTests.cs` and the others that pin program text) pass unchanged, with no edits to their expected values for existing feature sets.
- Every runtime error is a `BlitzRuntimeException` with the text given in this plan. A file that cannot be loaded is never an exception: `LoadBSP` returns 0.
- Build with 0 warnings: `dotnet build`. Tests: `dotnet test --no-build --blame-hang --blame-hang-timeout 10m`.
- Commit after each task on branch `claude/bsp-loader-aa0fcc`; commit messages end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`.
- An investigation that finds nothing in 10 minutes is written down (in the task's report) and dropped.
- Where the code or Blitz3D's source disagrees with this plan, follow the code and the source and say so in the task report.

## Review Focus

1. **Texture names with folders, level in another folder than the program.** `textures/base/wall` in a level at `maps/level.bsp` must find `maps/wall.png` first, then `textures/base/wall.png` relative to the current directory; nothing found leaves the surface untextured, no error. (Task 5)
2. **A scaled, rotated, parented level.** Quake units are large, so `ScaleEntity bsp,0.05,0.05,0.05` is the first thing a program does: collisions and picks must give world-space points and normals for a scaled, rotated level under a moved parent. (Task 6)
3. **Copies and lifetime.** `CopyEntity` then `FreeEntity` of the original: the copy still draws and collides; freeing both, `ClearWorld`, `Graphics3D` again and `EndGraphics` release every GPU object exactly once. (Task 5)
4. **Lights that must not reach the level.** A directional light and `AmbientLight 255,255,255` leave a level with black `BSPAmbientLight` and black lightmap black; a point light does light it. (Tasks 4, 5)
5. **A level with nothing to draw.** All faces skipped (non-solid textures), or zero faces: `LoadBSP` returns a valid entity, `RenderWorld`, collisions and picks run without error and hit nothing. (Tasks 1, 5, 6)

## File Structure

| File | Responsibility |
|---|---|
| `src/Bolt/Scene/Loading/BspFile.cs` (new) | Bytes to `BspData`: header, lumps, tree walk, face selection, polygon/mesh faces, coordinates, validation |
| `src/Bolt/Scene/Loading/BspPatch.cs` (new) | Patch refinement (drawing level 1, collision level 0) |
| `src/Bolt/Scene/Loading/BspData.cs` (new) | The reader's result types |
| `src/Bolt/Mesh/Material.cs`, `ClassicShader*.cs`, `ShaderFeatures.cs` (modify) | Own ambient, no directional lights, vertex glow |
| `src/Bolt/Scene/Brush.cs` (`CombinedBrush`), `WorldRenderer.cs` (`PrepareMaterial`, `KnownEffects`) (modify) | Carry the three abilities from a draw source to the material |
| `src/Bolt/Scene/BspModel.cs` (new) | The entity and its shared `BspLevel` (meshes, textures, collider, lighting state) |
| `src/Bolt/Scene/World.Bsp.cs` (new) | `World.LoadBsp` |
| `src/Bolt.Blitz/Runtime/Commands/BspCommands.cs` (new) | The three commands |
| `src/Bolt.Blitz/Runtime/Commands/EntityCommands.cs` (modify) | `EntityClass$` gives `BSP` |
| `tests/Bolt.Tests/Scene/Loading/BspWriter.cs` (new) | Fixture builder |
| `tests/Bolt.Tests/Scene/Loading/BspFileTests.cs`, `BspPatchTests.cs`, `BspHostileTests.cs` (new) | Reader tests |
| `tests/Bolt.Tests/Scene/BspModelTests.cs` (new), shader tests beside the existing ones | Entity and material tests |
| `tests/Bolt.Blitz.SmokeTests/World3DBspTests.cs` (new) | Command recordings, checked against real Blitz3D with `BOLT_ORACLE=1` |
| `tests/Bolt.Blitz.SmokeTests/Scenes/` (new scenes and baselines) | Bolt picture baselines |
| `docs/reports/bsp-side-by-side/`, `docs/reports/bsp.md` (new) | Pictures from both, the report |

Shared with other sessions' branches (keep edits small and append-only): `docs/blitz-differences.md`, `docs/reports/command-coverage.md`, `tests/Bolt.Blitz.SmokeTests/CliTests.cs`, `src/Bolt.Blitz/Runtime/Commands/EntityCommands.cs`, `docs/testing.md`.

---

### Task 1: Fixture writer and the reader for flat faces

**Files:**
- Create: `src/Bolt/Scene/Loading/BspData.cs`, `src/Bolt/Scene/Loading/BspFile.cs`
- Create: `tests/Bolt.Tests/Scene/Loading/BspWriter.cs`, `tests/Bolt.Tests/Scene/Loading/BspFileTests.cs`

**Interfaces:**
- Consumes: `ModelLoader.ReadFile(string path, long maxBytes = MaxFileBytes)` (`byte[]?`), the scene layer's `BVector`/`BBox` types (see `src/Bolt/Scene/Geom`).
- Produces (all `internal`, namespace `Bolt.Scene.Loading`):

```csharp
internal readonly record struct BspVertex(Vector3 Position, Vector3 Normal, byte R, byte G, byte B,
    Vector2 LightmapUv, Vector2 TextureUv);
internal sealed class BspSurface { public int Texture; public int Lightmap;       // -1: none
    public List<BspVertex> Vertices; public List<int> Triangles; }
internal sealed class BspData {
    public string[] Textures;            // names in file order, without extension
    public byte[][] Lightmaps;           // each 128*128*4 RGBA, alpha 255, gamma applied (Task 2; empty until then)
    public List<BspSurface> Surfaces;    // (texture, lightmap) pairs in the order first met
    public List<BVector> CollisionVertices; public List<int> CollisionTriangles;
    public BBox DrawBox, CollisionBox; } // empty boxes when there is nothing
internal static class BspFile {
    public const int LightmapSize = 128;
    public static BspData? Parse(ReadOnlySpan<byte> data, float gamma, out string? problem);
    public static BspData? Load(string path, float gamma, out string? problem); }
```

  `null` with `problem == null`: not a level (unreadable file, fewer than 8 bytes, magic not `IBSP`, version not 46); silent. `null` with a problem: malformed. Problem texts (verbatim, `{n}` numbers): `the header is cut short`, `lump {n} lies outside the file`, `the level has no nodes`, `node {n} is out of range`, `node {n} is reached twice`, `leaf {n} is out of range`, `leaf {n} lists faces outside the leaf face lump`, `face {n} is out of range`, `face {n} has texture {t} out of range`, `face {n} uses vertices outside the vertex lump`, `face {n} uses mesh vertices outside the mesh vertex lump`.
- Test helper `BspWriter` (public in the test assembly): mutable lists `Textures (name, flags, contents)`, `Vertices`, `MeshVertices`, `Faces`, `Leaves (cluster, faces[])`, `Lightmaps (byte[49152])`, and `byte[] Build()`, which writes all 17 lumps: a tree of nodes chaining the leaves in order (node k: front child = leaf k, back child = node k+1 or the last leaf; one leaf alone gets a node whose two children are that leaf and an empty leaf), planes for the nodes, the leaf face lump, and a visibility lump (`n_vecs` = clusters, `vis_sz` = `(n_vecs+7)/8`, all bits set) so that real Blitz3D can load the file. Knobs to break things: `Action<byte[]> Patch` applied to the built bytes, and `SetLump(int lump, int offset, int length)` overrides. Convenience: `AddQuad(texture, lightmap, Vector3 a, b, c, d, ...)` adding 4 vertices, 6 mesh vertices and a type 1 face in Quake coordinates; `static BspWriter Room()` builds the standard test level: a closed box room 256 Quake units a side seen from inside (6 quads, two textures `wall` and `floor`, solid contents 1, one lightmap, vertex colours distinct per wall), in one leaf with cluster 0.

- [ ] **Step 1: Write `BspWriter` and the failing tests** in `BspFileTests`:
  - `Not_a_level_is_silent`: empty, 7 bytes, magic `IBSQ`, version 47, each give `null` and `problem == null`.
  - `Room_gives_two_surfaces_in_first_met_order`: `Room()` parses; surfaces are (wall, 0) then (floor, 0) in the order the leaf lists them; triangle and vertex counts 6 quads x 2 triangles; 4 vertices per quad (shared within a face only).
  - `Coordinates_are_converted`: a vertex at Quake (1, 2, 3) with normal (0, 0, 1) comes out at (-2, 3, 1), normal (0, 1, 0); triangle index order unchanged; `DrawBox` covers the converted vertices.
  - `Uv_sets_and_colour`: file texture uv (0.25, 0.5), lightmap uv (0.75, 1), colour bytes (10, 20, 30, 40) give `TextureUv`, `LightmapUv`, R, G, B = 10, 20, 30.
  - `Face_rules` (one case each): type 4 skipped; type 1 with 0 mesh vertices skipped; with 4 mesh vertices skipped; texture contents 0 skipped from both drawing and collisions; texture flags 0x80 and 0x4 not drawn but in the collision triangles; texture index -1 drawn (surface `Texture == -1`) and solid; a face no leaf lists is in neither; a face listed by two leaves appears once; a face only in a leaf with cluster -1 collides but is not drawn; lightmap index -1 and an index equal to the lightmap count both give `Lightmap == -1`.
  - `Grouping_key`: faces (tex 0, lm 0), (tex 1, lm 0), (tex 0, lm 0) give 2 surfaces, the third face appended to the first.
  - `Tree_order`: with the writer's two-leaf tree the front leaf's faces come first.
  - `Level_with_nothing_to_draw`: all textures non-solid: non-null data, 0 surfaces, 0 collision triangles, empty boxes.
  - `Load_reads_a_file`: `Build()` written to a temp file loads the same as `Parse`; a missing path is `null`, no problem.
- [ ] **Step 2: Run** `dotnet test tests/Bolt.Tests --filter BspFileTests` and see them fail to compile or fail.
- [ ] **Step 3: Implement** `BspData.cs` and `BspFile.cs` as the spec's "Reading the file" and "Which faces are kept" describe. Read with `BinaryPrimitives` little-endian over the span; counts are lump length / record size rounded down; every index is checked before use and gives the problem texts above; the tree walk uses an explicit stack (front child first) and a visited bit per node. Patch faces (type 2) are skipped in this task; lightmaps stay empty. Collision triangles of a face are added once, whatever the number of leaves listing it.
- [ ] **Step 4: Run** the filter again: pass. `dotnet build`: 0 warnings.
- [ ] **Step 5: Prove real Blitz3D loads a generated level.** Write `Room().Build()` and two small generated PNGs (`wall.png`, `floor.png`, 16x16) to a new folder under the scratch/temp directory, with `probe.bb`:

```
Graphics3D 320,240,0,2
b=LoadBSP("room.bsp")
If b Then Print "loaded" Else Print "failed"
Print EntityClass$(b)
cam=CreateCamera()
RenderWorld
Print "rendered"
End
```

  Run it with `dotnet run --project tools/BlitzOracle -- --files <folder> <folder>/probe.bb`. Expected output: `loaded`, `BSP`, `rendered`. If real Blitz3D fails or crashes, compare the writer's output with what `q3bsprep.cpp` reads (lump sizes, visibility lump, node 0) and fix the writer; if it is not solved in 10 minutes of investigation, stop and report (the owner decides). Nothing from this step is committed except writer fixes.
- [ ] **Step 6: Commit** `BSP levels: fixture writer and reader for flat faces`.

### Task 2: Patches, lightmaps and gamma

**Files:**
- Create: `src/Bolt/Scene/Loading/BspPatch.cs`, `tests/Bolt.Tests/Scene/Loading/BspPatchTests.cs`
- Modify: `src/Bolt/Scene/Loading/BspFile.cs`, `tests/Bolt.Tests/Scene/Loading/BspWriter.cs`, `BspFileTests.cs`

**Interfaces:**
- Consumes: Task 1's types.
- Produces:

```csharp
internal static class BspPatch {
    // control: rows of width, already as BspVertex but still in Quake coordinates; returns the refined grid
    public static BspVertex[] Refine(ReadOnlySpan<BspVertex> control, int width, int height, int level,
        out int outWidth, out int outHeight);   // level 1 for drawing: ((w-1)*2+1) x ((h-1)*2+1); level 0: w x h
    public static void AddTriangles(List<int> triangles, int firstVertex, int width, int height); }
```
  and `BspFile.GammaTable(float gamma)` returning `byte[256]`. New problem texts: `face {n} has a patch size that is not valid` (width or height below 3 or even, or `vertex + width*height` beyond the vertex lump).
- `BspWriter.AddPatch(texture, lightmap, int width, int height, BspVertex[] control)`.

- [ ] **Step 1: Write the failing tests.**
  - `BspPatchTests.Refine_level_1_of_a_3x3`: control points forming an arch (middle row raised): output is 5x5; corners equal the control corners; along the first row the points are the quadratic bezier at t = 0, 0.25, 0.5, 0.75, 1 of the three control points (assert positions to 1e-6); the centre point is the bezier surface at (0.5, 0.5).
  - `Colour_rounding_follows_repeated_averaging`: control colours 0, 255, 0 along a row give 0, 96, 128, 96, 0 (work it by hand from `subdivide()` in `q3bsprep.cpp`: averages are `(a+b+1)/2`; if the hand result differs, the source wins and the test states the derivation in a comment).
  - `Normals_are_averaged_not_normalised`: control normals (1,0,0), (0,1,0), (1,0,0) give a middle normal of length below 1.
  - `Uvs_interpolate_both_sets`.
  - `Level_0_keeps_the_grid_size_and_moves_middle_points_to_the_curve`.
  - `Triangles_per_cell`: for a 3x2 grid starting at vertex 10: `10,13,11, 14,11,13, 11,14,12, 15,12,14`.
  - `Five_by_three_control_grid_refines_each_span_pair`: output 9x5.
  - `BspFileTests.Patch_face_is_drawn_fine_and_collides_coarse`: a 3x3 patch gives 25 vertices and 32 triangles in its surface, 9 collision vertices and 8 collision triangles; positions are converted to Bolt coordinates after refinement.
  - `Patch_with_bad_size_is_malformed`: sizes (2,3), (4,3), (3,3) with too few vertices each give the problem text.
  - `Lightmaps_become_rgba`: a lightmap whose first texel is (1,2,3) gives bytes 1,2,3,255; count = lump length / 49152.
  - `Gamma_table`: gamma 0: `table[k] == k` for all k; gamma 1: all 255; gamma 0.5: `table[64] == 127`, `table[0] == 0`, `table[255] == 255`; gamma 2: `table[0] == 255` (infinity clamped), `table[255] == 255`; NaN gamma: no exception, every entry within 0..255.
- [ ] **Step 2: Run** `--filter "BspPatchTests|BspFileTests"`: fail.
- [ ] **Step 3: Implement.** `Refine` ports `subdivide()`/`patchFace()` step for step (same order of averaging, so colours round the same). `GammaTable`: `v = MathF.Pow(k / 255f, 1 - gamma) * 255f`, NaN gives 0, then clamp to 0..255 and truncate; for an exponent of exactly 1 return k (float rounding must not turn 200 into 199) **(planner's call; Task 7 checks the table against real Blitz3D and corrects it if they differ)**. Drawing patches join the face's surface; collision patches are appended after the file's vertices.
- [ ] **Step 4: Run**: pass; build 0 warnings.
- [ ] **Step 5: Commit** `BSP levels: patches, lightmaps and gamma`.

### Task 3: Hostile files

**Files:**
- Create: `tests/Bolt.Tests/Scene/Loading/BspHostileTests.cs`
- Modify: `src/Bolt/Scene/Loading/BspFile.cs`, `BspPatch.cs` as the tests demand

**Interfaces:** Consumes Tasks 1 and 2. Produces no new names.

- [ ] **Step 1: Write the tests** (look at `XFileHostileTests.cs` for the house style):
  - `Every_truncation_is_refused_or_loaded_without_exception`: for a level with a quad, a patch and a lightmap, every prefix length 0..N-1 of the file: `Parse` returns without throwing; the whole loop finishes within 20 seconds.
  - `Every_single_byte_corruption_of_the_header_and_directory_is_safe`: each of the first 144 bytes set to 0x00, 0x7F, 0x80, 0xFF in turn: no exception.
  - `Out_of_range_indices_name_the_record` (theory): node child beyond the nodes, leaf index beyond the leaves, leaf face range beyond the lump (also with `leafface + n` overflowing int), face index, texture index, vertex range, mesh vertex range, a mesh vertex pointing beyond the vertices (`face {n} uses vertices outside the vertex lump`), negative counts: each gives its problem text from Tasks 1 and 2.
  - `Looped_tree_is_malformed`: node 0's child is node 0: `node 0 is reached twice`.
  - `Huge_counts_do_not_allocate`: a 200-byte file whose directory claims a 2 GB vertex lump: `lump 10 lies outside the file`; a patch size of 32767x32767 is refused before any allocation (measure with `GC.GetAllocatedBytesForCurrentThread()` below 1 MB for the call).
  - `Deep_tree_does_not_overflow_the_stack`: 100000 nodes in a chain parse (explicit stack).
  - `Non_finite_vertex_data_is_kept_out_of_the_boxes`: a vertex with NaN or infinite position makes the file malformed with `vertex {n} is not a finite number`.
- [ ] **Step 2: Run** `--filter BspHostileTests`; fix whatever fails in the reader (offset and length arithmetic in `long`; negative offsets and lengths refused; checks before allocation). The finite check applies to positions and normals of every vertex a kept face uses.
- [ ] **Step 3: Run** all `Bsp*` tests: pass; build 0 warnings.
- [ ] **Step 4: Commit** `BSP levels: reader refuses malformed files`.

### Task 4: Material abilities (own ambient, no directional lights, vertex glow)

**Files:**
- Modify: `src/Bolt/Mesh/Material.cs`, `src/Bolt/Mesh/ClassicShader.cs` (and a new piece file `ClassicShader.Glow.cs` if the piece mechanism fits), `src/Bolt/Mesh/ShaderFeatures.cs`, `src/Bolt/Scene/Brush.cs` (`CombinedBrush`), `src/Bolt/Scene/WorldRenderer.cs`
- Test: beside the existing shader and smoke tests (`tests/Bolt.Tests/Mesh/`, `tests/Bolt.SmokeTests/Mesh/`)

**Interfaces:**
- Produces:

```csharp
// Material.cs
public Vector3? Ambient { get; set; }                 // null: the scene's ambient (default)
[Flags] enum MaterialEffects { ...,
    NoDirectionalLights = 0x4000,                     // directional lights give this surface nothing
    VertexGlow = 0x8000 }                             // vertex rgb is added to the lit colour; not the surface colour
// Brush.cs
internal sealed class CombinedBrush { ...; public Vector3? Ambient; }
```
  Lit colour with `VertexGlow`: `clamp(base * (ambient + diffuse) + vertexRgb, 0, 1)`, before the texture layers; the material colour stays `Rgb` (vertex colour does not replace it, vertex alpha is not used). `VertexGlow` together with `VertexColor` is not supported: `VertexColor` wins (documented on the enum). `FullBright` still means ambient white and no lights; glow is still added.
- `PrepareMaterial` copies `CombinedBrush.Ambient` to `Material.Ambient` and lets the two new bits through (`KnownEffects`). Every existing `IDrawSource.Combine` path must leave `Ambient` null: set it to null where the combined brush is reset (`Brush.Combine`), so a level's value never leaks to the next item.
- The two bits must not be reachable from Blitz programs: `EntityFX`/`BrushFX` values are masked as they are today (add a test).

- [ ] **Step 1: Write the failing tests.**
  - Unit (fake device, see `ShaderFeaturesTests`): a material without the new members selects exactly the programs it did (the pinned hashes pass untouched); a material with `VertexGlow` selects a program whose feature set differs only by the new feature; `NoDirectionalLights` and `Ambient` do not change the program.
  - Smoke (real GL, read back a pixel; see `tests/Bolt.SmokeTests/Mesh/`): a white quad facing the camera, scene ambient (0.5,0.5,0.5), one directional light of colour 1 facing it:
    - default: pixel 255 (clamped);
    - `Ambient = (0.2, 0, 0)`, `NoDirectionalLights`: pixel (51, 0, 0) within 1;
    - the same plus a point light of colour (0, 0.5, 0) at range/distance factor 1 on the normal: (51, 128, 0) within 2;
    - `VertexGlow`, vertex colour (0, 0, 100), ambient (0.2,0,0), no lights: (51, 0, 100) within 1; with material `Rgb = (0.5,0.5,0.5)`: (26, 0, 100) within 1;
    - both lighting modes (per vertex and per pixel) give the same four results;
    - a spot light still lights a `NoDirectionalLights` surface.
  - `Combined_brush_ambient_does_not_leak`: draw a glow/ambient item, then an ordinary model: the model's pixel equals its pixel when drawn alone.
  - Blitz: `EntityFX mesh, $C000` draws as `EntityFX mesh, 0` (existing masking; assert through the combined effects, no pixels needed).
- [ ] **Step 2: Run** them: fail.
- [ ] **Step 3: Implement.** `uAmbient` is set from `material.Ambient ?? scene.AmbientRgb` (no shader text change). For `NoDirectionalLights` send directional lights with colour zero for that draw, keeping every light's index (shadow pieces index the lights), no shader text change. `VertexGlow` needs new shader text: add it so that programs without the feature are byte-identical to today's (a new `ShaderFeatures` bit and either a `ShaderPiece` or a conditional block that leaves the other feature sets' text unchanged: follow how `ShaderFeatures`/`ClassicShader.BuiltInPieces` do it; the pinned-hash tests are the judge). It must work lit per vertex and per pixel, flat shaded too, and with instancing off (levels are not instanced).
- [ ] **Step 4: Run** `dotnet test tests/Bolt.Tests` and the mesh smoke tests: pass; build 0 warnings.
- [ ] **Step 5: Commit** `Materials: own ambient, no directional lights, vertex glow`.

### Task 5: The level entity: loading, drawing, lighting state, lifetime

**Files:**
- Create: `src/Bolt/Scene/BspModel.cs`, `src/Bolt/Scene/World.Bsp.cs`, `tests/Bolt.Tests/Scene/BspModelTests.cs`
- Modify: `src/Bolt/Scene/Model.cs` (`CopyInstance` warning path, as for MD2) if needed; `src/Bolt/Scene/Loading/ModelLoader.cs` only to share the texture search

**Interfaces:**
- Consumes: Tasks 1, 2, 4; `Md2Model` as the pattern (`src/Bolt/Scene/Animation/Md2Model.cs`): `Model`, `IDrawSource`, `RenderCollector` (`RenderTform`, `InView`, `Combined`, `Add`), `AutoFadeAlpha`, `Cleanup.All`, `Mesh.Create`, `WorldTexture`, `ModelReadContext.LoadTexture`'s search (level folder + last path part, then as written relative to the current directory).
- Produces:

```csharp
public sealed class BspModel : Model /*, IDrawSource (internal) */ {
    public bool UseLightmaps { get; set; }          // shared with copies; true after loading
    public Vector3 AmbientRgb { get; set; }         // shared with copies; 0..1 per channel, black after loading
    public override BspModel Copy(Entity? parent = null);
    internal override bool IsMeshModel => false;
    internal int SurfaceCount { get; }              // for tests
}
public sealed partial class World {
    public BspModel? LoadBsp(string path, float gammaAdjust = 0, Entity? parent = null, string? currentDirectory = null);
    public BspModel? LoadBsp(string path, float gammaAdjust, Entity? parent, string? currentDirectory, out string? problem);
}
```
  `LoadBsp` checks the parent first (`CheckNewParent`, as `LoadMd2`), returns null for "not a level" (problem null) and for malformed (problem set). Texture extensions tried in order: `.tga`, `.jpg`, `.png`, `.dds`; a format Bolt's texture loader cannot decode simply fails and the next is tried. Textures: flags colour only (no mipmap, no clamp), `CoordSource` second uv set, default blend (multiply). Lightmaps: created from the RGBA bytes with flags colour + mipmap + clamp u + clamp v, blend add, first uv set.
- Per-surface render state (set every field of `CombinedBrush`; the entity's own brush is not combined in): `Rgb` white, `Alpha` 1, `Shininess` 0, `Blend` replace, `Sway` zero, `Ambient = level.AmbientRgb`, and
  - lightmaps on and `Lightmap >= 0`: effects `NoDirectionalLights`; layer 0 lightmap, layer 1 texture if found;
  - otherwise: effects `NoDirectionalLights | VertexGlow`; layer 0 texture if found.
- `Vertex3D`: `TexCoord0` = lightmap uv, `TexCoord1` = texture uv, colour = R, G, B, 255.
- `CollectDrawItems`: nothing when freed-safe checks fail, when `AutoFadeAlpha` says faded out, when the entity's alpha is 0 (`EntityAlpha 0` hides the level; any alpha above 0 draws it opaque), or when `DrawBox` is empty or not `InView`; else one `Add` per non-empty surface with blend replace (always the opaque queue; in the ordered pass it is drawn without the depth buffer in load order, as the collector does for any entity with an order).

- [ ] **Step 1: Write the failing tests** in `BspModelTests` (use the existing scene test world/fake device helpers; `BspWriter.Room()` written to a temp folder with generated PNGs):
  - `Missing_file_bad_magic_malformed`: null/null problem; null/null; null/problem text.
  - `Room_draws_two_items` with the expected layers: lightmaps on: layer 0 is a 128x128 texture with blend add, clamp, uv set 0; layer 1 the wall texture, uv set 1, no mipmap flag; effects exactly `NoDirectionalLights`.
  - `Lightmaps_off_uses_glow`: after `UseLightmaps = false` layer 0 is the wall texture, layer 1 empty, effects `NoDirectionalLights | VertexGlow`; a surface with `Lightmap == -1` is in this state even with lightmaps on.
  - `Ambient_reaches_the_combined_brush`; default black.
  - `Entity_brush_is_ignored`: entity colour, texture, FX, blend, shininess set on the model change nothing in the combined state; `Alpha = 0` gives no draw items; `Alpha = 0.5` gives the same items as 1, blend replace.
  - `Texture_search` (Review Focus 1): level in `maps/`, texture name `textures/base/wall`: finds `maps/wall.png`; with that absent finds `<cwd>/textures/base/wall.png`; with both absent the surface has no texture layer and loading succeeds; `.tga` is preferred over `.png` when both exist (if Bolt decodes TGA; otherwise assert `.jpg` over `.png`).
  - `Copy_shares_the_level`: `Copy()` gives a `BspModel`; setting `UseLightmaps`/`AmbientRgb` on one shows on the other; freeing the original leaves the copy drawing; freeing both disposes each GPU mesh and texture exactly once (count through the fake device); `World` clear and graphics release paths (`ReleaseGraphics`, then drawing again) rebuild meshes (Review Focus 3).
  - `Nothing_to_draw_level_loads_and_draws_nothing` (Review Focus 5).
  - `Hidden_level_and_out_of_view_level_give_no_items`; a level turned by its parent is culled with the transformed box.
  - `Not_a_mesh`: `IsMeshModel` false; `CopyInstance` gives an ordinary copy and the MD2-style warning.
  - Smoke (real GL, in `tests/Bolt.SmokeTests/Scene/`): the room with a black lightmap, black ambient, a directional light and scene ambient white is black at the centre pixel; with a point light inside, not black (Review Focus 4); with a white lightmap the wall shows the wall texture's colour.
- [ ] **Step 2: Run** `--filter BspModelTests`: fail.
- [ ] **Step 3: Implement** `BspModel` with an internal shared `BspLevel` (reference count as `Md2Frames`): surfaces' `Mesh` objects made on first draw and after `ReleaseGraphics`, the textures, lightmap textures, `UseLightmaps`, `AmbientRgb`, `DrawBox`. `AmbientRgb` setter clamps each channel to 0..1 and maps NaN to 0. XML documentation on every public member, in the style of `Md2Model`.
- [ ] **Step 4: Run** the scene tests and smoke tests: pass; build 0 warnings.
- [ ] **Step 5: Commit** `BSP levels: the level entity`.

### Task 6: Collisions and picking

**Files:**
- Modify: `src/Bolt/Scene/BspModel.cs`, `src/Bolt/Scene/MeshCollider.cs` (a constructor from vertices and triangles if `MeshData` does not fit)
- Test: `tests/Bolt.Tests/Scene/BspModelTests.cs` (or `BspCollisionTests.cs` beside it)

**Interfaces:**
- Consumes: `private protected virtual bool HitTest(in HitQuery query, ref HitResult result)` (`Entity.cs`), `MeshCollider.Collide(in BLine, float radius, ref HitResult, in BTransform)`, Task 1's `CollisionVertices`/`CollisionTriangles`/`CollisionBox`.
- Produces: `BspModel.HitTest` override: the level's collider (built once per shared level, lazily), then on a hit the result's surface and triangle index are set to 0 (`ct.surface=0; ct.index=0` in `q3bsprep.cpp`). The entity's box for box-method tests and for `EntityRadius`-less defaults follows what `Model` does for a mesh-less model (as MD2) unless Blitz3D's source says otherwise; state which in the report.

- [ ] **Step 1: Write the failing tests:**
  - `Sphere_stops_at_the_wall`: entity type 1 sphere radius 8 moved through the room's +x wall with `Collisions 1,2,2,2` (use the world-level API the other collision tests use): stops 8 units short; collision normal points into the room; reported surface null/0 and triangle 0.
  - `Pick_hits_the_floor`: `EntityPickMode` 2 on the level, a line pick downwards from the room's centre: picked point on the floor, normal up, picked triangle 0, picked surface none.
  - `Scaled_rotated_parented_level` (Review Focus 2): level scaled 0.05, rotated 90 degrees about y, under a pivot at (100, 0, 0): the same pick and collision give world-space points and unit normals consistent with the transformed room (assert numbers).
  - `Sky_and_nodraw_faces_collide`, `Non_solid_faces_do_not`, `Patch_collides_with_its_coarse_grid` (a pick onto a curved patch hits the level-0 surface: assert the y of the hit against the level-0 midpoint, which differs from the level-1 drawn surface away from grid points).
  - `Level_with_no_collision_triangles_hits_nothing` (Review Focus 5).
  - `Copy_collides_independently_placed`.
  - `Pick_mode_1_and_3_use_radius_and_box_as_any_entity` (no call into the level's triangles).
- [ ] **Step 2: Run**: fail. **Step 3: Implement.** **Step 4: Run** all `Bsp*` tests: pass; build 0 warnings.
- [ ] **Step 5: Commit** `BSP levels: collisions and picking`.

### Task 7: The Blitz commands, recordings against real Blitz3D

**Files:**
- Create: `src/Bolt.Blitz/Runtime/Commands/BspCommands.cs`, `tests/Bolt.Blitz.SmokeTests/World3DBspTests.cs`
- Modify: `src/Bolt.Blitz/Runtime/Commands/EntityCommands.cs` (`EntityClass$`: `BspModel => "BSP"`), `tests/Bolt.Blitz.SmokeTests/CliTests.cs` (the `missing: BSPLighting` / `missing: LoadBSP` expectation: pick two commands that are still missing), `tests/Bolt.Blitz.Tests/Commands/` tests that list missing commands, `tests/Bolt.Blitz.SmokeTests/Bolt.Blitz.SmokeTests.csproj` only if the test project cannot reach `BspWriter` (then link the file `BspWriter.cs` into it; do not copy it)

**Interfaces:**
- Consumes: `World.LoadBsp(..., out string? problem)`, `BspModel.UseLightmaps`, `AmbientRgb`; `Blitz3DState` (`Of`, `Parent`, `Model`, `HandleOf`, `World`, `WarnOnce`), `LoadingCommands.Guarded`, `BlitzPath.Resolve`, `Md2Commands` as the pattern.
- Produces:

```csharp
[BlitzCommands] public static class BspCommands {
    [BlitzCommand] public static int LoadBSP(BlitzRuntime runtime, string file, float gamma_adj = 0, int parent = 0);
    [BlitzCommand] public static void BSPLighting(BlitzRuntime runtime, int bsp, int use_lightmaps);
    [BlitzCommand] public static void BSPAmbientLight(BlitzRuntime runtime, int bsp, float red, float green, float blue); }
```
  - `LoadBSP`: parent checked first; through `Guarded`; when the world reports a problem: `state.WarnOnce` with `LoadBSP could not load "<file>": <problem>` (the file as the program wrote it), result 0. Not a level: 0, no warning. The current directory for the texture search is the run's (what `BlitzPath` resolves against).
  - `BSPLighting`: `use_lightmaps <> 0`.
  - `BSPAmbientLight`: each channel `trunc(v / 255f * 255f) / 255f` after clamping v to 0..255, NaN as 0.
  - Kind check for both: `Entity does not exist`, then `Entity is not a model`, then `Entity is not a BSP Model`.
  - Register the class wherever `CommandRegistry.BuiltInClasses` lists command classes.

- [ ] **Step 1: Write the failing tests** in `World3DBspTests`, each a small Blitz program checked with `Recordings.Check` (expected text recorded from real Blitz3D with `BOLT_RECORD_ORACLE=1`, per `docs/testing.md`), the level written by `BspWriter` into the test's temp folder with generated PNG textures; every program opens `Graphics3D 320,240,0,2` and ends by itself:
  - `Load_results`: missing file, a text file named `.bsp`, a level with version 47: each prints 0; the room prints non-zero; `EntityClass$` prints `BSP`; `CountChildren`, `EntityX/Y/Z` 0; loading under a parent pivot at (10,0,0) prints `EntityX(b,True)` 10.
  - `Errors` (Bolt only where real Blitz3D needs debug mode: follow how `World3DMd2Tests` handles debug-only error texts): `BSPLighting pivot,1` gives `Entity is not a BSP Model`; `BSPLighting 0,1` gives `Entity does not exist`; `CountSurfaces(bsp)` gives `Entity is not a mesh`.
  - `Collisions_and_picks`: sphere against the wall and `LinePick` onto the floor: print `EntityX`, `CollisionNX`, `CountCollisions`, `CollisionSurface`, `CollisionTriangle`, `PickedX/Y/Z`, `PickedNY`, `PickedSurface`, `PickedTriangle`, formatted as the other recordings format floats.
  - `Pixels`: with a flat camera-facing wall filling the view, `CameraClsColor`, no fog, read the centre pixel with `GetColor 160,120` / `ColorRed()` etc. after `RenderWorld` in these states, printing r,g,b: lightmap texel values 0, 1, 64, 128, 200, 255 (one level each or one level with six lightmaps and six walls looked at in turn) at gamma 0 and at gamma 0.5 and 1, wall untextured (texture file absent) so the pixel is the gamma table entry; `BSPAmbientLight` 0,0,0 then 64,64,64 then 300,-5,127.6 with a black lightmap; lightmaps off with vertex colour (10, 100, 200); a directional `CreateLight` and `AmbientLight 255,255,255` leaving the black case black; `EntityColor`, `EntityFX 1`, `EntityAlpha 0.5` changing nothing and `EntityAlpha 0` giving the clear colour; a copy following `BSPLighting` of the original.
  - `Malformed_level_warns_and_returns_0` (Bolt only: real Blitz3D crashes; mark it as the recordings mark Bolt-only cases): prints 0 and the debug log holds `LoadBSP could not load "bad.bsp": face 0 has texture 7 out of range`.
- [ ] **Step 2: Run** them in Bolt: fail (`Command 'LoadBSP' is not implemented yet`).
- [ ] **Step 3: Implement** `BspCommands`, the `EntityClass$` line, the registry entry.
- [ ] **Step 4: Record from real Blitz3D** (`BOLT_RECORD_ORACLE=1`, `BOLT_ORACLE=1`, filter `World3DBspTests`), then run in Bolt without recording. Where Bolt's numbers differ from real Blitz3D's for these valid programs, fix Bolt (the gamma table and the ambient truncation are the expected places: make `BspFile.GammaTable` and the ambient rule give Blitz3D's values, update Task 2's unit test values to the measured ones, and note it in the report). A difference that cannot be explained in 10 minutes, or one whose fix would change behaviour outside BSP, is written down for the owner and the test marked known-loose the way `Recordings.Check` allows.
- [ ] **Step 5: Run** `dotnet build` (0 warnings) and `dotnet test --no-build --filter "Bsp|CliTests|BuiltInSignature|CommandCoverage"`: pass.
- [ ] **Step 6: Commit** `BSP levels: LoadBSP, BSPLighting, BSPAmbientLight`.

### Task 8: Pictures, documents, report, full run

**Files:**
- Create: `tests/Bolt.Blitz.SmokeTests/Scenes/` four scene programs and their baselines under `Scenes/Baselines` (follow `World3DSceneTests.cs`), `docs/reports/bsp-side-by-side/*.png`, `docs/reports/bsp.md`
- Modify: `docs/blitz-differences.md`, `docs/reports/command-coverage.md` (regenerated), `docs/testing.md` (only if something new must be explained), `tools/SideBySide` only if it needs a `bsp` set to capture the pictures (prefer running the oracle tool directly with `--picture`)

**Interfaces:** Consumes everything above. Produces documents and pictures only.

- [ ] **Step 1: The picture level.** Extend `BspWriter` with `static BspWriter Gallery()`: the room plus a curved patch (an arch, 3x3 control grid, textured), a second lightmap with a visible gradient and coloured patches, checkerboard and brick-like generated PNG textures (64x64, made in code), vertex colours that differ from the lightmap so that on/off is obvious. Four programs, 640x480, camera inside the room, each ending by itself: `bsp-lightmaps-on.bb`, `bsp-lightmaps-off.bb` (`BSPLighting bsp,False`), `bsp-gamma.bb` (`LoadBSP("gallery.bsp",0.5)`), `bsp-patch.bb` (close on the arch, with `BSPAmbientLight 40,40,60` and a point light). None draws a mesh with `EntityFX 2` (see the spec).
- [ ] **Step 2: Bolt baselines.** Add the four scenes to the Blitz scene baseline test; record with `BOLT_RECORD_BASELINES=1`; look at each picture (Read the PNG) and confirm it shows what its name says before committing it.
- [ ] **Step 3: Real Blitz3D pictures.** Run each program through `dotnet run --project tools/BlitzOracle -- --files <temp folder with gallery.bsp and textures> --picture <out.bmp> <program.bb>`; convert to PNG as the m3 side-by-side pictures were; commit both sets as `docs/reports/bsp-side-by-side/<name>-bolt.png` and `<name>-blitz3d.png`. Compare each pair with `PictureBaseline`'s measure (channel difference 4, share of pixels beyond it) and write the numbers down. Differences along texture edges from filtering are expected; a difference in lighting level, lightmap placement, patch shape or missing faces is a bug in Bolt to fix (reader, layers or lighting), with a regression test in the task that owns the code.
- [ ] **Step 4: Documents.**
  - `docs/blitz-differences.md`: remove the BSP commands from "Not implemented" (keep the paragraph's other items and change its example command name to one that is still missing); add a section "Quake 3 BSP levels" with: what is ignored as in Blitz3D (shader scripts, sky and no-draw faces drawn, non-solid faces, billboards, fog volumes, entity list, sub-models, `.pk3`), the lighting rules, the texture search, and the table "Where Bolt deliberately differs" from the spec (every row).
  - `docs/reports/command-coverage.md`: regenerate with `BOLT_WRITE_CORPUS_REPORT=1` (the `CommandCoverageReport.Write` test), then restore the hand-written note at the top that regeneration drops (compare with `git diff`).
  - `docs/reports/bsp.md`: what was built, the picture comparison numbers with links to the pairs, every place the code departed from the plan or spec, measured facts about real Blitz3D (gamma table, ambient truncation, the texture preference order), what is not covered (no real map, physics shapes, visibility data, `EntityOrder` order), open points for the owner.
- [ ] **Step 5: Full verification.** `dotnet build` (0 warnings), then `dotnet test --no-build --blame-hang --blame-hang-timeout 10m` in the background; all green. Then with `BOLT_ORACLE=1` the filter `World3DBspTests` once more.
- [ ] **Step 6: Commit** `BSP levels: pictures against Blitz3D, documents and report`.

## Not in this plan

Visibility data and the per-frame tree walk (approach B); matching Blitz3D's camera-dependent surface order for a level with `EntityOrder`; levels as physics body shapes; a downloaded real map (to be proposed to the owner separately: file, source, licence, size); Quake 3 shader scripts, sky, fog volumes, billboards, sub-models, entity lists; other BSP versions; `.pk3` archives; DDS or TGA decoders if Bolt's texture loader lacks them (the extension is tried and fails over to the next).
