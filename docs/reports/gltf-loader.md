# Report: the glTF loader

Date: 2026-12-10. Branch `claude/gltf-loader-16d712`, from `main` at `8f5debc`. Design:
[`docs/superpowers/specs/2026-12-06-gltf-loader-design.md`](../superpowers/specs/2026-12-06-gltf-loader-design.md)
(its last section, "As built", lists where the code differs from it). Plan:
[`docs/superpowers/plans/2026-12-06-gltf-loader.md`](../superpowers/plans/2026-12-06-gltf-loader.md). User
documentation: [glTF models](../blitz-differences.md#gltf-models-gltf-and-glb) in `docs/blitz-differences.md`.

**Where it stands.** Built and committed on the branch; not merged into `main` and not pushed. `main` at `2a39301`
(the OBJ and BSP loaders among others) was merged into the branch on 2026-12-10, so the merge into `main` has no
conflict left. The open points for the
owner are at the end: [Open points](#open-points).

## The short version

- `LoadMesh`, `LoadAnimMesh` and `LoadAnimSeq` read glTF 2.0 files, `.gltf` and `.glb`. Real Blitz3D cannot read
  glTF, so this is a Bolt addition with no oracle: a file loads as the glTF 2.0 specification describes it.
- `LoadAnimMesh` gives the file's scene as an entity tree with the glTF node names. Skinned meshes bend with their
  joints through the engine's existing bone shader. Every animation of the file is a sequence, at 60 frames a second.
- Materials become brushes: base colour, its texture, the alpha modes, double-sided, vertex colours, unlit and normal
  maps.
- A broken or hostile file gives 0 quickly, leaves nothing in the world, and writes one debug line saying why.
- The independent check is Blender 5.0's own glTF exporter: the loader agreed with Blender on all three exported
  files with no loader change, and Bolt's pictures of them match Blender's renders by eye (below).

## What was built

New files in `src/Bolt/Scene/Loading`, all `internal`:

| File | Lines | What it does |
|---|---|---|
| `GltfLoader.cs` | 916 | opens the file, checks the node graph without recursion, builds the tree and the meshes |
| `GltfSkins.cs` | 583 | skins to the engine's bones (`LoadedSkin`), the stored rest shape, the winding of skinned meshes |
| `GltfAnimations.cs` | 417 | animations to sequences, sampled once per frame by the loader's own interpolation code |
| `GltfMaterials.cs` | 347 | materials and images to brushes and textures |
| `GltfPrecheck.cs` | 240 | reads the JSON with `System.Text.Json` before the library sees it: counts, node graph, required extensions |
| `GltfNames.cs` | 60 | the glTF names (attributes, extensions, the GLB header) as constants |
| `GltfLimits.cs` | 57 | the limits, as named constants |
| `GltfSpace.cs` | 46 | right-handed to left-handed: X negated, in one place |

Changes to shared files, kept small for the merges with the OBJ and BSP branches:

- `ModelLoader.cs`: the `"gltf"` and `"glb"` entries; `ModelLoader.Problem`, a sentence saying why a file was refused
  or what was left out; the one warning per command and file that `Read` raises from those sentences through
  `World.Warn` (the debug line); `ModelReadContext.TextureFromPixels`.
- `LoadingCommands.cs`: only the list of formats in its remarks (until the merge with `main` it wrote the debug line
  itself).
- `EntityAnimation.cs`: `LoadAnimSeq` names itself as the command of its read.
- `LoadedAnimation.cs`, `Animator.cs`, `EntityAnimation.cs`: further sequences after the first in a loaded animation.
- `Entity.cs`: a copy's animators are made after the whole tree of one `CopyEntity` call is copied (open point 1).
- `Texture.cs`, `WorldTexture.cs`, `TextureLoader.cs`: decoding images from memory under the existing size limits,
  and a texture from decoded pixels without the Blitz alpha rules.
- `Bolt.csproj`: the one package reference.
- `tools/BlenderExport/gltf_fixtures.py` and its README section: the Blender script that writes the independent test
  files and renders Blender's pictures.

## The package

| | |
|---|---|
| Package | `SharpGLTF.Core` 1.0.7, from nuget.org |
| Licence | MIT (the nuspec declares `<license type="expression">MIT</license>`) |
| Size | download 1,267,048 bytes; the DLL 536,576 bytes |
| Dependencies | none further on `net10.0` |
| Not used | `SharpGLTF.Toolkit`, `SharpGLTF.Runtime` |

- **Validation mode `Skip`.** The library's `TryFix` and `Strict` modes recurse over the node tree and overflowed the
  stack on a chain 200,000 nodes deep in a trial. A stack overflow cannot be caught and would end the host, so the
  library validates nothing, and the loader's own checks cover what `Skip` lets through: the pre-check of the JSON,
  a check of the library's node list without recursion, the accessors' own numbers checked before their values are
  read, and every library exception taken as a broken file.
- **Own interpolation code.** The library's cubic-spline sampler was measured not to scale the tangents by the time
  between keys, as the specification asks. So `STEP`, `LINEAR` and `CUBICSPLINE` are the loader's own code after the
  glTF 2.0 specification.
- **The version.** The animation sampler's accessor numbers are read through the library's public
  `IReflectionObject` fields, so a newer version of the package must be checked before it is taken.
  `Bolt.csproj` references it as `Version="1.0.7"`, which restores 1.0.7; it is not pinned with brackets, as
  BepuPhysics is (`[2.5.0-beta.33]`).
- Listed in [`docs/third-party.md`](../third-party.md).

## The owner's decisions (2026-12-06)

- One second of glTF animation is 60 Blitz frames.
- Normal maps are loaded.
- A broken file gives 0, with a debug-log line saying why.
- `Fox.glb` (the Khronos sample) was not taken.

## How a file comes out

The full description for a Blitz programmer is in
[glTF models](../blitz-differences.md#gltf-models-gltf-and-glb). In short:

- **Axes.** X is negated, so a model's front still faces +Z and its left stays its left. `LoaderMatrix "gltf"` and
  `"glb"` have no effect, as for `.b3d`. `TextureFilter` filters do not apply to glTF textures.
- **Tree.** An unnamed root model; a node with a mesh is a mesh entity, every other node (joints, empties, cameras,
  lights) a pivot; names are the glTF node names.
- **Animation.** Animation *i* is sequence *i*; frame *f* is time *f*/60 s; step, linear and cubic spline are sampled
  once per frame. Animate, copy and query the entity `LoadAnimMesh` returned: a skinned child found with `FindChild`
  has only an empty sequence. `LoadAnimSeq entity, "walk.glb"` adds that file's animations by node name and opens no
  image file.
- **Skins.** Up to 127 joints per skin are drawn skinned (fewer on a device with few vertex uniforms); 128 to 254 load
  and are drawn unskinned; more than 254 load without bones; 4 influences per vertex. The stored (bind-pose) mesh that
  `LoadMesh`, culling and picks use is the file's rest shape. When a file's rest pose is not its bind pose, the box is
  approximate for `LoadAnimMesh` (one debug line), and `LoadMesh` is still exact.
- **Node matrices.** A node given as a matrix that is not an exact translation, rotation and scale (a shear, a scale
  of 0) loads with the nearest parts and one debug line.
- **Mirrored nodes.** A mesh under a node with negative scale is stored with reversed winding (the engine does not
  flip culling for mirrored entities); calling `UpdateNormals` on it later lights its back.
- **The debug line.** One per command and file per run, `<Command> "<file name>": <sentence>`, the shape of the OBJ
  loader's: when the load gives 0 it carries the reason, otherwise the first thing left out.

## What is ignored

- Metallic, roughness, emissive and occlusion (the shininess stays 0); `KHR_texture_transform`; the normal texture's
  scale; sampler filters; mirrored repeat (drawn as repeat); texture coordinate sets beyond 0 and 1 (a texture that
  uses one is left out).
- Not loaded: morph targets; cameras and lights (their nodes stay as pivots); points and lines; Draco, meshopt,
  Basis/KTX2 and WebP. Any other extension the file lists as required refuses the file; `KHR_materials_unlit` is the
  one required extension read.

## The limits

| Limit | Value |
|---|---|
| the model file, each external buffer or image, and their total | 512 MB (`ModelLoader.MaxFileBytes`) |
| nodes | 65,536 |
| node depth | 256 (the other formats' limit) |
| vertices built, and triangles built, over the whole file (a mesh counted once per node that uses it) | 16,777,216 each |
| elements of an accessor that has no buffer behind it | 16,777,216 |
| inverse-bind matrices of one skin | 65,536 |
| frames of one animation | 216,000 (one hour) |
| keys over all sequences | 16,777,216 |
| debug sentences for one file | 16, and one more with the count of the rest |
| files beside the model not served (missing or not opened) before no further one is looked for | 1,024 |

Duplicate JSON keys refuse the file. A number that is not finite in a transform, a vertex or a key refuses the file.

## Evidence

- **An independent writer.** Blender 5.0's glTF exporter wrote three files: `box_f.glb` (a box with a red F on its
  front, which reads differently when mirrored), `tree.glb` (a small hierarchy with a turned, scaled child and a second
  root) and `strip.glb` (a strip bent by three bones, with two actions, `bend` and `twist`). The script is
  `tools/BlenderExport/gltf_fixtures.py`; the facts Blender printed are in
  `tests/Bolt.Tests/Scene/Loading/Exported/gltf_fixtures.txt`, and `GltfBlenderExportTests` asserts them. The loader
  agreed with Blender on all of them with no loader change.
- **Pictures.** Blender's renders of the same files (`docs/reports/pictures/gltf/`) beside Bolt's baselines
  (`tests/Bolt.SmokeTests/Scene/Baselines/gltf-*.png`), compared by eye by the controller before the baselines were
  recorded. Each picture is 320 x 240.
- **Hostile sweep.** 5 fixtures x 264 damaged copies x 2 engine calls (`ModelLoader.Load` and
  `ModelLoader.LoadAnimated`, the calls behind `LoadMesh` and `LoadAnimMesh`): no exception, no leak and no slow load.
- **Missing files beside the model.** The final review found that a missing file was looked for again for every
  image or buffer that named it, with no cap: a 3.2 MB `.gltf` whose 200,000 images all name one missing file took
  7 s to load, and 200,000 distinct missing names as long. Fixed: a name not served is remembered, and after 1,024
  names not served no further file is looked for (a file already read is still given). Each read of either file
  now takes 0.2 to 0.9 s on the development machine (`GltfHostileTests.ManyImagesOfMissingFiles_LoadQuickly`); a
  model of 300 textures with a third missing loads its present ones as before.

### The pictures

| | Blender 5.0's render | Bolt's baseline |
|---|---|---|
| `box_f.glb`: the F reads the right way round from the front | ![Blender: box_f](pictures/gltf/box_f.png) | ![Bolt: box_f](../../tests/Bolt.SmokeTests/Scene/Baselines/gltf-box.png) |
| `strip.glb`, sequence `bend`, frame 30 | ![Blender: strip bend frame 30](pictures/gltf/strip_bend_f30.png) | ![Bolt: strip bend frame 30](../../tests/Bolt.SmokeTests/Scene/Baselines/gltf-strip-bend-f30.png) |
| `strip.glb`, sequence `twist`, frame 20 | ![Blender: strip twist frame 20](pictures/gltf/strip_twist_f20.png) | ![Bolt: strip twist frame 20](../../tests/Bolt.SmokeTests/Scene/Baselines/gltf-strip-twist-f20.png) |

## Tests

Counted with a filter on the test names that contain `Gltf`, after `dotnet build` (0 warnings, 0 errors):

| Project | Command | Result |
|---|---|---|
| `Bolt.Tests` | `dotnet test tests/Bolt.Tests --no-build --filter "FullyQualifiedName~Gltf"` | 246 passed, 0 failed, 0 skipped |
| `Bolt.SmokeTests` | `dotnet test tests/Bolt.SmokeTests --no-build --filter "FullyQualifiedName~Gltf"` | 3 passed, 0 failed, 0 skipped (the three pictures) |
| `Bolt.Blitz.SmokeTests` | `dotnet test tests/Bolt.Blitz.SmokeTests --no-build --filter "FullyQualifiedName~Gltf"` | 3 passed, 0 failed, 0 skipped |

The filter leaves out three classes of this branch whose names do not contain `Gltf`: `CopyAnimatorOrderTests`,
`LoadedSequencesTests` and `TextureFromMemoryTests` (`Bolt.Tests`), 21 passed, 0 failed, 0 skipped.

Full run, 2026-12-10, on the branch after `main` (2a39301) was merged into it (head d3d5580): `dotnet build` 0
warnings, 0 errors; `dotnet test --no-build --blame-hang --blame-hang-timeout 10m`:

| Test project | Passed | Failed | Skipped |
|---|---|---|---|
| Bolt.Tests | 2801 | 0 | 2 |
| Bolt.SmokeTests | 656 | 0 | 3 |
| Bolt.Blitz.SmokeTests | 1472 | 1 | 4 |
| Bolt.Blitz.Tests | 2629 | 3 | 30 |
| Bolt.Ide.Tests | 510 | 15 | 0 |
| Bolt.Physics.Tests | 390 | 0 | 0 |
| Bolt.Audio.Tests | 221 | 0 | 3 |
| Bolt.Video.Tests | 111 | 0 | 1 |

The 19 failures come with `main`, not with this branch. They are tests that still expect `OpenMovie` and `DrawMovie`
to be missing commands (`main` has since implemented them) and help tests that expect a `bsp` category page and
pages for the BSP, socket and movie commands. Against `main`, this branch changes nothing in those tests, in the
command set or in the IDE; under `docs/help` it changes only the five loading pages. They are left for the one
check after all merges.

## Open points

1. `CopyEntity` order (engine change in Entity.cs): a copy's animators are now made after the whole tree is copied.
   Same result as before for every tree where the animated entity's objects are under it; it differs from real
   Blitz3D only when a program reparented a joint to sit after its animated mesh and then copied a common ancestor
   (Blitz3D: a stale or empty bone slot; Bolt: the new copy).
2. Winding of a skinned mesh follows whether its bind matrices mirror (faces show outwards when drawn), not the glTF
   specification's literal "mesh node determinant" rule; the two agree for usual exports.
3. An undecodable or mislabelled image embedded as a data URI makes the library refuse the whole file at open (0 and
   a debug line); a bad image in a separate file or a .glb chunk only leaves that texture out.
4. Relative names with `..` are allowed for buffers and images, as the other formats allow for textures; absolute
   paths, network names and URI schemes are not opened. On Linux and macOS a name could point at a FIFO and block the
   read.
5. A buffer whose `byteLength` is larger than its .bin still loads when every view used fits in the bytes present.
6. Picture baselines were recorded on Windows; Linux and macOS use them through the usual tolerance and have not been
   run for this branch.
7. Fox.glb (162,852 bytes, Khronos glTF-Sample-Assets, model CC0, rigging/animation CC BY 4.0) was offered as an
   optional third-party character and not taken.
8. Deferred small points (not fixed): GltfLoader.cs is one large file; the strip fixture is left/right symmetric; a
   few Blender export options rely on Blender 5.0 defaults; refusals for a scene naming a missing node and a buffer
   view out of range quote the library's message.
9. Settled at the merge with `main` (2026-12-10). What a program is told about a model file has one channel and one
   shape, the OBJ loader's: `World.Warn` (the `World.Warning` event, which the Blitz layer writes to the debug log in
   debug mode), once per command and full path of the file, worded `<Command> "<file name>": <what>`. For glTF,
   `ModelLoader.Read` raises it after the format's read from the sentences the format said
   (`ModelReadContext.Report`): the last when nothing was loaded (the reason), otherwise the first.
   `ModelLoader.Problem` stays as the engine-level hook that hears every sentence (the tests listen to it); the Blitz
   layer no longer reads it. What still differs: the OBJ line counts the skipped lines and quotes at most 64
   characters of the file with control characters replaced, a glTF sentence quotes at most 120 and replaces none;
   the keys start `obj ` and `model `. A C# host now gets the glTF line through `World.Warning` too.
