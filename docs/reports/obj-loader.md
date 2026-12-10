# Report: loading Wavefront OBJ models

Date: 2026-12-06. Branch `claude/obj-loader-02d3ff`, from `main` at `8f5debc`. Design (approved by the owner the same
day): `docs/superpowers/specs/2026-12-06-obj-loader-design.md`. Plan: `docs/superpowers/plans/2026-12-06-obj-loader.md`.
Not merged, not pushed.

## What was built

`LoadMesh` and `LoadAnimMesh` now read `.obj` files with their `.mtl` materials. This is a Bolt addition: real Blitz3D
returns 0 for such a file. It is documented in `docs/blitz-differences.md`, in the new part "Model formats Blitz3D does
not read". The part has its own `####` for OBJ, so the BSP and glTF loaders can add their entries beside it. No
library and no package was added.

| File | What it does |
|------|--------------|
| `src/Bolt/Scene/Loading/ObjText.cs` | Turns bytes into lines: UTF-8, or Latin-1 when the bytes are not valid UTF-8; a BOM is skipped. Lines end with LF, CR LF or CR; `\` joins a line to the next; `#` starts a comment, except inside names. Numbers must be finite. |
| `src/Bolt/Scene/Loading/LoaderObj.cs` | The format itself: objects, corners, vertex sharing, normals, materials per face, skipped lines and the warning. |
| `src/Bolt/Scene/Loading/ObjPolygon.cs` | Face normals, and cutting polygons into triangles by ear clipping, with a fan as the fallback. |
| `src/Bolt/Scene/Loading/ObjMaterials.cs` | The `.mtl` reader. A material's brush and texture are made when the material is first used. |
| `ModelLoader.cs`, `World.cs` | Registration and the default `LoaderMatrix "obj"`. `ModelReadContext` gained the command name and one more folder to look for textures in. When memory runs out, the partial tree is now freed. |

Supported:
- `v`, `vt`, `vn` and `f`, with triangles, quads and polygons of any size, convex or concave;
- negative indices, and the corner forms `v`, `v/vt`, `v//vn` and `v/vt/vn`;
- `o` and `g` (a `g` starts an object only in a file that has no `o`), `s`, `usemtl` and `mtllib`;
- from the `.mtl`: `Kd`, `d`, `Tr`, `map_Kd` (its options skipped), `map_d` when it names the same file as `map_Kd`,
  and `Ks`/`Ns`/`illum` for shininess.

Everything else is ignored, as listed in the differences page.

## How the axes were decided

Blender 5.0 (factory settings) exported its default cube, moved and scaled to span Blender x 1..5, y 0..2, z 0..1,
with `bpy.ops.wm.obj_export` and its default axes. The file had x 1..5, y 0..1 and z −2..0. Its faces run
counter-clockwise seen from outside, and its `vt` v runs upward. So an OBJ point (X, Y, Z) is Blender's (X, −Z, Y).
Our B3D exporter (`tools/BlenderExport/export_b3d.py`) turns Blender's (x, y, z) into Blitz's (x, z, y), reverses each
triangle and writes v as 1 − v. Put together:

- OBJ (X, Y, Z) becomes Blitz (X, Y, −Z). This is the default `LoaderMatrix "obj"`, rows (1,0,0), (0,1,0), (0,0,−1),
  so a program can change it.
- Because that matrix mirrors, each face's corners are taken in the reverse order, as the `.3ds` loader already
  does.
- `vt` (u, v) becomes (u, 1 − v) in both coordinate sets.

Two tests hold this:

1. **Blender's two-material box loaded both ways.** `test_fixtures.py` now also exports the box as `.obj` (in
   `tests/Bolt.Tests/Scene/Loading/Exported/obj/`). Its `.obj` and its `.b3d` must give the same bounds, both must
   face outward, and they must have the same surfaces, texture names and (position, uv) pairs. Each of the three
   mistakes fails this test: no mirror, no v flip, no reversal.
2. **The picture below.** An L-shaped block (`tests/Bolt.Blitz.SmokeTests/EffectScenes/objmodel.*`) carries a texture
   of four colour quadrants on its front face. The back face shows only the green quadrant. The pixel test checks
   red at the top left, blue at the bottom left and white on the foot. It was run against each mistake made on
   purpose by hand:
   - with no Z mirror, the camera sees the back face and the L turns green;
   - with no v flip, red and blue swap.

   Both runs failed, and the test passes with the code as it is.

![The OBJ test scene: an upright L, red above blue, white foot](obj-loader/objmodel.png)

## Decisions taken while building

The owner approved these calls in the design: the Z mirror through `LoaderMatrix`; `g` only without `o`; smooth
normals when there is no `s` line; textured materials drawn white; the shininess formula
`average(Ks) * min(Ns, 1000) / 1000`; ear clipping capped at 1,024 corners; load what is valid and warn; `map_d` only
as the same file.

Decisions taken during the build, each written down where it was made:

1. `ModelReadContext.Command` was added and wired in the first task. The warning names `LoadMesh` or `LoadAnimMesh`
   from it.
2. The design's test "a hand-written cube without `vn` passes the outward check" could not hold: smooth corner normals
   point along the diagonals. That cube is checked for outward winding and outward normals, and the full check runs on
   the same cube with `s off`.
3. The `.mtl` reader is an object fed one `mtllib` line at a time, not a single static read. This is needed for names
   with spaces (tried whole, then split) and so that a later `newmtl` of the same name wins.
4. Bad numbers inside a `.mtl` are not counted as skipped lines. The design counts only `v`, `vt`, `vn` and `f` lines.
5. The warning goes through the existing `World.Warn` and `World.Warning`, which the Blitz layer already writes to the
   debug log. The design had proposed a new `ModelLoader.Warning`; the behaviour is the same.
6. The warning is keyed by command and file, as the design says ("once per command and file per run"). The plan had
   said by file only.
7. A load that gives 0 also writes the warning when lines were skipped. A file whose numbers use decimal commas then
   says why it gave nothing. An earlier task had documented the opposite; the final review reversed it.
8. `.mtl` keywords are matched ignoring case (`map_kd` and `kd` are written by some tools). `.obj` keywords stay
   exact.
9. A material's texture is loaded only when the material is first used, so a shared library of many materials does
   not decode every texture.
10. Only the first 16 missing material libraries of one file are looked for. Later `mtllib` names are counted as
    skipped and not opened. Without the cap, a 5 MB file of distinct missing names took about a minute. The cost: a
    file that names 16 missing libraries and then a real one draws that one's faces white.
11. A triangle is dropped only when its area is negligible next to its own size (`1e-6` × longest edge²). A fixed
    limit lost real triangles of millimetre-sized parts.
12. Ear clipping also falls back to a fan after `4·n²` point tests, so no single face takes more than milliseconds.
13. Text from the file quoted in a warning is cut to 64 characters, with control characters replaced by `?`.
14. `#` inside names is part of the name (the owner's decision after the build). A line starting with `#` is a
    comment, and so is a `#` on number lines, but in `o`, `g`, `usemtl`, `mtllib`, `newmtl`, `map_Kd` and `map_d` it
    belongs to the name: 3ds Max names its materials `Material #25`, which would otherwise all merge into `Material`.
    A comment written after a name is then read as part of the name, as in other OBJ readers.

## For the owner to decide

- **Where the formats part sits.** It is under "Commands Blitz3D does not have", whose opening still speaks of
  commands only. The BSP and glTF entries will go beside it.

## Tests

- New: 82 test methods in `LoaderObjTests` and 11 in `ObjPolygonTests`, covering:
  - every corner form, negative indices, objects and groups, vertex sharing, the text oddities, the axes, polygons
    and smoothing groups;
  - each material rule, the lookups on every platform's separators, and damaged and hostile files (each checked to
    raise no exception and to stay under a 10 s hang limit);
  - the warning texts.
- Also new:
  - the Blender comparison in `BlenderExportTests`;
  - five Blitz programs in `World3DLoadingTests`: `LoadMesh` and `LoadAnimMesh` of an `.obj`, `LoaderMatrix "obj"`,
    the debug warning in debug and release, and 0 for a file without faces;
  - the picture scene `objmodel` in `World3DEffectSceneTests`.
- `dotnet build`: 0 warnings, 0 errors.
- Full run (`dotnet test --no-build --blame-hang --blame-hang-timeout 10m`) on `f4800d2`. Every project passes, apart
  from one flaky test in each of the two full runs:

  | Project | Passed | Skipped |
  |---------|--------|---------|
  | Bolt.Tests | 2402 | 2 |
  | Bolt.Blitz.Tests | 2493 | 18 |
  | Bolt.Blitz.SmokeTests | 1415 | 4 |
  | Bolt.SmokeTests | 631 | 3 |
  | Bolt.Physics.Tests | 390 | 0 |
  | Bolt.Audio.Tests | 217 | 3 |
  | Bolt.Ide.Tests | 503 of 504 | 0 |

- **The two flaky tests are not from this branch**, which touches neither area:
  - **`Bolt.Ide.Tests.RunIntegrationTests.Stop_EndsLoopingProgram`** failed once in the final full run. It passed in
    the earlier full run, twice more in full IDE runs and once alone. It is a timing test.
  - **`ShadowBudgetTests.A_pass_that_only_reuses_tiles_allocates_nothing_once_warm`** failed in about half of the
    full `Bolt.Tests` runs before the last one (5,136 bytes allocated) and passes alone.
  - The same kind of test, `InstanceTests.Sorting_a_pass_into_batches_allocates_nothing_once_warm`, failed in 2 of
    4 full `Bolt.Tests` runs on an untouched copy of `main` (`8f5debc`). These per-thread allocation counts pick up
    stray allocations when the suite runs in parallel. Worth a fix of their own; not done here.
- Not run: the Linux and macOS nodes (daleq). Two tests to watch there first:
  - the 100,000-corner circle, whose triangle count is accepted as n−100 to n−2 because single-precision sine and
    cosine make a few corners collinear;
  - the pentagram case, which expects exactly 3 triangles.

## Left open

- Small items the final review accepted as they are:
  - the text reader allocates per line and per corner (about 2 million lines a second in Debug here);
  - the out-of-memory path has no test;
  - a test named for `.mtl` and `.obj` keyword case asserts only the `.mtl` half;
  - cutting a quoted text at 64 characters can split a surrogate pair;
  - a bare `o` line makes an object named "".
- Loading speed of very large files was not measured beyond the hang tests.
