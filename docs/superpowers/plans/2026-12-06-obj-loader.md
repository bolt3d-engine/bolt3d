# Wavefront OBJ Loader Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `LoadMesh` and `LoadAnimMesh` load `.obj` files (with their `.mtl` materials) as a Bolt addition, the right way round, robust to damaged files.

**Architecture:** A new `IModelFormat` (`LoaderObj`) in the scene layer, registered by extension in `ModelLoader.Formats`, reads the text line by line into one child model per object through `MeshBuilder`; a small `.mtl` reader (`ObjMaterials`) makes brushes. Axes come from a new default loader matrix for `"obj"` (Z mirrored); skipped lines are reported through the world's existing warning channel (`World.Warn`), which the Blitz layer already writes to the debug log.

**Tech Stack:** C# / .NET 10, xUnit, the existing `Bolt.Scene` loader infrastructure. No new package.

**Spec:** `docs/superpowers/specs/2026-12-06-obj-loader-design.md` (approved by the owner 2026-12-06).

## Global Constraints

- Work on branch `claude/obj-loader-02d3ff` in this worktree; commit there; never merge into `main`, never push.
- Never modify, move, run or commit anything under `Original/`, `My Code/`, `External/`, `.superpowers/`; never run programs inside the corpus folder.
- No new NuGet package, no download. Fixtures are written by hand or by Blender installed at `C:\Program Files\Blender Foundation\Blender 5.0\blender.exe` (run headless: `--background --factory-startup --disable-autoexec`).
- Build: `dotnet build` with 0 warnings. Tests: `dotnet test --no-build --blame-hang --blame-hang-timeout 10m`. Tests make no sound, move no mouse pointer, inject no input.
- No "weird string constants": keywords of the format are named constants (`const string KeywordVertex = "v"` or a static class of them), not literals scattered through the code.
- Comments and docs in the project's style: plain English, full sentences, explain the why; XML summaries on every type and non-trivial member.
- Never kill or count processes by name.
- `.x`, `.3ds`, `.b3d` and `.md2` loading must not change (their tests stay green untouched).
- Spec values, verbatim: default `"obj"` loader matrix rows (1,0,0), (0,1,0), (0,0,-1); texture v -> 1 - v in both sets; ear-clipping cap 1,024 corners; shininess `average(Ks) * min(Ns, 1000) / 1000`, 0 when `illum` is 0 or 1 or `Ks` or `Ns` is missing; 512 MB cap per `.obj` and per `.mtl` (`ModelLoader.MaxFileBytes`).

## Review Focus

1. **A real exported file with Windows line ends, tabs, trailing spaces and a trailing `#` comment on a data line** (`v 1 2 3 # note`) must load as if clean. Test in Task 1.
2. **A face that names a `v` written later in the file** — indices refer only to elements read so far, so a forward reference is skipped as damage, not resolved later. Test in Task 4.
3. **A file whose objects each use only part of the global vertex list** must give each child only its own vertices (no unused vertex copied into every object). Test in Task 1.
4. **A model whose texture name has spaces or a Windows path (`map_Kd textures\My Wood.png`)** is found beside the model on Windows and on Linux/macOS. Test in Task 3.
5. **`LoaderMatrix "obj"` set by the program to the identity** gives a model that is mirrored relative to the default but not inside out (winding follows the matrix, not a hard-coded flip). Test in Task 2.

## File Structure

| File | Responsibility |
|------|----------------|
| `src/Bolt/Scene/Loading/ObjText.cs` (create) | Decoding (UTF-8, else Latin-1, BOM), logical lines (LF/CRLF/CR, `\` continuation, `#` comments) with line numbers, field splitting, finite float and int parsing |
| `src/Bolt/Scene/Loading/LoaderObj.cs` (create) | The `IModelFormat`: statements to objects, corners, triangulation, normals, vertex sharing, `MeshBuilder`, warning |
| `src/Bolt/Scene/Loading/ObjPolygon.cs` (create) | Face normal (Newell) and ear clipping with the fan fallback |
| `src/Bolt/Scene/Loading/ObjMaterials.cs` (create) | `.mtl` reading into brushes; shininess rule; texture options skipping |
| `src/Bolt/Scene/Loading/ModelLoader.cs` (modify) | `["obj"] = new LoaderObj()`; `ModelReadContext.LoadTexture` gains an optional folder; summaries list `.obj` |
| `src/Bolt/Scene/World.cs` (modify) | default `"obj"` loader matrix |
| `src/Bolt.Blitz/Runtime/Commands/LoadingCommands.cs` (modify) | summary lists `.obj` (no code change: `World.Warning` is already wired to `WarnOnce`) |
| `tests/Bolt.Tests/Scene/Loading/LoaderObjTests.cs` (create) | Reader tests, axes, materials, damage |
| `tests/Bolt.Tests/Scene/Loading/ObjPolygonTests.cs` (create) | Triangulation unit tests |
| `tests/Bolt.Tests/Scene/Loading/Exported/obj/` (create) | `two_materials.obj`, `two_materials.mtl`, `fixture_checker.png` exported by Blender |
| `tools/BlenderExport/test_fixtures.py` (modify) | also exports the two-material box as OBJ into `<out>/obj/` |
| `tests/Bolt.Tests/Scene/Loading/BlenderExportTests.cs` (modify) | the `.obj` and `.b3d` routes agree |
| `tests/Bolt.Blitz.SmokeTests/World3DLoadingTests.cs` (modify) | Blitz programs over `.obj` |
| `tests/Bolt.Blitz.SmokeTests/EffectScenes/objmodel.bb` + `.obj` + `.mtl` + `.bmp` (create) | the picture scene |
| `docs/blitz-differences.md`, `README.md`, `docs/reports/obj-loader.md` | documents |

## Decisions this plan adds to the spec (planner's calls)

- **Warning channel.** The spec proposed a new `ModelLoader.Warning`. `World.Warn(key, text)` already exists and `Blitz3DState.Open` already subscribes `WarnOnce` to `World.Warning`, so the loader uses `context.World.Warn` instead: same behaviour (debug mode, once per key), no new API. Key: `"obj " + full path`. Text: `` `{command} "{file name}": {n} line(s) skipped; line {k}: {reason}` `` where command is `LoadMesh` or `LoadAnimMesh`, carried by a new `ModelReadContext.Command` (string, set by `ModelLoader.Load` / `LoadAnimated` through `Read`'s new optional parameter, default `"LoadMesh"`).
- **`.mtl` lookup**: file name alone in the model's folder, then as written relative to the model's folder, then as written relative to the current directory; a network name only the first. Through `ModelLoader.ReadFile`.
- **Repeated `newmtl` name**: the later definition replaces the earlier for `usemtl` lines that follow.
- **Alpha** from `d`/`Tr` clamped to 0..1.
- **Computed smooth normals** sum by position index (not by position value) within the object and group.
- **Given `vn`** go through the inverse transpose of the loader matrix's 3x3, then unit length.
- **Ear clipping budget**: besides the 1,024-corner cap, ear clipping gives up (fan) after `4 * n * n` point-in-triangle tests, so no polygon takes more than a few milliseconds.
- **Vertex sharing key**: (position index, vt index or -1, vn index or -1, smoothing group, face number when the normal is the face's own) — so flat-shaded faces never share a vertex with a neighbour.
- **`LoadHints.AnimationOnly`** (`LoadAnimSeq`): an empty unnamed root, the file not parsed.

---

### Task 1: Text reading and triangle geometry

**Files:**
- Create: `src/Bolt/Scene/Loading/ObjText.cs`, `src/Bolt/Scene/Loading/LoaderObj.cs`
- Modify: `src/Bolt/Scene/Loading/ModelLoader.cs` (register `"obj"`; add `Command` to `ModelReadContext`), `src/Bolt/Scene/World.cs` (default matrix). `LoadAnimSeq` (`EntityAnimation.cs:121`) reads with `AnimationOnly`, which the OBJ loader answers without parsing, so it needs no command name.
- Test: `tests/Bolt.Tests/Scene/Loading/LoaderObjTests.cs`

**Interfaces:**
- Produces:
  - `internal readonly record struct ObjLine(int Number, string Keyword, string[] Fields)`;
    `internal static class ObjText { static string Decode(byte[] data); static IEnumerable<ObjLine> Lines(string text); static bool TryFloat(string s, out float value) /* finite only, invariant */; static bool TryIndex(string s, out long value); }`
  - `internal sealed class LoaderObj : IModelFormat` with `public Model? Read(ModelReadContext context)`.
  - `ModelReadContext.Command` (`string`, default `"LoadMesh"`), a new optional constructor parameter.
  - Inside `LoaderObj`, a `Reading` class (as `Loader3ds.Reading`) with `void Skip(int line, string reason)` that counts skipped lines and keeps the first; Task 4 turns it into the warning.
  - World default: `["obj"] = new BTransform(new BMatrix(new BVector(1,0,0), new BVector(0,1,0), new BVector(0,0,-1)))`.

- [ ] **Step 1: Write the failing tests** (`LoaderObjTests`, a `World` per test, files written to a temp folder by a helper `string Write(string name, string text)`, loads via `ModelLoader.Load`/`LoadAnimated`, `using var failures = new LoaderFailures();` and `failures.AssertNone()` in every test):

```csharp
[Fact] void A_triangle_loads_with_Z_mirrored_and_its_corners_reversed()
// "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n" -> one surface, 3 vertices, 1 triangle;
// the coordinates are (0,0,0),(1,0,0),(0,1,0) with z negated (all 0 here: use v ... 2 for z and expect -2);
// triangle corners in the order file 1,3,2.
[Theory] [InlineData("f 1 2 3")] [InlineData("f 1/1 2/2 3/3")] [InlineData("f 1//1 2//1 3//1")] [InlineData("f 1/1/1 2/2/1 3/3/1")]
void Every_corner_form_gives_the_same_triangle(string face)   // 3 vt and 1 vn defined; same coords each time
[Fact] void Texture_v_is_flipped_in_both_sets()                 // vt 0.25 0.75 -> (0.25, 0.25) in set 0 and set 1
[Fact] void Negative_indices_count_back_from_the_newest()       // "f -3 -2 -1" after 3 v equals "f 1 2 3"
[Fact] void A_given_normal_is_used_through_the_loader_matrix()  // vn 0 0 1 -> normal (0,0,-1)
[Fact] void Objects_become_named_children_in_file_order()       // o A ... o B ... via LoadAnimated: root unnamed, children "A","B"
[Fact] void G_starts_objects_only_in_a_file_without_o()         // file1: g only -> 2 children; file2: o X, g a, g b -> 1 child "X"
[Fact] void Faces_before_any_object_go_into_an_unnamed_child()
[Fact] void An_object_without_triangles_makes_no_child()
[Fact] void Each_object_gets_only_the_vertices_it_uses()         // Review Focus 3: 2 objects over 6 shared-numbered v: 3 vertices each
[Fact] void Corners_with_the_same_indices_share_one_vertex()     // a quad as two triangle faces "f 1 2 3","f 1 3 4" -> 4 vertices
[Fact] void LoadMesh_merges_the_objects_into_one_model()        // two objects -> one model, 6 vertices
[Fact] void Comments_tabs_CRLF_CR_continuations_and_a_BOM_are_read() // Review Focus 1: "\uFEFFv\t0 0 0 # c\r\nv 1 0 \\\r\n0\rv 0 1 0  \r\nf 1 2 3" -> 1 triangle
[Fact] void A_Latin1_object_name_is_read()                      // bytes "o caf\xE9" -> name "café"
[Fact] void Unknown_keywords_are_ignored()                      // vp, l, p, cstype, curv lines in a valid file: still 1 triangle, no warning
[Fact] void LoadAnimSeq_with_an_obj_adds_nothing()               // entity with an animation: AnimSeqCount unchanged
[Fact] void The_default_obj_loader_matrix_mirrors_Z()           // World.GetLoaderMatrix("obj") rows as in Global Constraints
```

- [ ] **Step 2: Run them to see them fail.** Run: `dotnet test tests/Bolt.Tests --filter "FullyQualifiedName~LoaderObjTests"`. Expected: build errors / failures (no `.obj` format).
- [ ] **Step 3: Implement.** `ObjText.Decode`: strict UTF-8 (`new UTF8Encoding(false, true)`) after skipping a BOM, on `DecoderFallbackException` Latin-1. `Lines` joins a line ending in `\` with the next, cuts at `#`, splits at spaces and tabs, skips empty lines; the line number is the first physical line's. `LoaderObj.Read`: `AnimationOnly` -> `context.CreateModel()` and return. Otherwise statements in order; `v`/`vt`/`vn` append to file-wide lists (a skipped one appends a placeholder that marks it unusable: later references to it skip the face); `f` corners resolved now (positive 1-based, negative relative to the current count; 0 or out of range -> skip the face); positions and normals through `context.Conversion` (normals by the inverse transpose) when it is not the identity, and each face's corners reversed when its determinant is negative (decided as `Loader3ds` decides `_flipTris`). In this task a face larger than a triangle is cut as a fan (Task 2 replaces it) and corners without `vn` get `MeshOps.UpdateNormals`-style smooth normals per object (Task 2 replaces it). One `MeshBuilder` per object; `End` into a child model made by `context.CreateModel(root)`, named. Return null when no child was made.
- [ ] **Step 4: Run the tests to see them pass**, then `dotnet build` (0 warnings) and the whole `Bolt.Tests` loading folder: `dotnet test tests/Bolt.Tests --filter "FullyQualifiedName~Scene.Loading"`.
- [ ] **Step 5: Commit** — `git commit -m "OBJ loader: text reading, objects and triangle geometry"`.

### Task 2: Polygons and normals

**Files:**
- Create: `src/Bolt/Scene/Loading/ObjPolygon.cs`
- Modify: `src/Bolt/Scene/Loading/LoaderObj.cs`
- Test: `tests/Bolt.Tests/Scene/Loading/ObjPolygonTests.cs`, `LoaderObjTests.cs`

**Interfaces:**
- Consumes: Task 1's `LoaderObj` and its corner lists.
- Produces: `internal static class ObjPolygon { public const int MaxEarClipCorners = 1024; static BVector Normal(ReadOnlySpan<BVector> corners) /* Newell, sign as (v1-v0)x(v2-v0) for a triangle, not normalized */; static void Triangulate(ReadOnlySpan<BVector> corners, List<(int A, int B, int C)> into) /* indices into corners; drops triangles of area <= BGeom.Epsilon */ }`.

- [ ] **Step 1: Write the failing tests.**

```csharp
// ObjPolygonTests
[Fact] void A_triangle_is_itself()
[Fact] void A_convex_quad_gives_two_triangles_covering_its_area()          // sum of triangle areas == quad area (1e-5)
[Fact] void A_concave_L_hexagon_is_cut_inside_its_outline()               // 6 corners, 4 triangles, total area == L area, every triangle's centroid inside the L
[Fact] void A_polygon_in_any_plane_is_cut_the_same()                      // the L rotated into the XZ and a tilted plane: 4 triangles, same area
[Fact] void Corners_on_a_line_give_no_triangle()
[Fact] void A_polygon_over_the_cap_is_cut_as_a_fan()                       // 1025-corner circle: 1023 triangles, all starting at corner 0
[Fact] void A_self_crossing_outline_falls_back_to_a_fan_quickly()          // bow-tie / star: returns, < 100 ms
[Fact] void Triangles_keep_the_polygon_winding()                           // each triangle's (b-a)x(c-a) has a positive dot with Normal()
// LoaderObjTests
[Fact] void A_hand_written_cube_faces_outward()      // 8 v, 6 quad faces CCW from outside (as Blender writes), no vn:
                                                     // copy BlenderExportTests.Outwardness/FacesOutward (make them internal static in a shared place) -> passes
[Fact] void With_an_identity_loader_matrix_the_cube_is_mirrored_but_still_faces_outward() // Review Focus 5: SetLoaderMatrix("obj", Identity)
[Fact] void S_off_gives_flat_normals()               // cube with "s off": 24 vertices, each normal equals its face normal
[Fact] void S_1_gives_smooth_normals()               // cube with "s 1": 8 vertices, each normal ±(1,1,1)/√3 pointing out
[Fact] void No_s_line_gives_smooth_normals()         // as s 1
[Fact] void Two_groups_do_not_smooth_across()        // top face "s 2", rest "s 1": a top corner's normal != a side corner's at the same position
[Fact] void A_zero_vn_counts_as_absent()             // vn 0 0 0 -> computed normal, never NaN
[Fact] void No_normal_is_ever_NaN()                  // every loaded normal in all the tests above is finite (helper asserted in each)
```

- [ ] **Step 2: Run to see them fail.**
- [ ] **Step 3: Implement.** Triangulation on the face's own plane: project onto the two axes of largest extent of `Normal()`, standard ear clipping (convex corner, no other corner inside the ear), budget `4 * n * n` point tests, cap `MaxEarClipCorners`; any failure -> fan from corner 0. Face normal: `Normal()` normalized, from converted and (if mirrored) reversed corners. Smoothing state per statement: `s off`/`s 0` -> flat, `s N` -> group N, none yet -> group "default" (smooth). Computed normal per (object, group, position index) = normalized sum of the unit normals of that group's faces touching the position; a zero sum -> the face normal. Vertex key as in the planner's calls.
- [ ] **Step 4: Run to see them pass**, plus Task 1's tests.
- [ ] **Step 5: Commit** — `"OBJ loader: polygons by ear clipping, smoothing groups"`.

### Task 3: Materials

**Files:**
- Create: `src/Bolt/Scene/Loading/ObjMaterials.cs`
- Modify: `LoaderObj.cs`, `ModelLoader.cs` (`LoadTexture` optional folder)
- Test: `LoaderObjTests.cs` (region "materials")

**Interfaces:**
- Consumes: `ObjText`, `ModelReadContext`, `Reading.Skip`.
- Produces: `internal sealed class ObjMaterials { public static ObjMaterials Read(ModelReadContext context, string written, Action<int, string> skip); public Brush? Find(string name); public void FreeBrushes(); }` (brushes owned by the reading and freed at its end, as `Loader3ds` does);
  `ModelReadContext.LoadTexture(string written, TextureFlags flags = TextureFlags.None, string? writtenFrom = null)`: when `writtenFrom` is given, the name as written is tried relative to it after the model's folder and before the current directory. Existing callers unchanged.
  `internal static float ObjMaterials.Shininess(BVector? ks, float? ns, int? illum)`.

- [ ] **Step 1: Write the failing tests.**

```csharp
[Fact] void Kd_and_d_become_colour_and_alpha()            // Kd 1 0.5 0.25, d 0.5 -> brush Rgb (1,0.5,0.25), Alpha 0.5
[Fact] void Tr_is_used_only_without_d()                   // Tr 0.25 -> 0.75; "d 0.5\nTr 0.25" -> 0.5
[Fact] void Alpha_is_clamped()                            // d 1.5 -> 1, d -1 -> 0
[Fact] void A_textured_material_is_white_with_its_texture() // Kd 1 0 0 + map_Kd t.bmp -> Rgb (1,1,1), texture file name "t.bmp"
[Fact] void Map_options_are_skipped()                     // "map_Kd -s 2 2 1 -clamp on -bm 0.5 t.bmp" -> "t.bmp"
[Fact] void Map_d_of_the_same_file_loads_the_texture_with_alpha() // texture flags include Alpha (2); a different map_d file: not
[Theory] [InlineData(0.5,0.5,0.5, 250, 2, 0.125)] [InlineData(0.5,0.5,0.5, 900, 2, 0.45)] [InlineData(1,1,1, 5000, 2, 1.0)]
         [InlineData(1,1,1, 500, 1, 0.0)] [InlineData(1,1,1, 500, 0, 0.0)]
void Shininess_follows_the_rule(...)                      // plus null Ks or null Ns -> 0
[Fact] void Usemtl_splits_surfaces_by_material()          // 2 materials, 4 faces alternating -> 2 surfaces of 2 triangles
[Fact] void Faces_without_a_material_are_white()          // no usemtl / unknown name -> Rgb (1,1,1), alpha 1
[Fact] void A_missing_mtl_still_loads_the_geometry()      // mtllib none.mtl -> loads, Skip counted (checked in Task 4)
[Fact] void Mtllib_names_with_spaces_are_tried_whole_then_split() // "mtllib my mats.mtl" finds "my mats.mtl"; "mtllib a.mtl b.mtl" reads both
[Fact] void A_texture_with_spaces_and_a_Windows_path_is_found_beside_the_model() // Review Focus 4: "map_Kd textures\My Wood.bmp" with "My Wood.bmp" next to the model
[Fact] void A_texture_written_relative_to_the_mtl_folder_is_found() // model in m/, mtl in m/mats/ ("mtllib mats/a.mtl"), "map_Kd tex/t.bmp" at m/mats/tex/t.bmp
[Fact] void A_later_newmtl_of_the_same_name_replaces_the_earlier()
[Fact] void A_network_mtl_name_is_never_opened()          // "mtllib \\\\server\\share\\a.mtl": loads geometry, nothing opened (no exception, quick)
```
Write the test textures as tiny BMPs from the test (a helper writing a 2x2 24-bit BMP).

- [ ] **Step 2: Run to see them fail.**
- [ ] **Step 3: Implement** the table of the spec's "Materials" section and the planner's calls above; texture flags 0 (plus `TextureFlags.Alpha` for the `map_d` rule), so the world's filters add colour and mipmap as for the other loaders. Ignored statements need no code beyond the default branch.
- [ ] **Step 4: Run to see them pass**, plus Tasks 1-2.
- [ ] **Step 5: Commit** — `"OBJ loader: .mtl materials"`.

### Task 4: Damaged files and the warning

**Files:**
- Modify: `LoaderObj.cs`, `ModelLoader.cs` (`Command` set by `Load`/`LoadAnimated`)
- Test: `LoaderObjTests.cs` (region "damage")

**Interfaces:**
- Consumes: `Reading.Skip`, `context.World.Warn(string key, string text)` (exists, `World.cs:220`), `World.Warning` event.
- Produces: the warning text and key of the planner's calls.

- [ ] **Step 1: Write the failing tests** (each also asserts `failures.AssertNone()` and finishes within 1 s by `Stopwatch`; the warning captured by subscribing to `world.Warning`):

```csharp
[Fact] void A_face_naming_a_missing_position_is_skipped_and_warned()
// 3 v, "f 1 2 3", "f 1 2 99" -> 1 triangle; warning == "LoadMesh \"w.obj\": 1 line skipped; line 5: the face names position 99 of 3"
[Fact] void A_forward_reference_is_damage()               // Review Focus 2: "f 1 2 3" before the 3rd v: skipped, warned
[Fact] void Index_zero_and_huge_indices_are_skipped()     // "f 0 1 2", "f 1 2 1000000000000"
[Fact] void A_bad_number_skips_its_line_but_keeps_the_numbering() // "v 1 x 0" as v 2: "f 1 3 4" loads, "f 1 2 3" skipped
[Fact] void NaN_and_infinity_are_bad_numbers()            // "v nan 0 0", "v 1e39 0 0"
[Fact] void A_face_of_fewer_than_three_corners_is_skipped()
[Fact] void A_vt_or_vn_that_does_not_exist_is_ignored_for_its_corner() // loads, not warned
[Fact] void The_warning_counts_lines_and_names_the_first()  // 3 bad lines -> "3 lines skipped; line 4: ..."
[Fact] void The_warning_names_LoadAnimMesh_when_loaded_as_a_tree()
[Fact] void A_file_without_triangles_gives_null()          // empty, positions only, binary rubbish (random bytes, fixed seed), a .obj that is really a PNG
[Fact] void A_file_cut_in_the_middle_of_a_line_loads_what_was_whole()
[Fact] void A_face_of_100000_corners_loads_quickly()       // a circle: < 1 s
[Fact] void Five_megabytes_of_faces_without_positions_give_null_quickly()
[Fact] void An_mtl_that_is_an_obj_file_loads_no_material()  // mtllib names the model itself: geometry loads, faces white
```

- [ ] **Step 2: Run to see them fail.**
- [ ] **Step 3: Implement**: reasons as short lower-case phrases (`the face names position {i} of {n}`, `the face has fewer than 3 corners`, `the number "{field}" cannot be read`, `the .mtl file "{name}" cannot be read`, `the material "{name}" is not defined`); count lines, keep the first; at the end of a successful read, if any, `context.World.Warn("obj " + full path, text)` with `1 line`/`n lines`. Reasons are format strings held as constants.
- [ ] **Step 4: Run to see them pass**, plus Tasks 1-3.
- [ ] **Step 5: Commit** — `"OBJ loader: damaged files load what is valid, with one warning"`.

### Task 5: The same box from Blender by both routes; Blitz programs

**Files:**
- Modify: `tools/BlenderExport/test_fixtures.py`, `tests/Bolt.Tests/Scene/Loading/BlenderExportTests.cs`, `tests/Bolt.Blitz.SmokeTests/World3DLoadingTests.cs`
- Create: `tests/Bolt.Tests/Scene/Loading/Exported/obj/two_materials.obj`, `.mtl`, `fixture_checker.png` (made by the script, committed)

**Interfaces:**
- Consumes: everything above; `GraphicsRun.RunWith`, the `Console.SetError` capture pattern at `World3DLoadingTests.cs:360-381`.

- [ ] **Step 1: Export.** Extend `test_fixtures.py`: after its `.b3d` exports, save the checker image as `<out>/obj/fixture_checker.png` and export only the two-material box with `bpy.ops.wm.obj_export(filepath=<out>/obj/two_materials.obj, export_selected_objects=True)` and default axes. Run Blender into a scratch folder; copy only the three `obj/` files into `Exported/obj/`. The committed `.b3d` files must not change (`git diff --stat tests/Bolt.Tests/Scene/Loading/Exported/*.b3d` empty); if the script's `.b3d` output differs, do not commit it. Confirm the `.mtl` has `map_Kd fixture_checker.png` and a red `Kd` for "red".
- [ ] **Step 2: Write the failing tests.**

```csharp
// BlenderExportTests
[Fact] void The_two_material_box_from_obj_matches_its_b3d()
// LoadMesh of Exported/two_materials.b3d and Exported/obj/two_materials.obj: equal Bounds (1e-4); both FacesOutward(centre);
// same CountSurfaces; for each surface pair matched by texture file name (or colour): the same set of (position, uv) rounded to 1e-4.
// Shininess is not compared (spec, test 3).
// World3DLoadingTests (a temp folder with a small cube .obj/.mtl/.bmp)
[Fact] void LoadMesh_and_LoadAnimMesh_read_an_obj()   // Print CountSurfaces, CountChildren, EntityName$(GetChild(m,1)), CountVertices, the brush texture name (GetBrushTexture/TextureName$), alpha via GetEntityBrush... as available
[Fact] void LoaderMatrix_obj_changes_the_obj_loader() // LoaderMatrix "obj",1,0,0,0,1,0,0,0,1 -> VertexZ sign flips
[Fact] void A_damaged_obj_writes_one_debug_warning()  // debug run: stderr == "LoadMesh \"bad.obj\": 1 line skipped; line 4: ...\n"; release run: nothing
[Fact] void An_obj_without_faces_gives_0()
```

- [ ] **Step 3: Run them**; they should pass with Tasks 1-4 done (if not, fix the loader, not the test). `Bolt.Blitz.SmokeTests` needs the GPU collection; run with `--filter "FullyQualifiedName~World3DLoadingTests"`.
- [ ] **Step 4: Commit** — `"OBJ loader: Blender round trip and Blitz programs"`.

### Task 6: Picture scene and documents

**Files:**
- Create: `tests/Bolt.Blitz.SmokeTests/EffectScenes/objmodel.bb`, `objmodel.obj`, `objmodel.mtl`, `objmodel.bmp`, the baseline `EffectScenes/Baselines/objmodel.png` (recorded)
- Modify: `tests/Bolt.Blitz.SmokeTests/World3DEffectSceneTests.cs` (one pixel test), `docs/blitz-differences.md`, `README.md`, summaries of `ModelLoader` and `LoadingCommands`, any `docs/help` page that lists model formats (`grep -ril "\.3ds" docs/help`)

- [ ] **Step 1: The model.** `objmodel.obj`: an L-shaped prism (front and back faces are concave hexagons written as one `f` each, sides as quads, written counter-clockwise from outside as Blender writes them), front face textured over the whole L's bounding box; `objmodel.bmp` 64x64 in four quadrants: top-left red, top-right green, bottom-left blue, bottom-right white. The scene follows the scene rules (`Graphics3D 320,240,0,2` first, `End` last, no clock or random), camera at (0,0,-4) looking +Z, one light, the model at the origin unturned, `RenderWorld`, `End`.
- [ ] **Step 2: Write the failing test.**

```csharp
[Fact] void The_obj_scene_is_neither_mirrored_nor_upside_down()
// Picture(objmodel.bb): the pixel over the L's upper-left part is mostly red (R > 2*G, R > 2*B);
// over its lower-left part mostly blue; over the empty upper-right notch of the L it is the background colour.
// (A missing Z mirror swaps left and right; a missing v flip swaps red and blue.)
```
- [ ] **Step 3: Record the baseline** (`BOLT_RECORD_BASELINES=1` for this scene only), look at the picture, then run without recording: `The_scene_looks_as_recorded(objmodel)` and the new test pass.
- [ ] **Step 4: Documents.** `docs/blitz-differences.md`: under "Commands Blitz3D does not have" a new `### Model formats Blitz3D does not read` with an `.obj` entry (what is read; what is ignored — the spec's non-goals and the `.mtl` table's "everything else"; the axes and `LoaderMatrix "obj"`; normals rule; the debug warning text; real Blitz3D's `LoadMesh` returns 0 for it), written so BSP and glTF can add sibling entries; one sentence in "Loaded models" pointing there. `README.md`: both places that list formats. Summaries of `ModelLoader` and `LoadingCommands`.
- [ ] **Step 5: Commit** — `"OBJ loader: picture scene and documents"`.

### Final (the controller, after the final whole-branch review)

- [ ] `dotnet build` (0 warnings), then `dotnet test --no-build --blame-hang --blame-hang-timeout 10m`, all green.
- [ ] `docs/reports/obj-loader.md`: what was built; the axis evidence (the Blender cube's `.obj` lines); the picture (copied to `docs/reports/obj-loader/objmodel.png`); test counts; what is ignored; the planner's calls; anything left open. Commit `"OBJ loader: report"`.

## Not in this plan

Writing OBJ; curves, points, lines; vertex colours; maps other than `map_Kd`/`map_d`; PBR; any change to other formats; `LoadAnimSeq` reading anything from `.obj`.
