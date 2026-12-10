# Loading Wavefront OBJ models

Date: 2026-12-06. Status: Approved by the owner on 2026-12-06.

One of three new model formats the owner decided on 2026-12-06 (OBJ here; Quake 3 BSP and glTF each in their own
session and design).

## Intent

`LoadMesh` and `LoadAnimMesh` read only Blitz3D's formats (`.x`, `.3ds`, `.b3d`), so a model made today has to go
through our Blender exporter. OBJ is the format every modelling tool and every free-model site can give. With it a
Blitz programmer can use such a model directly: `LoadMesh("chair.obj")` gives the chair, textured, the right way
round. Real Blitz3D cannot load OBJ, so this is a Bolt addition and there is nothing to compare against except the
model's source: a model exported from Blender must look in Bolt as it looks in Blender.

## Goals

1. `LoadMesh` loads an `.obj` file as one mesh; `LoadAnimMesh` loads it as a tree (one child per object of the
   file) without animation.
2. Geometry: `v`, `vt`, `vn`, `f` with triangles, quads and polygons of any size, negative (relative) indices, and
   the four corner forms `v`, `v/vt`, `v//vn`, `v/vt/vn`; `o` and `g`; `usemtl`; `mtllib`; `s`.
3. Materials from the `.mtl` file: colour, alpha, the colour texture, shininess.
4. The model is not mirrored, not inside out, and its texture is not upside down.
5. A damaged file never crashes or hangs: what is valid loads, and a debug warning says what was skipped.
6. No library and no new dependency.

## Non-goals

- Writing OBJ files.
- Curves and surfaces (`vp`, `cstype`, `curv`, `surf` and the like), points (`p`) and lines (`l`).
- The material maps Blitz brushes have no place for: `map_Ks`, `map_Ka`, `map_Bump`/`bump`, `map_Ns`, `disp`,
  `refl`, and the PBR extension (`Pr`, `Pm`, `map_Pr` ...). Milestone 5's normal and specular maps stay something the
  program sets with Bolt's commands after loading.
- Vertex colours (the unofficial `v x y z r g b`): the extra numbers are ignored.

## Anti-goals

- A model that looks right only after the programmer adds `LoaderMatrix` or `FlipMesh`.
- A file that takes minutes or gigabytes because one line claims something huge.
- Any change to how `.x`, `.3ds`, `.b3d` or `.md2` files load.

## What the code looks like today

`ModelLoader` (`src/Bolt/Scene/Loading/ModelLoader.cs`) picks an `IModelFormat` by the file's lower-case extension,
reads the whole file (512 MB cap) and hands the format a `ModelReadContext`: the bytes, the loader matrix of the
extension (`World.LoaderTransform`), the hints, `CreateModel` and `LoadTexture`. The format returns an unnamed root
model with its nodes below, or null. `LoadMesh` then merges the tree into one model (`MeshCollapse`); `LoadAnimMesh`
keeps it. Formats build meshes with `MeshBuilder` (vertices, then triangles each with a brush; one surface per brush
that draws differently). A format's own bug is caught by `ModelLoader.Read` and reported through
`ModelLoader.UnexpectedFailure`, which the Blitz layer turns into a debug warning.

Blitz3D's front side of a triangle is the clockwise one seen from outside ((v1-v0) x (v2-v0) points out), +Z goes into
the screen, and texture v runs down from the top of the picture.

## Evidence for the axes

Blender 5.0 (the version installed here; the committed `.b3d` fixtures were made with 5.3), factory settings, default cube moved and scaled to span Blender x 1..5, y 0..2, z 0..1, exported with
`bpy.ops.wm.obj_export` and its defaults (forward -Z, up Y). The file has x 1..5, y 0..1, z -2..0, faces
counter-clockwise seen from outside, and `vt` with v upward. So an OBJ point (X, Y, Z) is Blender's (X, -Z, Y).

Our own B3D exporter (`tools/BlenderExport/export_b3d.py`, whose results the owner has seen on the island) turns
Blender's (x, y, z) into Blitz's (x, z, y), reverses each triangle and writes v as 1 - v. Putting the two together:

- OBJ (X, Y, Z) becomes Blitz (X, Y, -Z);
- each face's corners are taken in the opposite order;
- `vt` (u, v) becomes (u, 1 - v).

This is also what other left-handed engines do with OBJ. The 3ds loader already does the same kind of thing (a
mirroring loader matrix reverses the triangles).

## Approaches

**A. A loader of our own in the scene layer, like `Loader3ds` (chosen).** One `IModelFormat` plus a small `.mtl`
reader, a line in `ModelLoader.Formats`, a default loader matrix for `"obj"`. Everything else (collapse, textures,
handles, error handling in the Blitz layer) is reused. It is the shape the task asks for and the format is plain
text.

**B. A two-step design: parse the file into a neutral description (positions, faces, materials), then a shared
"description to model" step that BSP and glTF could also use.** Tempting with two more formats coming, but
`MeshBuilder` and `ModelReadContext` already are that shared step, and BSP and glTF need things OBJ has not
(lightmaps, node trees, skins). Dropped: it would be designing for the other two sessions without their facts.

**C. A library (Assimp or a managed OBJ reader).** Ruled out by the owner on 2026-11-27 and again in this task.

## Design

### Files

| File | What it is |
|------|------------|
| `src/Bolt/Scene/Loading/LoaderObj.cs` | the `.obj` reader: lines to child models through `MeshBuilder` |
| `src/Bolt/Scene/Loading/ObjMaterials.cs` | the `.mtl` reader: names to brushes |
| `src/Bolt/Scene/Loading/ObjText.cs` | shared line reading: decoding, line splitting, numbers (only if both readers need it) |
| `src/Bolt/Scene/Loading/ModelLoader.cs` | `["obj"] = new LoaderObj()`; a warning report next to `UnexpectedFailure` |
| `src/Bolt/Scene/World.cs` | the default loader matrix of `"obj"` |
| `src/Bolt.Blitz/Runtime/Commands/LoadingCommands.cs` | writes the loader's warning to the debug log |

### Coordinates

`World` gets a third default loader matrix: `"obj"` mirrors Z (rows (1,0,0), (0,1,0), (0,0,-1)). The loader puts
positions and normals through the context's matrix and, when the matrix mirrors, reverses each triangle, exactly as
`Loader3ds` decides it. So `LoaderMatrix "obj", ...` works for OBJ as it does for `.3ds`, and a program with a file
from a Z-up tool can say so. `Graphics3D` resets it with the others. Texture coordinates become (u, 1 - v) in both
coordinate sets; a third `vt` number is ignored.

### The tree

- An unnamed root. Under it one child model per object, named as the file names it, in file order.
- An `o` line starts a new object. A `g` line starts a new object only in a file that has had no `o` line so far
  (many tools write only `g`; Blender writes `o`, and its `g` lines are then just labels). The name is the rest of
  the line.
- Faces before the first `o` or `g` go into an unnamed child. An object that ends with no triangle makes no child.
- `v`, `vt` and `vn` are numbered over the whole file, as the format says, whatever object they stand in.
- `LoadAnimMesh` returns this tree with no animation (so `Animate` on it reports "Entity has no animation", as on
  any model without one). `LoadMesh` merges it. `LoadAnimSeq` with an `.obj` adds nothing and returns the unchanged
  number.

### Faces

- A corner is `v`, `v/vt`, `v//vn` or `v/vt/vn`. A positive index counts from 1; a negative one counts back from
  the last element read so far (-1 is the newest).
- A face with a corner that cannot be read, or that names a position that does not exist, is skipped whole and
  counted for the warning. A `vt` or `vn` index that does not exist is treated as absent for that corner.
- Triangles are used as they are. Larger faces are cut into triangles by ear clipping on the face's own plane, so a
  concave quad or polygon (Blender exports them uncut by default) comes out right. A face of more than 1,024 corners,
  or one ear clipping cannot finish (corners on a line, a self-crossing outline), is cut as a fan from its first
  corner. Triangles without area are dropped.
- Vertices are shared: two corners with the same position, texture coordinate and normal become one vertex of the
  object.

### Normals

- A corner with a `vn` uses it (through the matrix, made unit length). A `vn` of length 0 counts as absent.
- A corner without one gets a computed normal, from the triangles' facing:
  - after `s off` or `s 0`: the face's own normal (flat shading);
  - after `s N`: the sum of the unit normals of the faces of group N that touch that position, made unit length;
  - in a file part with no `s` line yet: smooth, as if one group (builder's note: the format's default is "off", but
    every other loader of ours smooths a mesh without normals, as Blitz3D's `UpdateNormals` does, and a ball that
    comes out faceted would surprise more than a cube that comes out rounded. My call.)
- Normals are never left NaN: a corner whose computed sum is zero gets the face's normal, and a face without area
  has been dropped already.

### Materials

`mtllib` names one or more `.mtl` files. Each is looked for the way textures are: by file name alone in the model's
folder, then as written. A name with spaces is tried whole first, then split at spaces. A network name is never
opened. A missing or unreadable `.mtl` is counted for the warning and the load goes on.

| In the `.mtl` | Becomes |
|---------------|---------|
| `newmtl name` | a brush; `usemtl name` gives it to the faces that follow |
| `Kd r g b` | the brush colour. With a `map_Kd` the colour is white, as Blitz3D's own loaders do, whatever `Kd` says (tools disagree on whether `Kd` tints the texture; Blender writes no `Kd` at all for a textured material) |
| `d a` | the brush alpha. `Tr t` is alpha 1 - t, used only when the material has no `d` |
| `map_Kd [options] file` | the texture of layer 0, found as the other loaders find textures (below). Options (`-s`, `-o`, `-clamp` ...) are skipped with their arguments |
| `map_d file` | when it names the same file as `map_Kd`, the texture is loaded with its alpha channel (texture flag 2). Otherwise ignored |
| `Ks r g b`, `Ns n`, `illum i` | shininess (below) |
| everything else | ignored: `Ka`, `Ke`, `Ni`, `Tf`, the other maps, the PBR extension |

**Shininess.** A Blitz brush has one number, 0 to 1, for how strong the highlight is, and no number for how tight.
`shininess = average(Ks) * min(Ns, 1000) / 1000`, and 0 when `illum` is 0 or 1 (the format's "no highlight") or when
`Ks` or `Ns` is missing. Blender's default material (`Ks 0.5`, `Ns 250`) comes out as 0.125, a soft highlight, and a
polished one (`Ns 900`) as 0.45. My call, and the least certain line of this design: the alternatives are `Ks` alone
(every default Blender model then shines at 0.5, which is a lot for Blitz) or no shininess from files at all.

**Faces without a material** (no `usemtl`, or a name no `.mtl` defines) get a plain white brush. An unknown name is
counted for the warning.

**Textures** go through `ModelReadContext.LoadTexture` (given one more optional folder to try, the `.mtl` file's), so the world's texture filters, the power-of-two option and
the network-name rule apply as for the other formats. The search order is: the file name alone in the model's
folder; then the name as written, from the `.mtl` file's folder; then as written from the program's current folder. A
texture that is not found keeps its name and draws white, as with the other loaders.

### Reading text

- The file is read as UTF-8; if it is not valid UTF-8, as Latin-1. A byte-order mark is skipped.
- Lines end with LF, CR LF or CR. A backslash at the end of a line joins the next line. A line starting with `#` is a
  comment; on other lines `#` starts a comment, except in names (`o`, `g`, `usemtl`, `mtllib`, `newmtl`, `map_Kd`,
  `map_d`), where it is part of the name (owner's decision after the build, 2026-12-06: 3ds Max writes
  `Material #25`).
  Keywords are matched exactly (lower case), fields are split at spaces and tabs.
- Numbers are read with the invariant culture (a dot, optional exponent). A number that is not finite makes its line
  unreadable.
- An unreadable line of a kind we use (`v`, `vt`, `vn`, `f`) is skipped and counted. A `v` line that is skipped still
  takes its number, as a position nothing may use, so the faces after it keep pointing at the right positions (the
  same for `vt` and `vn`). Lines of kinds we do not use are skipped silently.

### Damaged and hostile files

- The load gives 0 only when the file has no face that makes a triangle (an empty file, a text file that is not an
  OBJ, a file of positions only). Everything else loads what is valid.
- When anything was skipped, the load reports one line: how many lines were skipped and the first one with its line
  number and reason, for example `LoadMesh "chair.obj": 3 lines skipped; line 17: the face names position 99 of 8`.
  The scene layer reports it through a new `ModelLoader.Warning` (a per-flow callback like `UnexpectedFailure`);
  the Blitz layer writes it to the debug log in debug mode, once per command and file per run, and the program goes
  on.
- Nothing is sized by what the file claims: every list grows with the lines actually read, ear clipping is capped
  (above), and there is no recursion. The 512 MB file cap applies to the `.obj` and to each `.mtl`.
- A bug in the loader is still caught by `ModelLoader.Read` and gives 0 with the existing debug warning.

## Tests

1. **Reader tests** (`tests/Bolt.Tests/Scene/Loading/LoaderObjTests.cs`, files written by the tests or small
   committed fixtures in `Scene/Loading/Obj/`): each corner form; negative indices; a quad, a convex and a concave
   polygon (the concave one checked by area and by no triangle outside the outline); `o` and `g` trees and names;
   `usemtl` giving surfaces; each material rule of the table; `s off`, `s 1` and no `s`; given normals kept;
   CR LF, CR, continuation lines, comments, tabs, a BOM, Latin-1 names.
2. **The right way round**: a cube written by hand is loaded and must face outward by winding and by normals (the
   check `BlenderExportTests` already has), with +Z of the file at -Z of the model.
3. **The same model by both routes**: `tools/BlenderExport/test_fixtures.py` also exports its two-material box as
   `.obj` (committed next to the `.b3d` files, with its checker saved as a real PNG so Blender writes `map_Kd`); the
   test requires the same bounds, the same outward facing, the same material split, the same texture name and the
   same texture coordinate at each corner position as the `.b3d` of that box. Shininess is not compared: the B3D
   exporter always writes 0, the `.mtl` route gives Blender's default 0.125 (my call: the routes may differ there).
4. **Damage**: truncated in the middle of a line, binary rubbish, a face naming position 0 and position 10^12, a
   line of 100,000 corners, a 5 MB file of `f` lines without positions, a missing `.mtl`, an `.mtl` that names
   itself as a model would. Each returns in well under a second, without `UnexpectedFailure`, with the warning text
   checked where there is one.
5. **Blitz programs** (`World3DLoadingTests`): `LoadMesh` and `LoadAnimMesh` of an `.obj` (counts, names,
   `CountSurfaces`, brush colour, alpha and texture name read back), `LoaderMatrix "obj"`, the debug warning, 0 for a
   file with no faces.
6. **Picture**: one scene in the smoke tests draws a hand-written textured model whose texture is not symmetric (so
   a mirror or an upside-down texture shows), compared with a recorded picture as the other scenes are. The picture
   goes into the report.

## Documents

- `docs/blitz-differences.md`: a new part "Model formats Blitz3D does not read" under "Commands Blitz3D does not
  have", with an `.obj` entry: what is read, what is ignored, the axes, the normals rule, the warning, and the note
  that a program using it gets 0 from `LoadMesh` on real Blitz3D. One line in "Loaded models" points to it. Written
  so the BSP and glTF sessions can add their entries beside it without editing this one.
- `README.md` (the two places that list the formats), the summaries of `ModelLoader` and `LoadingCommands`, the help
  page of `LoadMesh` if it lists formats.
- `docs/reports/obj-loader.md`: what was built, the axis evidence with the Blender output, the pictures, test
  counts, what is ignored, anything left open.

## Left to the builder

The parser's inner shape (a reading class like `Loader3ds.Reading` is the model to follow), the ear-clipping code,
how vertices are keyed for sharing, the exact wording of the reasons in the warning, and whether the two readers
share a small text helper.

## Calls I made (for the owner to check)

1. Z is mirrored through a default `LoaderMatrix "obj"`, so the programmer can change it.
2. `g` starts an object only in files without `o`.
3. A mesh part with no `s` line and no normals is smoothed.
4. A textured material is white whatever `Kd` says.
5. The shininess formula.
6. Concave polygons are cut properly (ear clipping), with a cap of 1,024 corners.
7. A damaged file loads what is valid and warns; only a file with no triangle gives 0.
8. `map_d` only switches on the texture's own alpha when it is the same file as `map_Kd`.
