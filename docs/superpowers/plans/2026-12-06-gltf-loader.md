# glTF Loader Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `LoadMesh` and `LoadAnimMesh` load glTF 2.0 (`.gltf`, `.glb`) through SharpGLTF, including skinned characters with several animations.

**Architecture:** SharpGLTF.Core parses the file and decodes accessors and curves; a new `GltfLoader` (`IModelFormat`) walks its schema objects and builds the entities, surfaces, `LoadedSkin` and `LoadedAnimation` the engine already runs for `.b3d`. A pre-check on the raw JSON runs before the library sees the file. Animation is sampled once per frame at 60 frames per second.

**Tech Stack:** .NET 10, C#, SharpGLTF.Core 1.0.7 (MIT), StbImageSharp (already referenced), System.Text.Json (framework), xUnit.

**Spec:** `docs/superpowers/specs/2026-12-06-gltf-loader-design.md` (approved 2026-12-06). Read it before any task; it holds the tables this plan refers to.

## Global Constraints

- Only one new package: `SharpGLTF.Core` 1.0.7 in `src/Bolt/Bolt.csproj`. No `SharpGLTF.Toolkit`, no `SharpGLTF.Runtime`, nothing else. No downloads.
- The compiler back end and everything outside this feature stay as they are. Never touch, run or commit anything under `Original/`, `My Code/`, `External/`, `.superpowers/`.
- Build with 0 warnings (`TreatWarningsAsErrors` is on): `dotnet build`. Tests: `dotnet test --no-build --blame-hang --blame-hang-timeout 10m` (run in the background; it takes minutes). While working on a task, run only the relevant test class with `--filter`.
- Tests make no sound, inject no input, never move the mouse pointer. Never kill or count processes by name.
- Shared files (`ModelLoader.cs`, `LoadedAnimation.cs`, `LoadingCommands.cs`, `WorldTexture.cs`, `Texture.cs`, `Bolt.csproj`, docs) get the smallest edit that works: two other branches edit them too.
- New loader files are `src/Bolt/Scene/Loading/Gltf*.cs`, `internal`, documented in the house style (XML summary saying what and why; see `LoaderB3d.cs`).
- No magic strings or numbers in code: glTF names (extension names, attribute names) and limits are named constants, limits in `GltfLimits`.
- A broken file gives null from the format with one `Problem` sentence; nothing is left in the world; no exception escapes except `OutOfMemoryException`.
- The SharpGLTF API named in this plan is from memory of the library: confirm each call against the package's XML docs / IntelliSense after restore, and use the real name where it differs.
- Commit after each task on branch `claude/gltf-loader-16d712` with the trailer `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`. Never push, never merge into `main`.

## Review Focus

1. **A Blender character whose armature is scaled or whose mesh node is not at the origin** (the usual export): it must bend correctly and its bind-pose box must sit where the model is. Test in Task 7 (`Skin_MeshNodeMovedAndScaled_...`) and the Blender strip in Task 10.
2. **An animation whose first key is after time 0, or whose channels have different lengths:** frames before the first key hold the first value, frames after a channel's last key hold its last value. Test in Task 8.
3. **Texture URIs as real exporters write them:** percent-escapes (`my%20tex.png`), a sub-folder (`textures/a.png`), different letter case on a case-sensitive file system. Test in Task 6.
4. **Primitives of one mesh that differ in attributes:** one with `COLOR_0` and one without, one with normals and one without, one with joints and one without, sharing a material. Each must draw as its own data says. Test in Task 5 (colours, normals) and Task 7 (joints).
5. **Duplicate and empty node names:** `FindChild` finds the first; `LoadAnimSeq` matches the first of each name; an unnamed node is `""`. Test in Task 5 and Task 8.

---

### Task 1: Animator copies after the whole tree is copied

**Files:**
- Modify: `src/Bolt/Scene/Entity.cs` (`CopyTree`, about line 322; its callers `Copy` and the instance copy)
- Test: `tests/Bolt.Tests/Scene/Animation/CopyAnimatorOrderTests.cs` (new)

**Interfaces:**
- Produces: `CopyEntity` of a tree gives every copied entity that had an animator a copy whose slots point at entities of the same copied tree, wherever those sit in the tree.

- [ ] **Step 1: Write the failing test.** Build by hand: root model R; children in this order: model M, pivot J1, pivot J2. Give M `Animator = new Animator(new Entity[] { M, J1, J2 }, 0)`. Then:

```csharp
[Fact] public void Copy_AnimatedEntityBeforeItsObjects_SlotsAreTheCopiedEntities()
{
    // ... build as above ...
    var copy1 = r.Copy(); var copy2 = r.Copy();
    foreach (var c in new[] { copy1, copy2 })
    {
        var m = c.Children[0]; var slots = m.Animator!.Objects;
        Assert.Same(m, slots[0]); Assert.Same(c.Children[1], slots[1]); Assert.Same(c.Children[2], slots[2]);
    }
}
```

- [ ] **Step 2: Run it** (`dotnet test tests/Bolt.Tests --filter CopyAnimatorOrderTests`): FAIL (slots 1 and 2 null in copy1, copy1's pivots in copy2).
- [ ] **Step 3: Change `CopyTree`** so that the recursive copy only clones, remembers copies and attaches children, collecting the entities that have an animator in the order they finish today (children before parent); the top-level call (the one made by `Copy` / the instance copy) then calls `CopyAnimatorTo` for each collected pair. The failure path (the `catch` that frees the partial copy) stays.
- [ ] **Step 4: Run** the new test and the existing `--filter "FullyQualifiedName~Animation|FullyQualifiedName~EntityLifetime|FullyQualifiedName~Instance"`: all PASS, none edited.
- [ ] **Step 5: Commit** `engine: a copy's animators are made after the whole tree is copied`.

### Task 2: A loaded animation with several sequences

**Files:**
- Modify: `src/Bolt/Scene/Loading/LoadedAnimation.cs`, `src/Bolt/Scene/Animation/Animator.cs` (the `Animator(LoadedAnimation)` constructor)
- Test: `tests/Bolt.Tests/Scene/Animation/LoadedSequencesTests.cs` (new)

**Interfaces:**
- Produces:
  - `internal sealed record LoadedSequence(int Length, IReadOnlyList<LoadedNodeKeys> Nodes)`: `Nodes` has the same entities in the same order as `LoadedAnimation.Nodes`.
  - `LoadedAnimation(int length, IReadOnlyList<LoadedNodeKeys> nodes, IReadOnlyList<LoadedSequence>? more = null)` and `IReadOnlyList<LoadedSequence> MoreSequences` (empty when none).
  - `Animator(LoadedAnimation)` adds sequence 1, 2, ... from `MoreSequences` after sequence 0. A sequence whose `Nodes` count differs from the first throws `ArgumentException`.

- [ ] **Step 1: Failing tests:** an animation over two entities with sequence 0 (length 10, a position key at 0 and 10 on entity 1) and one more sequence (length 20, a rotation key on entity 2): `SequenceCount == 2`; `SetAnimTime(5, 0)` puts entity 1 halfway; `Animate(1, 1, 1, 0)` gives `AnimLen == 20`; `ExtractSeq(0, 5, 1)` returns true and adds sequence 2 of length 5; a mismatched node count throws.
- [ ] **Step 2: Run:** FAIL (no such constructor).
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** new tests and `--filter FullyQualifiedName~Animation`: PASS.
- [ ] **Step 5: Commit** `loading: a loaded animation can hold several sequences`.

### Task 3: Textures from bytes and from decoded pixels

**Files:**
- Modify: `src/Bolt/Graphics/Texture.cs`, `src/Bolt/Scene/WorldTexture.cs`, `src/Bolt/Scene/TextureLoader.cs`, `src/Bolt/Scene/Loading/ModelLoader.cs` (`ModelReadContext`)
- Test: `tests/Bolt.Tests/Scene/TextureFromMemoryTests.cs` (new)

**Interfaces:**
- Produces:
  - `public static Color[] Texture.DecodePixels(ReadOnlyMemory<byte> data, int maxSide, long maxPixels, out int width, out int height, out bool hasAlpha)`: as `LoadPixels(path, maxSide, maxPixels, ...)` but from memory; the size is read from the header and checked before decoding; `InvalidDataException` for anything undecodable or too large; `hasAlpha` true for RGBA and grey+alpha images. `LoadPixels(path, ...)` keeps its behaviour (it may share the code).
  - `internal WorldTexture ModelReadContext.TextureFromPixels(Color[] pixels, int width, int height, TextureFlags flags, string name)`: a one-frame texture named `name` with exactly `flags` (through `WorldTexture.CreatedFlags`), the pixels as given (no `ApplyAlphaRules`, no texture filters), stretched to power-of-two sides when the context's `powerOfTwo` is set (as `LoadFrames` does), uploaded as `LoadFrames` uploads (no GPU texture headless), counted in `World.Textures.ActiveCount` until its last user is gone. Not cached.

- [ ] **Step 1: Failing tests:** decode a 2x2 PNG's bytes (`tests/Bolt.Tests/Assets/2x2.png` read with `File.ReadAllBytes`) equal to `LoadPixels` of the same file; `hasAlpha` matches the file; 5 random bytes, an empty array and a PNG header claiming 100000x100000 each throw `InvalidDataException` (the last without allocating: `maxSide` 16384); `TextureFromPixels` headless gives width, height, flags and name as passed, `ActiveCount` goes up by one and back down after `Free()`; with `powerOfTwo` a 3x5 picture becomes 4x8.
- [ ] **Step 2: Run:** FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** new tests and `--filter "FullyQualifiedName~TextureLoader|FullyQualifiedName~FrameTexture"`: PASS.
- [ ] **Step 5: Commit** `textures: decode from memory, and a model texture from decoded pixels`.

### Task 4: Package, limits, problem report, pre-check, test writer

**Files:**
- Modify: `src/Bolt/Bolt.csproj` (`<PackageReference Include="SharpGLTF.Core" Version="1.0.7" />`), `docs/third-party.md` (row: `SharpGLTF.Core | 1.0.7 | MIT | Bolt | reading glTF 2.0 models (.gltf, .glb), fully managed`; state the licence as the restored nuspec gives it), `src/Bolt/Scene/Loading/ModelLoader.cs`
- Create: `src/Bolt/Scene/Loading/GltfLimits.cs`, `src/Bolt/Scene/Loading/GltfPrecheck.cs`, `src/Bolt/Scene/Loading/GltfNames.cs`
- Test: `tests/Bolt.Tests/Scene/Loading/GltfWriter.cs` (helper), `GltfWriterTests.cs`, `GltfPrecheckTests.cs`

**Interfaces:**
- Produces:
  - `ModelLoader.Problem` (`public static Action<string>?`, per async flow, same shape as `UnexpectedFailure`) and `ModelReadContext.Report(string sentence)` which calls it. `LoaderTestKit.cs` gets `LoaderProblems : IDisposable` with `IReadOnlyList<string> Seen`.
  - `GltfLimits`: `FramesPerSecond = 60`, `MaxNodes = 65_536`, `MaxDepth = 256`, `MaxVertices = 1 << 24`, `MaxTriangles = 1 << 24`, `MaxUnbackedAccessorElements = 1 << 24`, `MaxAnimationFrames = 216_000`, `MaxKeys = 1 << 24`.
  - `GltfNames`: constants for the glTF strings the loader compares (`"KHR_materials_unlit"`, the GLB magic, JSON property names the pre-check reads).
  - `static bool GltfPrecheck.Check(byte[] file, out string? problem)`: true when the file may go to the library. For a file starting with the GLB magic: version 2, declared length not above the file's, first chunk JSON with a length inside the file. JSON parsed with `System.Text.Json` (default depth limit). Refuses with a sentence: not JSON / not an object; `nodes` longer than `MaxNodes`; a child index out of range; a node with two parents; a cycle; depth above `MaxDepth` (walked without recursion); an accessor with a negative count, or without `bufferView` and a count above `MaxUnbackedAccessorElements`; an `extensionsRequired` entry other than `KHR_materials_unlit` (the sentence names it).
  - Test helper `GltfWriter` (builds a glTF as `System.Text.Json.Nodes.JsonObject` plus one buffer): `int AddNode(string? name, int parent = -1, Vector3? t = null, Quaternion? r = null, Vector3? s = null)`; `int AddAccessor<T>(ReadOnlySpan<T> data, string type, int componentType, bool normalized = false)`; `int AddMesh(params Primitive[] primitives)` where `Primitive` holds attribute name to accessor, indices accessor, material, mode; `void SetMesh(int node, int mesh, int skin = -1)`; `int AddMaterial(JsonObject material)`; `int AddImage(byte[] png, string? uri)`; `int AddTexture(int image, JsonObject? sampler = null)`; `int AddSkin(int[] joints, Matrix4x4[]? inverseBind)`; `int AddAnimation(string name, params Channel[] channels)` (`Channel`: node, path, times, values, interpolation); `JsonObject Json` (for tests that break the file); `string WriteGltf(string folder, string name)` (`.gltf` + `.bin` + image files), `string WriteGltfEmbedded(string folder, string name)` (data URIs), `string WriteGlb(string folder, string name)`; `static byte[] Png(int width, int height, Func<int, int, Color> pixel)` (a small PNG encoder, as `PictureBaseline` has one). Values are written in glTF's own right-handed space, exactly as given.

- [ ] **Step 1: Add the package; `dotnet build`** : 0 warnings. Record in the task report the DLL size in `bin` and the licence text of the restored nuspec.
- [ ] **Step 2: Failing tests for the writer:** a triangle with a textured material written three ways; each file opens in SharpGLTF with **strict** validation (the library as an independent check of the writer), and `LogicalMeshes[0].Primitives[0]` has 3 positions equal to the ones given.
- [ ] **Step 3: Implement `GltfWriter`; run:** PASS.
- [ ] **Step 4: Failing tests for the pre-check**, one per refusal above (break `writer.Json` or the GLB bytes), each asserting `false` and a non-empty sentence; a 100,000-deep child chain and a two-node cycle return in under a second; the three valid files return `true`.
- [ ] **Step 5: Implement `GltfLimits`, `GltfNames`, `GltfPrecheck`, `Problem`, `Report`; run:** PASS.
- [ ] **Step 6: Commit** `glTF: package, limits, pre-check and the test writer`.

### Task 5: The loader: tree, meshes, space

**Files:**
- Create: `src/Bolt/Scene/Loading/GltfLoader.cs`, `src/Bolt/Scene/Loading/GltfSpace.cs`
- Modify: `src/Bolt/Scene/Loading/ModelLoader.cs` (`Formats`: `["gltf"]` and `["glb"]`, one shared `GltfLoader`; the class remarks' format list)
- Test: `tests/Bolt.Tests/Scene/Loading/GltfLoaderTests.cs`

**Interfaces:**
- Consumes: `GltfPrecheck.Check`, `GltfLimits`, `ModelReadContext.Report`, `MeshBuilder`, `GltfWriter`.
- Produces:
  - `internal sealed class GltfLoader : IModelFormat`.
  - `GltfSpace`: `static BVector Point(Vector3 v)` (x negated), `static BQuat Rotation(Quaternion q)` ((x, -y, -z, w), as `BQuat(w, x, y, z)`), `static BTransform Matrix(Matrix4x4 m)` (S M S, S = diag(-1, 1, 1), from glTF's column-vector matrix to the engine's `BTransform`), and winding: corners (a, b, c) are added as (a, c, b).
  - Inside the loader, for later tasks: a per-load object holding the SharpGLTF `ModelRoot`, `Dictionary<int, Entity> EntityOfNode` (by glTF node index), and a hook `Brush BrushFor(primitive)` that this task implements as "a default white brush" (Task 6 replaces it), a hook called when a mesh node ends with `(Model model, node, List<(Surface Surface, int Source)> placed, per-builder-vertex primitive data)` (Task 7 uses it), and a hook after the tree is built (Task 8 uses it).

**Behaviour** (spec sections "The tree", "Meshes", "Limits and hostile files"):
- Open: `GltfPrecheck.Check`; then SharpGLTF with a file-reader callback that serves resources relative to the model's folder through `ModelLoader.ReadFile` (URI percent-decoded; refused: rooted paths, names starting with two slashes or backslashes, anything with a scheme; total bytes capped at `ModelLoader.MaxFileBytes`), validation mode lenient (`ValidationMode.TryFix`; if the malformed tests show `Skip` or `Strict` behaves better, change it and say so in the report). Every exception from the library except `OutOfMemoryException` is caught: `Report` a sentence with its message, return null.
- Scene: default scene, else first, else all parentless nodes. Root: `context.CreateModel()`, unnamed. Node with a mesh: `World.CreateModel`, else `World.CreatePivot`; name = node name or `""`; local translation, rotation, scale from the node's local transform (decomposed when given as a matrix) through `GltfSpace`. Non-finite numbers refuse the file.
- Primitives: modes triangles, strip, fan (strip and fan turned into triangles keeping glTF's winding before the swap); others skipped with one `Report` per file. Without `POSITION`: skipped. Vertex: position and normal through `GltfSpace.Point`, `TEXCOORD_0`, `TEXCOORD_1` as they are, `COLOR_0` to `Argb` (clamped, rounded to nearest), white without it. A mesh where any primitive lacks `NORMAL` gets `MeshOps.UpdateNormals`. An index beyond the primitive's vertices refuses the file. Running totals of vertices and triangles are checked against the limits **before** each primitive's arrays are read (accessor counts first).
- `LoadHints.AnimationOnly`: nodes and names only, no meshes.

- [ ] **Step 1: Failing tests** (each writes a file with `GltfWriter` into a temp folder, loads with `ModelLoader.LoadAnimated` / `Load`, uses `LoaderFailures` and asserts none):
  - `Triangle_IsMirroredInXAndFacesTheSameWay`: positions (0,0,0), (1,0,0), (0,1,0), normals (0,0,1), indices 0,1,2. Loaded vertices (0,0,0), (-1,0,0), (0,1,0); normals (0,0,1); the triangle's corners in order give, with the engine's left-handed clockwise-front rule (check how `Primitives.cs` winds a front face and assert the same sense), a face whose front is towards +Z.
  - `Tree_NamesParentsOrderAndTransforms`: root nodes "a", "b"; "a" has children "a1" (translation (1,2,3), rotation 90 degrees about +Y, scale (2,2,2)) and an unnamed node; "b" given as a matrix equal to translation (4,5,6). Loaded: root unnamed with 2 children in order; `FindByName("a1")` position (-1,2,3), scale (2,2,2), and its rotation turns the vector (0,0,1) to (-1,0,0) (glTF: +Z to +X; mirrored); the unnamed node's name is `""`; "b" position (-4,5,6); a node with a mesh is a `Model`, the others `Pivot`.
  - `DuplicateNames_FindChildGivesTheFirst`.
  - `StripAndFan_GiveTheSameTrianglesAsTheList` (a quad each way: same triangle set, same facing).
  - `LinesAndPoints_AreSkippedWithAProblem` (the triangle primitive beside them still loads; one problem sentence).
  - `NoIndices`, `ByteAndShortIndices`.
  - `MixedPrimitives_ColoursAndNormals`: one mesh, two primitives sharing no material: one with `COLOR_0` (1, 0.5, 0, 1) and normals, one without either: the first's vertices have that colour, the second's are white, all normals are unit length.
  - `MeshOnTwoNodes_IsBuiltTwice`.
  - `LoadMesh_CollapseEqualsThePlacedTree` (vertex set of `Load` equals each `LoadAnimated` model's vertices moved by its world transform).
  - `SceneChoice`: default scene; nodes outside it are absent.
  - `Glb_And_Embedded_GiveTheSameModel` as the `.gltf`.
  - `ExternalBuffer_RootedOrNetworkUri_IsRefused` (null, one problem).
  - `Limits`: a mesh node instanced often enough to pass `MaxVertices` is refused without large allocation (assert `GC.GetTotalAllocatedBytes` grows by less than 64 MB during the load).
- [ ] **Step 2: Run:** FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `--filter FullyQualifiedName~Gltf`: PASS. `dotnet build`: 0 warnings.
- [ ] **Step 5: Commit** `glTF: node tree and meshes`.

### Task 6: Materials and textures

**Files:**
- Create: `src/Bolt/Scene/Loading/GltfMaterials.cs`
- Modify: `src/Bolt/Scene/Loading/GltfLoader.cs` (the `BrushFor` hook)
- Test: `tests/Bolt.Tests/Scene/Loading/GltfMaterialTests.cs`

**Interfaces:**
- Consumes: `Texture.DecodePixels`, `ModelReadContext.TextureFromPixels`, `ModelReadContext.Report`, the loader's `BrushFor` hook.
- Produces: `GltfMaterials` with `Brush BrushFor(material-or-null, bool hasVertexColours)`; brushes and textures are freed when the load ends (the surfaces hold what they use), as `LoaderB3d` does.

**Behaviour:** the spec's materials table, row by row, and its "Textures" list. Details the table leaves open:
- Image bytes come from SharpGLTF's image content (it resolves files through the Task 5 callback, GLB chunks and data URIs). Decode limits: `GraphicsDevice.Current?.MaxTextureSize ?? 16384` a side, side x side pixels (as `WorldTexture.LoadFile`).
- One decoded texture per (image, alpha treatment, wrap flags) per load.
- Alpha treatment: `OPAQUE` sets every alpha to 255, flags `Color`. `BLEND` keeps the alpha, flags `Color | Alpha` only when `hasAlpha`. `MASK` sets alpha to 255 where `alpha/255 * factorAlpha >= alphaCutoff`, else 0, flags `Color | Masked`.
- Texture name: the image's URI file name, else its glTF name, else `""`.
- Vertex colours with a base colour factor: the factor is multiplied into the vertices by the loader (Task 5's vertex step asks the material for the factor); the brush then has FX 2 and its own colour left white.
- Normal texture: the layer after the colour layer (layer 1, or layer 0 when there is no colour texture), `Role = TextureRole.NormalMap`, alpha treatment opaque, its own coordinate set.
- With `LoadHints.AnimationOnly` this code is never reached.

- [ ] **Step 1: Failing tests,** one per table row, asserting on the loaded surface's brush (`BrushState`): colour, alpha, `Effects`, layer count, each layer's flags, `CoordSet`, `Role`, and (headless, through the frames' pixel access the other texture tests use; if frames keep no pixels headless, assert on a seam the task adds to `TextureFromPixels` for tests) the alpha of two pixels after each alpha treatment: a 2x1 PNG with alphas 100 and 200, `MASK` cutoff 0.5 gives 0 and 255; `OPAQUE` gives 255 and 255; `BLEND` keeps 100 and 200; `BLEND` with an RGB-only PNG has no `Alpha` flag. Plus:
  - `ExternalTexture_PercentEscapesSubfolderAndCase`: URIs `tex%20one.png`, `textures/b.png`, and `A.PNG` for a file saved as `a.png`: all three load.
  - `MissingTexture_LeavesTheLayerEmptyAndReports`; `UndecodableTexture_...` (5 random bytes).
  - `TextureFilters_DoNotApply`: `world.Textures.AddFilter("", TextureFlags.Masked)` before the load changes nothing.
  - `SameImageTwice_IsDecodedOnce` (two materials, one image: the two layers share frames).
  - `VertexColours_TimesFactor`: factor (0.5, 1, 1, 1), vertex colour (1, 1, 0): stored vertex colour (128, 255, 0) within 1; brush FX has `VertexColor`.
  - `Unlit`, `DoubleSided`, `ClampWrap`, `SecondCoordSet`, `NormalMap`.
- [ ] **Step 2: Run:** FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `--filter FullyQualifiedName~Gltf`: PASS; build 0 warnings.
- [ ] **Step 5: Commit** `glTF: materials and textures`.

### Task 7: Skins

**Files:**
- Create: `src/Bolt/Scene/Loading/GltfSkins.cs`
- Modify: `src/Bolt/Scene/Loading/GltfLoader.cs` (the mesh-node hook; `JOINTS_0` / `WEIGHTS_0` kept beside the builder's vertices)
- Test: `tests/Bolt.Tests/Scene/Loading/GltfSkinTests.cs`

**Interfaces:**
- Consumes: `LoadedSkin`, `LoadedVertexBones`, `Animator(IReadOnlyList<Entity>, int)`, `Bones.PoseMatrices`, `Mesh.MaxBones`, Task 1's copy order, the loader's hooks and `EntityOfNode`.
- Produces: after a load without `LoadHints.Collapse`, each skinned mesh node's model has `LoadedSkin.Of(model)` and `model.Animator` over `[model, joints...]` with one empty sequence of length 0.

**Behaviour** (spec "Skins"). Runs after the whole tree is built and placed, since joints may come later in the file than the mesh:
- Bones: `[model, joint entities in the skin's order]`. More than 254 joints: no skin, `Report`, the mesh loads unskinned. 128 to 254: skin attached (the engine draws it unskinned, as today), `Report`.
- Per vertex: the four (joint, weight) pairs, zero weights dropped, sorted by weight descending (stable), divided by their sum; bone number = joint index + 1; unused slots `LoadedVertexBones.None` with weight 0; all zero: `LoadedVertexBones.Empty`. A joint index beyond the skin refuses the file. A primitive without joints in a skinned mesh: its vertices are `Empty`.
- M = the model's world transform after the tree is built. If M can be inverted: every stored vertex becomes M^-1 v (normals by the matching normal transform, re-normalised), `InverseBind[0]` = identity, `InverseBind[k]` = `GltfSpace.Matrix(ibm[k-1])` x M (so that bone x InverseBind x stored vertex is unchanged). Otherwise vertices and inverse binds stay as read. Without inverse bind matrices in the file: identity for each.
- With `LoadHints.Collapse`: no skin, no animator; the vertices are still moved by M^-1 so `MeshCollapse` puts them back in the bind pose.

- [ ] **Step 1: Failing tests.** Fixture "strip": 3 joints in a chain along +Y at heights 0, 1, 2 (glTF space), a strip mesh of 4 rows of 2 vertices at y = 0, 1, 2, 3, x = +-0.25, each row weighted to the nearest joints (rows 0 and 3 one joint, rows 1 and 2 two joints 0.5/0.5), inverse bind = inverse of each joint's rest world matrix, mesh node a sibling of the root joint and written **before** it.
  - `Skin_BonesWeightsAndInverseBind`: bones are `[model, j0, j1, j2]`; row 1's vertices have two bones with 0.5 each, numbers 1 and 2; row 0's one bone, number 1.
  - `Skin_AtRest_DrawsTheBindPose`: `Bones.PoseMatrices(model, skin, null, m)`; every vertex's skinned position (weights x matrices x stored vertex, then the model's world transform) equals its mirrored glTF position within 1e-4.
  - `Skin_JointRotated_MatchesTheGltfFormula`: rotate joint 1's entity by 90 degrees about Z; the test computes each vertex straight from glTF's formula (sum of w x jointWorld x inverseBind x position, in glTF space with the opposite rotation, then x negated) and compares within 1e-4.
  - `Skin_MeshNodeMovedAndScaled_SameWorldPositionsAndBoxAtTheModel`: the mesh node under a parent translated (5, 0, 0) and scaled 0.01, armature scaled 100: world positions as before; the stored vertices moved by the model's world transform equal the bind pose (so the bind-pose box is where the model is drawn).
  - `Skin_Copy_BendsByItsOwnBones`: `root.Copy()` twice; rotating copy 1's joint changes copy 1's pose matrices only.
  - `Skin_PrimitiveWithoutJoints_FollowsTheModel`.
  - `Skin_LoadMesh_IsTheBindPose_NoSkin`.
  - `Skin_TooManyJoints`: 300 joints: loads, `LoadedSkin.Of(model)` null, one problem; 200 joints: skin attached, one problem.
  - `Skin_JointIndexBeyondTheSkin_IsRefused`; `Skin_ZeroWeights_FollowTheModel`; `Skin_UnsortedWeights_AreSortedAndNormalised` (weights 0.1, 0.6, 0, 0.1: bones in order of 0.6, 0.1, 0.1 with weights 0.75, 0.125, 0.125).
- [ ] **Step 2: Run:** FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `--filter FullyQualifiedName~Gltf`: PASS; build 0 warnings.
- [ ] **Step 5: Commit** `glTF: skins`.

### Task 8: Animations

**Files:**
- Create: `src/Bolt/Scene/Loading/GltfAnimations.cs`
- Modify: `src/Bolt/Scene/Loading/GltfLoader.cs` (the after-tree hook)
- Test: `tests/Bolt.Tests/Scene/Loading/GltfAnimationTests.cs`

**Interfaces:**
- Consumes: Task 2's `LoadedAnimation` / `LoadedSequence`, `LoadedNodeKeys.Builder`, `LoadedAnimation.Build` order (root, then each child's subtree, depth first), `GltfSpace`, `GltfLimits`, `EntityOfNode`.
- Produces: without `LoadHints.Collapse`, `LoadedAnimation.Attach(root, ...)` with one sequence per glTF animation in file order (one sequence of length 0 when the file has none).

**Behaviour** (spec "Animations"):
- Length of a sequence = ceiling(last key time over its channels x 60), computed in double, with a tolerance so a time of exactly n/60 stored as a float gives n (subtract 1e-4 frames before the ceiling). Above `MaxAnimationFrames`: refuse. Negative or non-finite times: refuse.
- For each channel on translation, rotation or scale of a node in the loaded tree: sample at t = f/60 for f = 0..length with the library's curve sampler for that channel (it implements step, linear and cubic spline, and holds the first/last value outside the keys), convert through `GltfSpace`, rotations normalised; if all samples are equal (exactly), keep the key at frame 0 only. Channels on `weights`, and channels whose node is outside the loaded scene, are skipped silently.
- Rest keys: for an ordinary load, the set of (node, property) pairs any animation of the file moves; in each sequence that does not move a pair of that set, one key at frame 0 with the node's rest value. With `LoadHints.AnimationOnly`, the set is every node of the tree times all three properties.
- Total keys added over all sequences are counted against `MaxKeys` before each channel is sampled (length + 1 per channel): above it, refuse.

- [ ] **Step 1: Failing tests.** Fixture: nodes "hip" > "knee"; animation "walk": "knee" rotation, linear, keys at 0 s (identity) and 1 s (90 degrees about +Z); animation "wave": "hip" translation, step, keys 0 s (0,0,0), 0.5 s (1,0,0), 2 s (2,0,0).
  - `TwoAnimations_AreTwoSequencesWithLengths`: `AnimSeqCount == 2`; after `Animate(1, 1, 0)` `AnimLength == 60`; sequence 1: 120.
  - `Linear_HalfWay`: `SetAnimTime(30, 0)`: knee turned 45 degrees about Z the mirrored way (it turns (1,0,0) to (0.7071, -0.7071, 0) in Bolt space... compute the expected vector in the test from glTF's rotation applied in glTF space, then negate x of input and output), within 1e-4.
  - `Step_HoldsUntilTheNextKey`: sequence 1 at frame 29: hip x = 0; frame 30: -1; frame 119: -1; frame 120: -2.
  - `CubicSpline_MatchesTheSpecFormula`: one translation channel with tangents; frames 0, 15, 30 compared with the glTF Hermite formula computed in the test.
  - `RestKeys_SwitchingSequencesPutsTheOtherNodeBack`: play sequence 0 to frame 60, then `SetAnimTime(0, 1)`: knee is back at its rest rotation; with sequence 1 at 120 then sequence 0: hip is back at its rest position.
  - `UnanimatedNode_HasNoKeys` (a third node "hat": moving it by hand survives `SetAnimTime`).
  - `FirstKeyAfterZero_HoldsTheFirstValue` and `ChannelsOfDifferentLength_HoldTheirLastValue`.
  - `NoAnimations_OneSequenceOfLengthZero`.
  - `ExtractAnimSeq_FromAGltfSequence` (frames 0 to 30 of sequence 0: new sequence of length 30).
  - `LoadAnimSeq_FromASecondFile_ByName_WithRestKeys`: a second file with the same nodes and one animation moving only "hip": `entity.LoadAnimSeq(path)` returns 2; playing sequence 0 to its end then `SetAnimTime(0, 2)` puts "knee" back at rest. Duplicate names: the first node of a name gives the keys.
  - `Copy_PlaysOnItsOwnEntities`.
  - `TooLong_IsRefused` (a key at 3601 s) and `TooManyKeys_IsRefused` (many channels x long animation, built cheaply: sparse times, since only length x channels counts), each without large allocation.
  - `WeightsChannel_IsIgnored`; `NonFiniteKey_IsRefused`.
- [ ] **Step 2: Run:** FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `--filter "FullyQualifiedName~Gltf|FullyQualifiedName~Animation"`: PASS; build 0 warnings.
- [ ] **Step 5: Commit** `glTF: animations as sequences`.

### Task 9: Hostile files and the Blitz commands

**Files:**
- Modify: `src/Bolt.Blitz/Runtime/Commands/LoadingCommands.cs` (`Guarded`; the class summary's format list)
- Test: `tests/Bolt.Tests/Scene/Loading/GltfHostileTests.cs`, `tests/Bolt.Blitz.SmokeTests/World3DGltfTests.cs` (follow `World3DLoadingTests.cs` for how a Blitz program is run and its output read)

**Interfaces:**
- Consumes: `ModelLoader.Problem`, `Blitz3DState.WarnOnce`.
- Produces: `Guarded` sets `ModelLoader.Problem` for the load (restoring the previous value, as it does for `UnexpectedFailure`) to `state.WarnOnce(command + " " + file, $"{command}: \"{file}\": {sentence}")`: one debug warning per command, file and run for the first sentence (when the load returns 0 the line reads as the reason; when it loads, as what was left out). Exact wording is the implementer's; it must name the command and the file.

- [ ] **Step 1: Failing hostile tests.** For each of five fixtures (static textured `.gltf`, the same as `.glb`, embedded, the skinned strip with two animations, a hierarchy): every truncation at 64 evenly spaced lengths, and 200 single-byte changes at positions from a fixed-seed `Random(12345)`; each load returns a model (then freed) or null; `LoaderFailures.AssertNone()`; the world has no entities afterwards; the whole test class finishes in under 60 seconds. Plus named cases: an accessor whose count is larger than its buffer view; a buffer view beyond its buffer; a `byteLength` larger than the `.bin`; a sparse accessor with 2^30 elements and no buffer view; an image data URI of 10 bytes; a required extension `KHR_draco_mesh_compression` (null; the problem sentence contains that name); a scene naming a node index that does not exist.
- [ ] **Step 2: Run; fix what fails in the loader** (an escaping exception is a loader bug: add the check, do not widen a catch around our own code).
- [ ] **Step 3: Failing Blitz tests:** a program that writes nothing itself (the test writes the fixtures with `GltfWriter`; link the helper file into the smoke-test project or move it to a shared test folder, whichever the solution's existing sharing pattern is) and prints: `LoadAnimMesh` handle non-zero; `CountChildren`; `EntityName(FindChild(m, "knee"))`; `AnimLength` after `Animate m, 1, 1, 1`; `EntityX` of a node after `SetAnimTime`; `LoadMesh` handle non-zero and `CountSurfaces`; `LoadMesh("broken.glb")` is 0 and the debug log has one line naming `LoadMesh` and `broken.glb`; loading it twice still gives one line.
- [ ] **Step 4: Implement the `Guarded` change; run** `--filter "FullyQualifiedName~Gltf|FullyQualifiedName~World3DLoading"`: PASS; build 0 warnings.
- [ ] **Step 5: Commit** `glTF: hostile files, and the debug line from LoadMesh / LoadAnimMesh`.

### Task 10: Blender's own exports and the picture tests

**Files:**
- Create: `tools/BlenderExport/gltf_fixtures.py`; update `tools/BlenderExport/README.md` (one table row and the command line)
- Create (generated, committed): `tests/Bolt.Tests/Scene/Loading/Exported/box_f.glb`, `tree.glb`, `strip.glb`; make sure the test project copies them as it copies the `.b3d` ones
- Test: `tests/Bolt.Tests/Scene/Loading/GltfBlenderExportTests.cs`, `tests/Bolt.SmokeTests/Scene/GltfSmokeTests.cs`, baselines `tests/Bolt.SmokeTests/Scene/Baselines/gltf-box.png`, `gltf-strip-bend-f30.png`, `gltf-strip-twist-f20.png`
- Create: `docs/reports/pictures/gltf/` with Blender's renders of the same three views (PNG), for the report

**Interfaces:**
- Consumes: the whole loader; `PictureBaseline.Check(name, pixels, width, height)`; how `WorldBaselineTests.cs` renders a world to pixels.

- [ ] **Step 1: Write `gltf_fixtures.py`** (Blender 5.0 at `C:\Program Files\Blender Foundation\Blender 5.0\blender.exe`, run as the README says: `--background --factory-startup --python tools/BlenderExport/gltf_fixtures.py -- <output folder>`; the built-in glTF exporter, format GLB, +Y up, animations as actions/NLA tracks so each action is its own glTF animation). It makes:
  - `box_f.glb`: a box 2 x 1 x 1 (Blender X, Y, Z) with an image texture, generated in the script, that shows a large letter "F" drawn from rectangles on its front face (Blender -Y), red on white, and plain other faces: a picture that reads wrong when mirrored.
  - `tree.glb`: empties and cubes: "base" > "arm" (moved (1, 0, 2), rotated 30 degrees about Blender Z) > "hand" (scaled 0.5), and a second root "lamp".
  - `strip.glb`: a strip 0.5 wide and 3 high subdivided in 12 rows, an armature of 3 bones along Blender Z with automatic weights, mesh parented to the armature, two actions: "bend" (bone 2 rotates 60 degrees about Blender X by frame 30 at 60 fps... set the scene to 60 fps so 30 Blender frames are 30 Bolt frames) and "twist" (bone 3 rotates 90 degrees about its own length by frame 20).
  The script also renders each (Workbench engine, fixed camera straight on from Blender -Y, 320 x 240) at rest / "bend" frame 30 / "twist" frame 20 into `<output folder>/renders/`.
- [ ] **Step 2: Run it;** copy the three `.glb` into `Exported/` and the renders into `docs/reports/pictures/gltf/`. If Blender cannot run headless here, stop and report: do not substitute hand-written files for these.
- [ ] **Step 3: Failing tests `GltfBlenderExportTests`:** `box_f.glb`: bounds x in [-1, 1], y in [-0.5, 0.5], z in [-0.5, 0.5] within 1e-4 (Blender Z up becomes Y; Blender -Y front becomes +Z), one texture layer, the vertices of the front face (z = +0.5) have u increasing as Bolt x **decreases**... derive the expected sign from glTF's rule (front seen from +Z, unmirrored) and state it in the test's comment; `tree.glb`: names, parents, "arm" position (-1, 2, 0) (Blender (1, 0, 2): glTF (1, 2, 0): Bolt (-1, 2, 0)), "hand" scale 0.5; `strip.glb`: one skinned model, 3 joints, 2 sequences named in file order with lengths 30 and 20, and at "bend" frame 30 the top row's vertices (through `Bones.PoseMatrices`) are where a 60 degree bend about the second joint puts them, within 1e-3.
- [ ] **Step 4: Run; fix the loader where Blender's files show it wrong.** A disagreement here outranks the hand-written fixtures: fix the loader, then fix the fixture or test that agreed with the bug.
- [ ] **Step 5: Picture tests** (`GltfSmokeTests`, skipped without a graphics device like their neighbours): `box_f.glb` seen from in front of its front (camera at (0, 0, 3) in Bolt space turned to look along -Z, one light as the neighbours set up); the strip at sequence 0 frame 30 and sequence 1 frame 20 with `SetAnimTime`. Record with `BOLT_RECORD_BASELINES=1`.
- [ ] **Step 6: Report for the controller:** the three recorded baselines beside Blender's three renders. The controller compares them by eye (the F reads the right way round, the strip bends the same way) before the baselines are committed.
- [ ] **Step 7: Run** `--filter FullyQualifiedName~Gltf` in both test projects: PASS. **Commit** `glTF: Blender-exported fixtures and picture tests`.

### Task 11: Documentation, report, full run

**Files:**
- Modify: `docs/blitz-differences.md` (the list of what Blitz3D does not have: glTF loading; the loading section near line 193: the formats, then a "glTF" block: the axis rule, 60 frames per second, animation *i* is sequence *i*, animate and copy the entity `LoadAnimMesh` returned, the materials table in words, what is ignored (the spec's non-goals), the limits table, the debug line), `README.md` (lines about 59 and 534 where formats are listed; one paragraph on glTF under "Loading models"), the help pages under `docs/help` that list model formats for `LoadMesh` / `LoadAnimMesh` / `LoadAnimSeq` (search for `.b3d`), `docs/third-party.md` (check Task 4's row), `docs/superpowers/specs/2026-12-06-gltf-loader-design.md` (status line: approved 2026-12-06)
- Create: `docs/reports/gltf-loader.md` (what was built, the package facts, what is ignored, the limits, the three pictures beside Blender's, test counts, open points for the owner: `Fox.glb` not taken; baselines are Windows ones)

- [ ] **Step 1: Write the docs** in the repo's plain style (short sentences; no word "simply").
- [ ] **Step 2: `dotnet build`**: 0 warnings, 0 errors.
- [ ] **Step 3: `dotnet test --no-build --blame-hang --blame-hang-timeout 10m`** in the background: all green. Put the totals in the report.
- [ ] **Step 4: Commit** `glTF: documentation and report`.
