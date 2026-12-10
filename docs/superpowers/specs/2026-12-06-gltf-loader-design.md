# glTF loader: design

Date: 2026-12-06. Status: **approved by the owner 2026-12-06**. Builds on `main` at `8f5debc`, on branch
`claude/gltf-loader-16d712`. Things marked **(decided)** are the owner's; **(my call)** are mine and open to
correction.

## Intent

`LoadMesh` and `LoadAnimMesh` accept glTF 2.0 files (`.gltf` and `.glb`), including skinned characters with several
animations, so a Blitz programmer can use models from today's tools (Blender, asset stores) without converting them
to `.b3d`. Real Blitz3D cannot load glTF: this is a Bolt addition with no oracle, so "correct" means "does what this
document says, and what the glTF 2.0 specification says the file looks like".

## Decisions so far

| Decision | Who |
|---|---|
| No Assimp; modern formats come through a managed glTF library (2026-11-27) | decided |
| The library is SharpGLTF; animated characters are in scope (2026-12-06) | decided |
| One second of glTF animation is 60 Blitz frames | decided |
| A material's normal map is loaded (the engine's normal-map texture role) | decided |
| A broken or unsupported file gives 0, as the other formats, with a debug-log line saying why | decided |
| Only the `SharpGLTF.Core` package; test files are written by test code and exported from the Blender already installed, so no second package and no download | my call |
| Right-handed to left-handed by negating X | my call |
| `LoaderMatrix` is ignored for glTF, as it is for `.b3d` | my call |
| The texture filters (`TextureFilter`) do not apply to glTF textures | my call |

## The package

`SharpGLTF.Core` 1.0.7 (latest release on nuget.org, checked 2026-12-06), MIT, author Vicente Penades,
<https://github.com/vpenades/SharpGLTF>. Download 1,267,048 bytes. On .NET 10 it has no further dependencies.
Referenced by `src/Bolt/Bolt.csproj` and listed in `docs/third-party.md`. `SharpGLTF.Toolkit` and
`SharpGLTF.Runtime` are not used.

## Goals

1. `LoadAnimMesh "x.glb"` gives an entity tree with the file's node names; `FindChild`, `CountChildren`,
   `GetChild` and the entity commands work on it as on a `.b3d` tree.
2. `LoadMesh "x.glb"` gives one mesh, as for the other formats.
3. Skinned meshes bend with their bones; every animation in the file is a sequence; `Animate`, `SetAnimTime`,
   `AnimLength`, `AnimSeq`, `AnimTime`, `ExtractAnimSeq`, `AddAnimSeq`, `LoadAnimSeq` and `CopyEntity` work.
4. Base colour, texture, alpha mode, double-sidedness, vertex colours and normal maps show as the file describes.
5. No file, however broken or hostile, crashes, hangs or allocates without bound: it gives 0 and a debug line.
6. Every existing test passes unchanged; a program that loads no glTF file behaves exactly as today.

## Non-goals (first version, each documented in `docs/blitz-differences.md`)

Morph targets; cameras and lights in the file (their nodes stay, as pivots); metal/roughness, emissive and
occlusion; `KHR_texture_transform`; texture formats StbImageSharp cannot decode (KTX2/Basis, WebP);
Draco and meshopt compression; more than 4 bone influences per vertex; more than 127 joints in one skin; point and
line primitives; writing glTF; sparse accessors beyond what the library resolves on its own.

## Anti-goals

- A second animation or skinning system. glTF data is converted into what the engine already runs for `.b3d`.
- Large edits to files the OBJ and BSP sessions also touch (see "Shared files").
- A loader that "works" on files written by its own test writer only (see "Tests": an independent writer).

## Approaches

**A. SharpGLTF's schema objects, mapped by our own code (chosen).** The library parses JSON and GLB, resolves
buffers, accessors and data URIs, and evaluates animation curves; our loader walks its nodes, meshes, skins and
animations and builds entities, surfaces, a `LoadedSkin` and a `LoadedAnimation`. Everything Bolt-specific
(handedness, brushes, frames, limits) is in one place and visible.

**B. SharpGLTF.Runtime's baked scene templates.** The library flattens the file into drawable instances and
evaluates skinning itself. It hides the node tree and names that `FindChild` needs and duplicates the engine's own
animator, so it works against goals 1 and 3. Dropped.

**C. Our own JSON/GLB reader, no library.** Full control, but the owner chose the library, and accessor decoding
(strides, normalised integers, sparse) is exactly the fiddly part a tested library should do. Dropped.

Within A, animation is **sampled once per frame** rather than converted key by key: the engine's keys sit on whole
frames, glTF keys at any time in seconds. Sampling the library's curve at every frame handles step, linear and
cubic-spline interpolation the same way, and between two frames 1/60 s apart the engine's own linear/slerp
interpolation is as good as exact. Converting keys one by one would have to round key times to frames (a 24
frames-per-second export lands on half frames) and could not express step or cubic spline.

## Where it lives

New files in `src/Bolt/Scene/Loading`, all named `Gltf*` (my call: flat, like the other formats):

- `GltfLoader` (`IModelFormat`): opens the file, runs the checks, builds the tree.
- `GltfMaterials`: materials and textures to brushes.
- `GltfSkins`: skins to `LoadedSkin`.
- `GltfAnimations`: animations to sampled keys.
- `GltfSpace`: the handedness conversion, in one place.
- `GltfLimits`: the named limits below.
- `GltfPrecheck`: the checks made on the raw JSON before the library opens the file.

One engine file outside the loader changes: `Entity.cs`, for the order in which a copy's animators are made (see
"Skins").

### Shared files (kept small, for easy merges with the OBJ and BSP branches)

- `ModelLoader.cs`: two entries in `Formats` (`"gltf"`, `"glb"`); a `Problem` report beside `UnexpectedFailure`
  (same per-async-flow shape) carrying a sentence about why a file was refused or what was left out;
  `ModelReadContext` gets a method that makes a texture from pixels the format decoded itself.
- `LoadedAnimation.cs`: further sequences after the first (a list of length plus keys per node), which
  `Animator(LoadedAnimation)` adds. Today a loaded animation is one sequence.
- `WorldTexture.cs` / `Texture.cs`: decoding from bytes in memory with the same size limits as from a file, and
  frames from decoded pixels without the Blitz alpha rules.
- `LoadingCommands.cs`: `Guarded` writes a `Problem` as a debug warning
  (`LoadMesh could not load "x.glb": <sentence>`).
- `Bolt.csproj`: one `PackageReference`.

The other formats do not use `Problem`; giving them reasons is not part of this work.

## Space: right-handed to left-handed

glTF: right-handed, +Y up, the model's front faces +Z, so +X is the model's left. Blitz3D: left-handed, +Y up,
entities face +Z, +X is the right. **X is negated**: up stays up, the front still faces +Z (so `MoveEntity e,0,0,1`
walks a character forward) and the model's left stays its left. Negating Z would turn every model backwards. Unity's
glTF importers, in the same left-handed space, do the same. With S = diag(-1, 1, 1):

- positions, normals, translations: x negated;
- triangle winding reversed (two corners swapped);
- rotations (x, y, z, w) become (x, -y, -z, w);
- scales unchanged;
- a matrix M (inverse bind matrices, node matrices) becomes S M S;
- texture coordinates unchanged (glTF's v runs downwards from the top, as Blitz3D's).

The OBJ session has this in the shared notes (`gltf-loader-handedness.md`) so the two formats agree.
`LoaderMatrix "gltf"` has no effect, as for `.b3d` (my call): glTF fixes its axes, and a general matrix cannot be
applied consistently to bone rotations.

## The tree

- The file's default scene (else its first scene; without scenes, every node that has no parent). Nodes outside it
  are not loaded.
- The root is an unnamed model, as for `.x`; the scene's root nodes are its children, in file order, and so on down.
- A node with a mesh is a model; any other node (joints, empties, cameras, lights) is a pivot. Names are the glTF
  node names (empty when the node has none).
- A node's translation, rotation and scale become the entity's; a node given as a matrix is decomposed (the
  specification requires such matrices to be decomposable).
- A mesh used by several nodes is built once per node.
- `LoadMesh` collapses the tree as for the other formats (`MeshCollapse`), reading no animation and attaching no
  skin; a skinned mesh comes out in its bind pose.

## Meshes

Each glTF primitive adds triangles with its material's brush through `MeshBuilder`, so primitives that draw alike
share a surface, as in the other loaders.

- Modes: triangles, triangle strips and triangle fans. Points, lines, line loops and line strips are skipped with
  a debug line; the rest of the file loads (my call).
- `POSITION` is required (a primitive without it is skipped). `NORMAL` is used when present; a mesh with a
  primitive lacking normals gets them computed as `UpdateNormals` does. `TEXCOORD_0` and `TEXCOORD_1` are the two
  coordinate sets; further sets are ignored. `COLOR_0` is the vertex colour. `JOINTS_0` / `WEIGHTS_0` are the
  bones; further sets are ignored. `TANGENT` is ignored (the engine derives the tangent frame in the shader).
- Indexed or not; any index width.
- An extension listed in `extensionsRequired` that this loader does not handle (Draco, meshopt, Basis textures,
  anything else) refuses the file, naming the extension. Extensions only "used" are ignored.

## Materials

| glTF | Bolt |
|---|---|
| no material | a default white brush |
| base colour factor, RGB | brush colour |
| base colour factor, alpha | brush alpha in `BLEND` mode; multiplied into the texture's alpha before the cutoff in `MASK` mode; ignored in `OPAQUE` mode |
| base colour texture | texture layer 0, with the material's coordinate set (0 or 1) |
| alpha mode `OPAQUE` | the texture has no alpha |
| alpha mode `BLEND` | texture flag 2 (alpha) when the image has an alpha channel |
| alpha mode `MASK` | texture flag 4 (masked), the mask taken from `alpha >= alphaCutoff` instead of from black pixels |
| double-sided | brush FX 16 |
| `COLOR_0` on the primitive | brush FX 2 (vertex colours), the base colour factor multiplied into the vertex colours; in `BLEND` mode also FX 32, with the factor's alpha multiplied into the vertex alphas |
| `KHR_materials_unlit` | brush FX 1 (full bright) |
| normal texture | a further texture layer with the normal-map role (glTF's green-up convention is the engine's); its scale factor is ignored |
| sampler wrap `CLAMP_TO_EDGE` | texture flags 16 / 32; mirrored repeat is drawn as repeat |
| sampler filters | ignored (the engine always filters linearly with mipmaps) |
| metallic, roughness, emissive, occlusion | ignored; shininess stays 0 |

Textures:

- The loader gets every image's bytes (a file beside the model, a GLB chunk or a data URI), decodes them with
  StbImageSharp from memory under the engine's existing image size limits, applies the alpha mode itself and hands
  the pixels to the engine. The Blitz file rules (alpha from brightness, black as the mask) are not applied, and
  neither are the program's texture filters: the material says exactly how the texture is drawn (my call).
- An image is decoded once per load and alpha treatment; textures are stretched to powers of two in compatibility
  mode like the other loaders' textures.
- External files are found relative to the model's folder, as the specification says. Absolute paths, network
  names, and `file:`/`http:` URIs are not opened (the existing rule that a model file must not make the host
  contact another machine).
- A texture that is missing or cannot be decoded leaves its layer without a picture and writes a debug line; the
  model still loads.
- With the "animation only" hint (`LoadAnimSeq`) no image and no geometry is read.

## Skins

A skinned mesh node gets a `LoadedSkin`, the structure `.b3d` models use, drawn by the existing bone shader:

- Bones: the model itself (bone 0), then the skin's joints in the skin's order (their pivots in the tree).
- Inverse bind: the skin's inverse bind matrices, converted (S M S); identity where the skin has none.
- Per vertex: up to four joints from `JOINTS_0` / `WEIGHTS_0`, zero weights dropped, largest first, normalised to a
  sum of 1. A vertex with no weight follows the model.
- glTF places skinned vertices by the joints alone and ignores the mesh node's own transform. To keep the engine's
  bind-pose box (culling, picks, `LoadMesh`) right wherever the mesh node sits, the vertices are stored in the
  model's own space (moved by the inverse of the node's world transform at load) and every inverse bind matrix is
  multiplied by that transform to compensate. A node whose transform cannot be inverted keeps its vertices as they
  are.
- The drawing code finds a skinned model's bones through the model's own animator. The model therefore gets an
  animator over itself and its joints that holds no keys; it exists so that `CopyEntity` copies the bone list. The
  keys are all on the tree root's animator (below).
- **Engine change for copies (my call).** `Entity.CopyTree` builds each entity's animator copy right after that
  entity's own children. In `.b3d` the bones sit under the mesh, so they are already copied; in glTF the joints are
  usually siblings of the mesh node or elsewhere in the tree, and a mesh copied before its joints would get empty
  bone slots. So the animator copies are made after the whole tree of one `CopyEntity` call is copied. For every
  existing case the result is the same (each entity is copied once per call, so its "last copy" is the same either
  way); the existing animation and copy tests must pass unchanged, and a new test copies a character whose mesh
  node comes before its joints, twice, and checks each copy bends by its own bones. This touches `Entity.cs`
  (the copy), nothing else.
- `CopyEntity` of the skinned child alone, without its joints, behaves as Blitz3D's rule for entities not copied
  with the tree: the copy's bone slots are whatever those joints' last copies were, or empty (then drawn by the
  model itself). Documented: copy the entity `LoadAnimMesh` returned.
- The skinned child reports an animation with one sequence of length 0, so `Animate child` does nothing.
  Documented.
- Limits: at most 127 joints per skin are drawn skinned (the engine's 128 matrices, one being the model). A skin
  with more loads and is drawn unskinned, as an oversized `.b3d` is today, with a debug line. A device with fewer
  vertex uniforms lowers this, as today.

## Animations

- Animation *i* of the file is sequence *i* of the entity `LoadAnimMesh` returns (the root). A file without
  animations has one sequence of length 0, as the other formats.
- Frame *f* is time *f*/60 s **(decided)**. A sequence's length is the animation's last key time times 60, rounded
  up; time starts at 0.
- For every animated node, translation, rotation and scale are sampled from the library's curve at each frame from
  0 to the length. Step, linear and cubic-spline interpolation are all honoured this way. A property whose samples
  are all equal keeps one key.
- A node that some animation of the file moves gets, in every sequence that does not animate that property, one key
  with its rest value. Otherwise switching sequences would leave it where the previous sequence put it (the Blitz3D
  animator only touches properties that have keys); glTF expects it back at rest.
- Morph-weight channels are ignored.
- `LoadAnimSeq entity, "walk.glb"` adds that file's animations as further sequences, matched by node name, through
  the existing path (`Animator.AddSeqs`, unchanged). For this read (the "animation only" hint) **every** node of
  the file gets rest-value keys for the properties an animation does not move, not only the nodes some animation
  moves: the added sequences then put a bone the walk does not animate back at rest, taking the rest pose from the
  animation file (the same rig, in the usual case). An ordinary `LoadAnimMesh` does not do this for nodes no
  animation moves, so a program stays free to place those itself (my call).
- Animate the entity `LoadAnimMesh` returned; a skinned child found with `FindChild` has only an empty sequence
  (see "Skins").

## Limits and hostile files

All named constants in `GltfLimits` (values are my calls):

| Limit | Value |
|---|---|
| model file, each external buffer or image, and their total | 512 MB (the existing `ModelLoader.MaxFileBytes`) |
| nodes | 65,536 |
| node depth | 256 (the other formats' limit) |
| vertices built, and triangles built, over the whole file (counting a mesh once per node that uses it) | 16,777,216 each |
| elements of an accessor that has no buffer behind it | 16,777,216 |
| frames of one animation | 216,000 (one hour) |
| keys over all sequences | 16,777,216 |

- **A pre-check before the library sees the file (my call).** `GltfPrecheck` finds the JSON (the whole `.gltf`, or
  the JSON chunk of a `.glb` after checking its header and chunk lengths) and reads it with the framework's own
  `System.Text.Json`: node count, the node graph (cycles, a node with two parents, depth), accessor counts,
  `extensionsRequired`. A stack overflow inside a library cannot be caught and would end the host, so the limits
  that guard against one must not depend on how the library walks the file. This is not approach C: no buffer or
  accessor is decoded here.
- The remaining counts are checked from the file's own numbers before any array of that size is asked for.
- A non-finite number in a transform, a vertex or a key refuses the file.
- Any exception the library throws while opening or reading is a file error: the load gives null and a `Problem`
  sentence. `OutOfMemoryException` goes the existing way (0 and the "out of memory" warning).
- The library is opened in its lenient validation mode (strict mode rejects many real exports over details); what
  lenient mode lets through is covered by the checks above and the catch. The builder confirms this choice against
  the malformed-file tests and may tighten it.
- Any failure leaves nothing in the world (the existing `ModelReadContext.FreeAll`).

## Tests

No oracle exists, and a reader tested only against its own writer can agree with itself on a wrong convention. So
there are two sources of files:

1. **Written by test code** (`GltfWriter` in `tests/Bolt.Tests/Scene/Loading`): JSON plus a buffer, emitted as
   `.gltf` + `.bin` + `.png`, as `.gltf` with data URIs, and as `.glb`. Precise and able to write broken files.
2. **Exported by Blender's own glTF exporter** (Blender 5.0, already installed; a script in `tools/BlenderExport`
   run headless with factory settings, as the `.b3d` fixtures were made). The exported `.glb` files are committed,
   so the tests need no Blender. This is the independent writer: a box with a texture that reads differently when
   mirrored, a small hierarchy, and a bending strip with an armature and two actions.

What is tested:

- Static textured mesh: vertices, normals, both coordinate sets, vertex colours, indices, each triangle mode; the
  brush for each row of the materials table.
- Handedness: an asymmetric shape and texture come out unmirrored from the front; triangles face outwards;
  a rotation key turns the way the file says.
- Hierarchy: names, parents, child order, local transforms; `LoadMesh` collapse equals the placed tree.
- Skin: weights, inverse binds, the stored-in-model-space rule; bone matrices at fixed frames equal positions
  computed straight from the glTF formula in the test.
- Two animations: sequence count and lengths; step, linear and cubic-spline samples; the rest-value keys;
  `ExtractAnimSeq`, `LoadAnimSeq`, `CopyEntity`.
- `.glb` with an embedded texture; data URIs; a missing texture.
- Hostile files: each limit; cycles; required unknown extension; truncated files and flipped bytes of every
  fixture (each gives a model or null, never an exception, in bounded time).
- Blitz level (`Bolt.Blitz.SmokeTests`): a program using `LoadAnimMesh`, `FindChild`, `CountChildren`, `Animate`,
  `AnimLength`, and the debug line for a broken file.
- Picture tests with baselines: the static textured model; the animated strip at fixed frames of both sequences.
  The first pictures are checked by eye against Blender's own render of the same file before they become baselines.

Optional, needs the owner's OK because it is a download: Khronos's sample `Fox.glb` (162,852 bytes, from
`github.com/KhronosGroup/glTF-Sample-Assets`, model CC0, rigging and animation CC BY 4.0), as a third-party
character with three animations. Not needed for "done".

## Documentation

`docs/blitz-differences.md` (the list of what Blitz3D does not have, and the loading section: formats, limits,
what is ignored); `docs/third-party.md`; `README.md` and the help pages wherever the supported formats are listed;
a report in `docs/reports/gltf-loader.md`.

## Left to the builder

File and class layout inside the `Gltf*` files; the exact wording of the debug lines; how `Problem` reaches
`WarnOnce`; whether sampled keys are trimmed further; the fixtures' exact shapes; where the picture tests sit among
the existing baseline suites.

## As built

Where the code differs from the text above, the code is right; its class remarks (`src/Bolt/Scene/Loading/Gltf*.cs`)
say what it does. The differences:

- **Validation mode `Skip`, not the lenient mode.** The library's `TryFix` and `Strict` modes walk the node tree by
  recursion and overflowed the stack on a chain 200,000 nodes deep in a trial; they also read every accessor in full
  before any limit is applied. The library is opened with `ValidationMode.Skip`. What validation would have caught is
  caught by the pre-check, the loader's own check of the library's node list (no recursion), the checks on each
  accessor's own numbers before its values are read, and the catch around every library call.
- **Own interpolation code.** The library's cubic-spline sampler was measured not to scale the tangents by the time
  between keys, which the specification asks for. So `STEP`, `LINEAR` and `CUBICSPLINE` are sampled by the loader's
  own code after the glTF 2.0 specification (Appendix C); the library's curve sampler is not used. The animation
  sampler's accessor numbers are read through the library's public `IReflectionObject` fields.
- **Relative frame tolerance.** A key time counts as frame n when it is within max(1e-4, n x 1e-6) frames of n, so
  that a key written as a float near n/60 s is frame n however late in the animation it is. A sequence's length is
  rounded up after that tolerance is taken off.
- **Skins: the stored mesh is the rest shape.** "Skins" says the vertices are moved by the inverse of the mesh node's
  world transform. As built, the stored mesh is the file's rest shape seen from the model: `LoadMesh` is exact for
  any file; `LoadAnimMesh` is exact when every joint the vertices use has the same rest-times-inverse-bind matrix
  (the usual case, including exports that keep a mesh scale in the inverse binds), and otherwise stores the file's
  vertices as they are, so the box is approximate, with one debug line. The drawn mesh is what the file says in
  every case.
- **Skin limits.** Up to 127 joints are drawn skinned, as designed. A skin of 128 to 254 joints loads, and its
  surfaces that use a later joint are drawn without bones; a skin of more than 254 joints (a vertex names its bone
  in a byte) loads without bones. At most 65,536 inverse bind matrices are read for one skin.
- **Winding of a skinned mesh** follows whether its bind matrices mirror (more of a surface's vertices than not), not
  the specification's literal rule on the mesh node's determinant. The two agree for usual exports.
- **Mirrored nodes.** The engine does not turn culling round for a mirrored entity, so a mesh under a node whose
  rest-pose world transform has a negative determinant is stored with its triangles reversed once more, with its
  normals signed to match, for `LoadMesh` and `LoadAnimMesh` each. `UpdateNormals` on such a mesh later lights its
  back.
- **Matrices that are not exact.** The design took node matrices to be decomposable, as the specification requires.
  Real exports break that (a scale of 0 is common), so a sheared matrix or one with an axis of length 0 loads with the
  nearest translation, rotation and scale, and one debug line.
- **The sentence cap.** At most 16 sentences about what was left out are kept and written for one file, and one
  more gives the count of the rest, so a file naming millions of missing images cannot flood the output.
- **Duplicate JSON keys** refuse the file. The library joins repeated lists, so the pre-check would see only part of
  what the library reads.
- **`LoadAnimSeq` opens no image file.** With the "animation only" hint a file that only images name is not opened,
  not merely not decoded.
- **The debug line.** One per command and file per run (`LoadMesh "x.glb": <sentence>`): the reason when the load
  gives 0, otherwise the first thing left out. Since the merge with `main` (the OBJ loader) it is raised by
  `ModelLoader.Read` through `World.Warn`, as the OBJ loader's warning is, not written by `Guarded`; every sentence
  still reaches `ModelLoader.Problem`.
- **Refused data URIs.** An undecodable or mislabelled image embedded as a data URI makes the library refuse the
  whole file when it is opened; a bad image in a file beside the model or in a `.glb` chunk only leaves that texture
  out.
- **More files changed.** Besides those named in "Where it lives", the branch changed `Animator.cs` (the further
  sequences of a `LoadedAnimation`), `EntityAnimation.cs` (a remark on when a copy's animator is made) and
  `TextureLoader.cs` (a texture from decoded pixels, counted with the others), and added `GltfNames.cs` (the glTF
  names the loader uses, as named constants).
- **Decoding per texture.** An image is decoded once per texture key (the image, its alpha treatment and its clamp
  flags), not once per image and alpha treatment; decoded pixels are not kept between textures.
- **Missing files beside the model.** A name not served is remembered, so naming it again does not touch the disk,
  and after 1,024 names not served no further file is looked for (a file already read is still given), so a file
  naming hundreds of thousands of missing images loads quickly.
