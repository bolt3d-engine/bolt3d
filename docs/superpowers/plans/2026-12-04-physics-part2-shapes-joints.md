# Physics Part 2 (3D shapes and joints) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Blitz program can give an entity a hull, polygon or terrain body and join bodies with ball, hinge, fixed and spring joints (`CreateHingeJoint door, 0, x,y,z, 0,1,0 : JointLimits hinge, 0, 90`).

**Architecture:** `Bolt.Physics` gains a shape pipeline (`ShapeBuilder.Build`) that makes Bepu `ConvexHull` and `Mesh` shapes from an entity's own vertices or a terrain's grid, and a `JointSet` that owns Bepu constraints and takes them out and puts them back as bodies leave and return. `Bolt.Blitz` gets one new command class (`JointCommands`) beside `PhysicsCommands`. `Bolt` gains one counter on `Terrain`.

**Tech Stack:** .NET 10, BepuPhysics + BepuUtilities 2.5.0-beta.33 (pinned exactly, already referenced), xUnit 2.9.3.

**Spec:** `docs/superpowers/specs/2026-12-03-physics-design.md` (read it first; the 3D table, "3D: shapes", "Runtime errors"). Part 1 as built: `src/Bolt.Physics/`, `src/Bolt.Blitz/Runtime/Commands/PhysicsCommands.cs`. Measurements: `spikes/physics-trial/RESULTS.md` (follow-up trial: hulls, hinge) and `BepuFollowUp.cs` (`Hinge`: working `Hinge` + `TwistLimit` code), `BepuTrial.BuildTerrain` (mesh winding).

**Scope:** Part 2 of the design's three parts: hull (5), polygons (2), terrain bodies, the four joints, `JointLimits`, `FreeJoint`. Part 3 (2D) is built in parallel on another branch from `cedca3f`; see "Files shared with the other part".

## Global Constraints

- Never modify, run or commit anything under `Original/`, `My Code/`, `External/`, `.superpowers/`. Push nothing. Merge nothing into `main`.
- Build must end with `0 Warning(s)` and `0 Error(s)`: `dotnet build Bolt.sln -c Release` (warnings are errors).
- A program that uses no physics command behaves exactly as today and never loads `Bolt.Physics.dll`, `BepuPhysics.dll` or `BepuUtilities.dll`.
- The compiler stays on `System.Linq.Expressions`; commands are `[BlitzCommand]` static methods in a `[BlitzCommands]` class. `BlitzProgram.cs:47` already merges every registered command into the compiler's table, so no command list file changes.
- Angles in degrees at the command surface. No string constants as arguments.
- Every runtime error is a `BlitzRuntimeException` whose message is given verbatim in this plan.
- Physics steps on one thread, in fixed steps, never reading a clock: the same program gives the same numbers every run.
- No gravity until the program calls `WorldGravity`.
- A program's own function may replace a physics command, exactly as it may replace `Rnd` today (owner's decision, corrected 2026-12-03).
- Tests make no sound and do not move the real mouse. Never kill processes by name.
- Commit after every task; messages end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`.
- Part 2's own:
  - Shapes are prepared on one thread (no `ThreadDispatcher`): a multi-threaded `Mesh` build gives a different tree each run (measured, below), which would break "same program, same numbers" **(planner's call)**.
  - No value that is not finite reaches Bepu from a vertex, a terrain height, a joint argument or an entity matrix; a triangle of no area is left out of a mesh.
  - Every Bepu shape Bolt removes is removed with `Shapes.RemoveAndDispose(index, pool)`, never `Shapes.Remove` (a mesh's buffers would stay taken until `Graphics3D`; measured, below). This includes Part 1's two call sites.
  - Every joint's constraints leave the solver before either of its bodies does, and a body's per-handle table entries are handled as Part 1 handles them (`Disown`); the hidden world body is in no table.

## Review Focus

1. **The default shape of a static mesh.** A `CreateCube` ground (`EntityBody ground, 0`) must stay a solid box. Any other static mesh (a loaded level, a cylinder, a cube whose mesh was edited) becomes a one-sided, hollow shell of triangles, and that shell must still hold a fast small ball. Test: Task 1 (`Auto_on_a_static_entity_follows_how_it_was_made`, `A_fast_small_sphere_does_not_pass_through_a_polygon_ground`, and all Part 1 suites unchanged).
2. **A mirrored mesh** (`ScaleEntity floor, 1, 1, -1` or a negative parent scale): the solid side must be the side Bolt draws. Test: Task 1 (`A_mirrored_mesh_is_solid_on_the_side_it_is_drawn`).
3. **A jointed body hidden, rescaled, replaced or freed mid-swing, or its partner freed**: no stale Bepu handle and no crash. The joint waits, comes back, or is removed as the rules below say, and `FreeJoint` afterwards is harmless. Tests: Task 4 (library), Task 6 (`A_hidden_door_keeps_its_hinge`, `FreeEntity_removes_the_joint_and_FreeJoint_then_does_nothing`).
4. **`ModifyTerrain` every frame on a large terrain**: one rebuild per `UpdateWorld` however many points changed, and memory does not grow. Test: Task 3 (`Several_ModifyTerrain_calls_rebuild_once`, `Rebuilding_a_terrain_does_not_grow_memory`).
5. **Arguments that would break Bepu without a message**: spring frequency 0 (Bepu gives NaN positions: measured), a flat or tiny mesh given shape 5 (Bepu throws `ArgumentException`: measured), a hinge axis of 0,0,0, NaN anywhere. Tests: Task 6 `Errors` theory; library: Tasks 2 and 5.

---

## File Structure

| File | Responsibility |
|---|---|
| `src/Bolt/Scene/Terrain.cs` (modify) | `HeightChanges` counter |
| `src/Bolt/Scene/Model.cs`, `Surface.cs`, `Primitives.cs` (modify) | `MadeAsCube` marker, cleared by any geometry edit |
| `src/Bolt.Physics/ShapeBuilder.cs` (modify) | shape choice, refusals, `Build` for every shape, hull reduction, triangle extraction |
| `src/Bolt.Physics/BodyRefusedException.cs` (create) | `BodyRefusal`, `BodyRefusedException` |
| `src/Bolt.Physics/EntityBody.cs` (modify) | `Joints`, `SourceVersion`, `TriangleCount`, `HullPointCount` |
| `src/Bolt.Physics/BodySync.cs` (modify) | rebuilds through `Build`, `RemoveAndDispose`, joints out before bodies, `MakeKinematic` |
| `src/Bolt.Physics/PhysicsWorld.cs` (modify) | build before replace, joint API, test probes |
| `src/Bolt.Physics/Joints.cs` (create) | `Joint`, `JointKind`, `JointSet`, the world body |
| `src/Bolt.Physics/Callbacks.cs` (modify) | jointed pairs make no contacts |
| `src/Bolt.Blitz/Runtime/Commands/PhysicsCommands.cs` (modify) | `EntityBody` shapes 2 and 5, refusal messages, `Closing` forgets joint handles |
| `src/Bolt.Blitz/Runtime/Commands/JointCommands.cs` (create) | the six joint commands, `JointHandle`, `JointBridge` |
| `tests/Bolt.Physics.Tests/ShapeScene.cs` (create) | helpers: floor quad, terrain, fast shot |
| `tests/Bolt.Physics.Tests/PolygonTests.cs`, `HullTests.cs`, `TerrainBodyTests.cs`, `JointTests.cs`, `HingeSpringTests.cs` (create) | library tests |
| `tests/Bolt.Tests/Scene/TerrainHeightChangesTests.cs` (create) | the seam |
| `tests/Bolt.Blitz.SmokeTests/PhysicsShapeJointCommandsTests.cs` (create) | commands through Blitz programs |
| `samples/blitz/physics3d.bb` (modify) | the door and the other joints |
| `docs/blitz-differences.md` (modify) | six commands, shape and joint notes |

---

### Task 1: Shape pipeline and polygon bodies

**Files:**
- Create: `src/Bolt.Physics/BodyRefusedException.cs`, `tests/Bolt.Physics.Tests/ShapeScene.cs`, `tests/Bolt.Physics.Tests/PolygonTests.cs`, `tests/Bolt.Tests/Scene/MadeAsCubeTests.cs`
- Modify: `src/Bolt/Scene/Model.cs` (`MeshData.MadeAsCube`, `Model.MadeAsCube`), `src/Bolt/Scene/Surface.cs` (`GeometryChanged` clears it), `src/Bolt/Scene/Primitives.cs` (`CreateCube` sets it), `src/Bolt.Physics/ShapeBuilder.cs`, `EntityBody.cs`, `BodySync.cs`, `PhysicsWorld.cs`, `src/Bolt.Blitz/Runtime/Commands/PhysicsCommands.cs` (only the `TryMeasure` call in `PhysicsBridge.SetBody` gains the mass), `tests/Bolt.Physics.Tests/BodyTests.cs` (`Polygons_and_hull_are_not_supported_yet` becomes `Hull_is_not_supported_yet`: hull only)

**Interfaces:**
- Consumes (Part 1): `PhysicsWorld.SetBody(Entity, float, BodyShape)`, `RemoveBody(Entity)`, `BodySync.PoseOf/RotationOf/Placeable/Prepare/TakeOut/Add`, `EntityBody.Centre/Scale/Seen/Out/Kinematic/ShapeIndex`, `Surface.Vertices` / `Surface.Triangles` (internal spans; a triangle naming a vertex that does not exist is skipped, as the surface's own rule), `Model.IsMesh`, `Model.Mesh.Box`, `Model.Mesh.Surfaces`.
- Produces in `Bolt` (the controller's ruling: a static `CreateCube` stays a solid box):

```csharp
// MeshData (Model.cs): true from the end of Primitives.CreateCube until the mesh's geometry is first edited
internal bool MadeAsCube;
// Model: the mesh's marker; copies share the mesh, so CopyEntity keeps it (and an edit through any copy clears it for all)
internal bool MadeAsCube => Mesh.MadeAsCube;
```

- The mesh layer has a single place every geometry edit passes through: `Surface.GeometryChanged()`, which bumps `MeshData.GeometryChanges`. Every vertex or triangle edit calls it: `AddVertex`, `VertexCoords`, `AddTriangle`, `ClearSurface`, `AddRaw` (`AddMesh`), `SetCoordsAndNormal` (`ScaleMesh`, `RotateMesh`, `PositionMesh`, `FitMesh`), `SetRawTriangle` (`FlipMesh`). It also sets `Mesh.MadeAsCube = false`. `CreateCube` sets the marker after it has built its vertices and triangles. Normal, colour, texture and brush edits (`UpdateNormals`, `PaintMesh`, `EntityColor`) do not clear it. A `CreateSurface` on the cube adds no geometry and does not clear it either; the first `AddVertex` into it does.
- Produces (namespace `Bolt.Physics`):

```csharp
public enum BodyRefusal { MustBeStatic, NoMesh, TerrainTooLarge, FlatHull, JointToStatic }
public sealed class BodyRefusedException : InvalidOperationException
{
    public BodyRefusedException(BodyRefusal reason);   // Message = the library text below
    public BodyRefusal Reason { get; }
}
// ShapeBuilder (internal static)
internal readonly record struct Measured(BodyShape Shape, Vector3 Size, Vector3 Centre, bool Terrain);
internal readonly record struct Built(TypedIndex Shape, BodyInertia Inertia, Vector3 Centre, int Version, int Count);
internal static BodyRefusal? Refusal(Entity entity, BodyShape shape, float mass);       // never throws
internal static Measured? TryMeasure(Entity entity, BodyShape shape, float mass);      // null only for no size
internal static Built Build(Simulation simulation, BufferPool pool, Entity entity, in Measured measured, float mass);
// EntityBody (internal)
internal int TriangleCount { get; set; }        // triangles in the Bepu mesh (0 for other shapes)
internal int SourceVersion { get; set; }        // Task 3: terrain HeightChanges at build
// PhysicsWorld (internal, for tests)
internal ulong PoolBytes { get; }               // BufferPool.GetTotalAllocatedByteCount(), 0 before the first body
internal int ShapesBuilt { get; }               // Build calls that made a hull or mesh
internal IReadOnlyList<(Vector3 A, Vector3 B, Vector3 C)> WorldTriangles(EntityBody body);  // the Bepu mesh's triangles, in Bepu's corner order, placed by the body's pose
```

- Library messages of `BodyRefusedException` (the command prefixes `EntityBody: `):

| Reason | Message |
|---|---|
| `MustBeStatic` | `polygons and terrain cannot move; give it mass 0 or shape 5` |
| `NoMesh` | `shapes 2 (polygons) and 5 (hull) need an entity with a mesh` |
| `TerrainTooLarge` | `a terrain larger than 1024 x 1024 cannot have a body` |
| `FlatHull` | `a hull needs a mesh with volume, not one that is flat or in a line` |
| `JointToStatic` | `this entity is joined to a static body or the world; free the joint before giving it mass 0` |

- Shape choice (`Refusal` and `TryMeasure` resolve `Auto` the same way). "Mesh model" = `Model` with `IsMesh` true. "Has triangles" = at least one triangle whose three corners exist. Terrains are Task 3: until then a `Terrain` keeps Part 1's behaviour.

| Entity | shape 0, mass 0 | shape 0, mass > 0 | 2 | 5 | 1, 3, 4 |
|---|---|---|---|---|---|
| model with `MadeAsCube` | Box | Box | Polygons if mass 0, else `MustBeStatic` | Hull (Task 2) | Part 1 |
| model with `MadeAsSphere` | Sphere | Sphere | as the next row | Hull (Task 2) | Part 1 |
| any other mesh model with triangles | Polygons | Part 1 (box) | Polygons if mass 0, else `MustBeStatic` | Hull (Task 2) | Part 1 |
| mesh model without triangles, or not a mesh model | Part 1 | Part 1 | `MustBeStatic` if mass > 0, else `NoMesh` | Task 2 | Part 1 |

- `Refusal` order: `MustBeStatic`, `NoMesh`, `TerrainTooLarge`. `PhysicsWorld.SetBody` order: mass (Part 1), parent (Part 1), `Refusal` (throws `BodyRefusedException`), no size (Part 1's `InvalidOperationException("the entity has no size")`), `JointToStatic` (Task 4), then `Build` (may throw `FlatHull` or `NoMesh`, Task 2 and below). Nothing is changed before `Build` returns: the new shape is built first, then the old body is removed (its shape with `RemoveAndDispose`), then the new `EntityBody` is made with `Built.Centre`.
- Size for Polygons (and Hull, Terrain later): `Size` = the mesh box's extents times `Abs(GetScale(true))`, which may be 0 on an axis (a flat floor); `TryMeasure` returns null only when the world scale has a component that is 0 or not finite.
- Shape space (one rule for every mesh and hull point): with `M = entity.WorldMatrix`, `Q = BodySync.RotationOf(M, entity.GetScale(true))` and `C` = the measured centre in entity space, a vertex `v` (entity space) goes to `s = Vector3.Transform(Vector3.Transform(v, M) - Vector3.Transform(C, M), Quaternion.Conjugate(Q))`. The body's pose stays Part 1's `PoseOf(entity, Centre)`, so the shape lies exactly where the entity is drawn, mirroring and shear included.
- Winding **(verified)**: Bepu collides with a triangle seen clockwise in right-handed coordinates. Blitz draws a triangle `(v0, v1, v2)` from the side where it is clockwise in Blitz's left-handed view. So each Blitz triangle becomes `new Triangle(s0, s2, s1)`, always. No determinant correction: Bolt does not flip culling for a mirrored model, so the drawn side flips with the mirrored corners, and so does this.
- A triangle whose shape-space corners are not finite, or whose `Cross(s1 - s0, s2 - s0).LengthSquared()` is not above 0, is left out. If none is left, `Build` throws `NoMesh`.
- Polygons use the vertex positions as stored in the surfaces: a skinned (boned) or animated model gives its bind pose, and the body does not follow the animation **(planner's call)**. Mesh edits after `EntityBody` (`VertexCoords`, `PositionMesh`) are not followed until the shape is next rebuilt (`ScaleEntity`, or `EntityBody` again) **(planner's call)**.
- `Build` for Polygons: `pool.Take<Triangle>(n, out var buffer)`, `new Mesh(buffer, Vector3.One, pool)` (no dispatcher), `Built.Centre = C` (the mesh box centre), `Count` = triangles kept. Static polygon bodies are Bepu statics, kinematic once moved (Part 1's path; Bepu takes a mesh on a kinematic body).
- `BodySync.Prepare` and `Resize` take the `BufferPool` and rebuild through `Build`; `Prepare` calls `TryMeasure(entity, body.Requested, body.Mass)`. `PhysicsWorld.RemoveBody` and `Resize` dispose the old shape with `simulation.Shapes.RemoveAndDispose(old, pool)`.

- [ ] **Step 1: Write the failing tests.** `ShapeScene.Floor(world, half)` is a mesh with one surface, vertices `(-h,0,-h), (-h,0,h), (h,0,h), (h,0,-h)` and triangles `(0,1,2), (0,2,3)`, so Blitz draws it from above. `ShapeScene.Shot(...)` is the trial's fast sphere (radius 0.1, 300 units/s at 45 degrees down).

```csharp
// MadeAsCubeTests (Bolt.Tests)
[Fact] public void Only_CreateCube_marks_a_mesh_and_a_copy_shares_the_mark()   // cube true, sphere and CreateMesh false, CopyEntity of a cube true
[Fact] public void Any_geometry_edit_clears_the_mark()
{   // a theory over: VertexCoords, AddVertex, AddTriangle, PositionMesh, ScaleMesh, RotateMesh, FitMesh, FlipMesh,
    // AddMesh(other, cube), ClearSurface: each clears it on the cube and on its copy;
    // UpdateNormals, PaintMesh, EntityColor, CreateSurface leave it set
}

// PolygonTests
[Fact] public void Auto_on_a_static_entity_follows_how_it_was_made()
{   // static CreateCube scaled (10,0.5,10): Shape Box, Size (20,1,20); static CreateSphere: Sphere;
    // static CreateCylinder: Polygons, TriangleCount > 0; static cube after PositionMesh 0,0,0 (an edit): Polygons, TriangleCount 12;
    // static cube with BodyShape.Polygons: Polygons; dynamic cube: Box
}
[Fact] public void Bepu_sees_each_triangle_from_the_side_Blitz_draws()
{   // Floor(5) static: every WorldTriangles entry has Cross(B - A, C - A).Y < 0 (Bepu solid from above, measured winding);
    // mutation caught: corners passed in Blitz order give .Y > 0
}
[Fact] public void A_box_rests_on_a_polygon_ground_as_on_a_box()
{   // g 9.81, ground cube scaled (10,0.5,10) static with BodyShape.Polygons, box side 1 mass 1 dropped from y 3: after 3 s centre y within 0.02 of 1.0, asleep
}
[Fact] public void Polygons_are_solid_on_the_drawn_side_only()
{   // Floor(5) at y 0, no gravity: a sphere (diameter 1) at y 3 moving down at 5 stops with centre y within 0.02 of 0.5;
    // a sphere at y -3 moving up at 5 is above y 2 after 1.5 s (passed through)
}
[Fact] public void A_mirrored_mesh_is_solid_on_the_side_it_is_drawn()
{   // the same with Floor scaled (1,1,-1) (Bolt then draws it from below): the ball from above passes (below y -2 after
    // 1.5 s); the ball from below stops with centre y within 0.02 of -0.5
}
[Fact] public void A_fast_small_sphere_does_not_pass_through_a_polygon_ground()
{   // ground cube scaled (20,0.5,20) static with BodyShape.Polygons (top at 0.5), g 9.81, ShapeScene.Shot: over 120 updates the sphere's centre never goes below 0.5 - 0.1
}
[Fact] public void Dynamic_polygons_and_polygons_without_triangles_are_refused()
{   // cube, mass 1, Polygons -> BodyRefusedException Reason MustBeStatic, Message as the table;
    // pivot mass 0 Polygons -> NoMesh; CreateMesh with 3 vertices and no triangle, mass 0, Polygons -> NoMesh;
    // a mesh whose only triangle has two equal corners -> NoMesh; with one good triangle as well -> builds, TriangleCount 1;
    // a refused SetBody leaves an earlier body of the entity in place (BodyOf unchanged)
}
[Fact] public void ScaleEntity_rebuilds_a_polygon_body()
{   // Floor(5) static; SetScale(2,1,1); one Update: ShapesBuilt grew by 1; a ball dropped at x 8 rests on it (y within 0.02 of 0.5)
}
[Fact] public void Replacing_and_removing_polygon_bodies_returns_their_memory()
{   // ground cube scaled (10,0.5,10): SetBody(ground, 0, BodyShape.Polygons) 50 times, then RemoveBody: PoolBytes after the 50th equals PoolBytes after the 3rd;
    // mutation caught: Shapes.Remove instead of RemoveAndDispose grows it (measured 9.3 MB to 66 MB for a 64 x 64 mesh)
}
[Fact] public void A_moved_polygon_static_carries_what_stands_on_it()   // Part 1's platform test with the platform given BodyShape.Polygons
```

- [ ] **Step 2: Run; expect failures.** `dotnet test tests/Bolt.Physics.Tests -c Release --filter PolygonTests`
- [ ] **Step 3: Implement** the `MadeAsCube` marker, `BodyRefusedException`, the shape choice, `Build` for the Part 1 shapes and Polygons, the reordered `SetBody`, `RemoveAndDispose` at both call sites, the probes.
- [ ] **Step 4: Run all of `tests/Bolt.Tests`, `tests/Bolt.Physics.Tests`, `tests/Bolt.Blitz.SmokeTests --filter Physics` and `tests/Bolt.Blitz.SmokeTests --filter DemoTests`.** Every Part 1 test must pass unchanged: their static grounds and platforms are `CreateCube` models and stay boxes. A Part 1 test that fails is a finding: do not loosen it; report it with numbers.
- [ ] **Step 5: Commit** `feat(physics): polygon bodies; a static mesh other than a cube or sphere is its own triangles`

---

### Task 2: Hull bodies

**Files:**
- Create: `tests/Bolt.Physics.Tests/HullTests.cs`
- Modify: `src/Bolt.Physics/ShapeBuilder.cs`, `EntityBody.cs`, `tests/Bolt.Physics.Tests/BodyTests.cs` (delete `Hull_is_not_supported_yet`)

**Interfaces:**
- Consumes: Task 1.
- Produces:

```csharp
internal const int MaxHullPoints = 64;
internal static Vector3[] ReduceHullPoints(ReadOnlySpan<Vector3> points);   // the algorithm below
internal int HullPointCount { get; set; }   // on EntityBody: points given to Bepu (0 for other shapes)
```

- Hull points of a mesh model: every vertex of every surface (`Coords`), surface by surface and vertex by vertex, used or not by a triangle. A model with no vertex, or anything that is not a mesh model (and not a terrain, Task 3), is refused `NoMesh`. Shape 5 is allowed at any mass.
- **Reduction (planner's call)**, deterministic, in entity space, before the shape-space transform:
  1. Drop exact duplicates (`==`), keeping the first. If at most 64 points remain, return them in order.
  2. Otherwise let `c` and `h` be the centre and half extents of their box (a component of `h` that is 0 becomes 1), and `q_i = (p_i - c) / h`.
  3. For `k = 0 .. 63`, in double: `y = 1 - (2k + 1) / 64`, `r = Math.Sqrt(1 - y * y)`, `phi = k * 2.399963229728653` (the golden angle), `d_k = (float)(r cos phi, y, r sin phi)`. Pick the index `i` with the largest `Vector3.Dot(q_i, d_k)`; only a strictly larger dot replaces the best, so ties go to the lowest index.
  4. Return the picked points in `k` order, each once.
  Every point kept is a corner of the mesh's own hull (a support point), so the reduced hull lies inside the true one and touches it 64 times. No randomness; the same mesh gives the same points every run.
- `Build` for Hull: transform the reduced points to shape space (Task 1 rule, `C` = mesh box centre), then `new ConvexHull(points, pool, out var g)`. Fewer than 4 points, or Bepu's `ArgumentException` ("is it degenerate?"), gives `BodyRefusedException(FlatHull)`. `Built.Centre` = the entity-space point whose world position is `Transform(C, M) + Transform(g, Q)`, found with `Matrix4x4.Invert(M)`. Inertia: `hull.ComputeInertia(mass)` for mass > 0. The centre stays fixed when `ScaleEntity` rebuilds the hull (it scales with the entity).
- A rebuild (rescale) costs as much as the first build: under 1.5 ms for 64 points.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void A_cube_mesh_reduces_to_its_8_corners() // CreateCube's 24 vertices -> 8 points, the distinct corners in first-seen order
[Fact] public void At_most_64_points_are_kept_and_the_same_every_time()
{   // 2000 points on a unit sphere (Fibonacci, deterministic): result count in 32..64, every point is an input point,
    // a second call gives the same sequence; 64 distinct points come back unchanged and in order; 65 give at most 64
}
[Fact] public void A_hull_stack_stands_like_a_box_stack()   // Part 1's StackTests stack (s 1, g 9.81) with BodyShape.Hull on each box: same limits, all asleep after 10 s
[Fact] public void A_round_mesh_hull_rests_close_to_its_radius()
{   // CreateSphere(32) (more than 64 vertices), radius 1, mass 1, Hull, dropped on a static ground: HullPointCount <= 64;
    // after 5 s its centre is between 0.93 and 1.01 above the ground top. Mutation caught: keeping the first 64 vertices
    // (a cap of the sphere) rests far lower
}
[Fact] public void An_off_centre_mesh_hull_rests_where_it_is_drawn()   // cube mesh moved +5 in x (PositionMesh), Hull, mass 1: EntityX unchanged within 0.01 at rest
[Fact] public void A_flat_or_thin_mesh_is_refused()
{   // Floor(5) with Hull -> BodyRefusedException FlatHull; a mesh of 3 vertices -> FlatHull; 4 points on a line -> FlatHull;
    // CreateMesh() with no vertex, Hull -> NoMesh; a pivot, Hull -> NoMesh; after each, BodyCount unchanged
}
[Fact] public void ScaleEntity_rebuilds_a_hull()   // dynamic hull cube resting, SetScale x2: ShapesBuilt grew by 1, rests 1 unit higher within 0.05
[Fact] public void A_static_hull_holds_a_box()     // static cube with Hull, box dropped on it rests on top
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run all physics tests; expect pass.**
- [ ] **Step 5: Commit** `feat(physics): hull bodies from at most 64 of the mesh's points`

---

### Task 3: Terrain bodies

**Files:**
- Create: `tests/Bolt.Physics.Tests/TerrainBodyTests.cs`, `tests/Bolt.Tests/Scene/TerrainHeightChangesTests.cs`
- Modify: `src/Bolt/Scene/Terrain.cs`, `src/Bolt.Physics/ShapeBuilder.cs`, `BodySync.cs`

**Interfaces:**
- Consumes: Tasks 1 and 2; `Terrain.Size`, `Terrain.GetHeight(x, z)`, `Terrain.ChunkCells`, `Terrain.ChunksPerSide`, `Terrain.ChunkVertexCount`, `Terrain.ChunkTriangleCount`, `Terrain.BuildChunk(cx, cz, Span<Vertex3D>, Span<uint>)` (all internal or public, existing).
- Produces:

```csharp
// Terrain (src/Bolt): bumped by every SetHeight whose x and z are in 0..Size (ModifyTerrain), whatever the value
internal int HeightChanges { get; private set; }
// ShapeBuilder
internal const int MaxTerrainSize = 1024;
internal static bool IsStale(EntityBody body);   // a terrain body whose terrain's HeightChanges differs from SourceVersion
```

- A `Terrain` with shape 0 or 2: the terrain grid **(planner's call: every cell, two triangles each, exactly the triangles Bolt draws and Blitz collides with)**, built chunk by chunk from `BuildChunk`: positions are `Vertex3D.Position` (terrain space), and each index triple `(i0, i1, i2)` (Blitz front order) becomes `Triangle(s[i0], s[i2], s[i1])` after the shape-space transform. The solid side is the drawn one, the top in the terrain's own +Y **(planner's call)**. Centre `C = (Size/2, 0.5, Size/2)`, Size = `(Size, 1, Size) * Abs(scale)`. Mass > 0 with shape 0 or 2: `MustBeStatic`. `Size > 1024`: `TerrainTooLarge` whatever the shape, refused before anything is built. Shape 5: a hull of the grid points `(x, GetHeight(x, z), z)` for `z` then `x` in `0..Size`, reduced as in Task 2 (this is what the design's "give it mass 0 or shape 5" offers a terrain). Shapes 1, 3, 4: Part 1.
- `ModifyTerrain` after `EntityBody`: `Prepare` treats `IsStale(body)` like a new scale: the shape is rebuilt once at the next update, however many heights changed. `SourceVersion` is set from `HeightChanges` at every build. A hidden terrain is rebuilt when it returns.
- Cost: one thread, a full rebuild each time: 64 x 64 about 10 ms, 512 x 512 about 0.44 s, 1024 x 1024 about 0.86 s (measured).

- [ ] **Step 1: Write the failing tests.** `ShapeScene.Terrain(world, size, height)`: `CreateTerrain(size)`, every grid point set to `height`.

```csharp
// TerrainHeightChangesTests (Bolt.Tests)
[Fact] public void SetHeight_on_the_grid_bumps_HeightChanges_and_off_the_grid_does_not()   // (0,0) and (Size,Size): +1 each; (-1,0) and (Size+1,0): unchanged

// TerrainBodyTests
[Fact] public void A_terrain_body_is_the_drawn_grid()
{   // 4 x 4 terrain, heights set to a pattern (x*z mod 3)/3, scaled (2,3,2), moved (5,1,-2), turned 30 yaw:
    // TriangleCount 32; WorldTriangles equals, triangle by triangle, BuildChunk's triangles (i0, i2, i1) placed by the
    // entity's world matrix, within 1e-4
}
[Fact] public void A_ball_lands_on_a_terrain_and_a_ball_from_below_passes()
{   // 32 x 32 terrain, all heights 0.5 (stored 0.498039), scaled (1,4,1), moved (-16,0,-16): top at y 1.99216;
    // g 9.81, sphere diameter 1 dropped from 6 rests with centre y within 0.02 of 2.492; no gravity, one moving up at 5 from y -3 passes
}
[Fact] public void ModifyTerrain_after_EntityBody_is_followed_at_the_next_update()
{   // flat terrain body made at height 0; then every point set to 0.5; the ball dropped afterwards rests at 2.492 as above.
    // Mutation caught: no rebuild leaves it resting at 0.5
}
[Fact] public void Several_ModifyTerrain_calls_rebuild_once()   // 10 SetHeight then one Update: ShapesBuilt +1; one more Update with no change: +0
[Fact] public void Rebuilding_a_terrain_does_not_grow_memory()  // 64 x 64; 50 rounds of one SetHeight and one Update: PoolBytes after round 50 == after round 3
[Fact] public void A_terrain_must_be_static_unless_it_is_a_hull()
{   // mass 1, Auto -> MustBeStatic; mass 1, Polygons -> MustBeStatic; mass 1, Hull -> Shape Hull, HullPointCount <= 64, it falls under gravity
}
[Fact] public void A_terrain_larger_than_1024_is_refused()     // CreateTerrain(2048): TerrainTooLarge; ShapesBuilt and BodyCount unchanged
[Fact] public void Two_runs_on_a_terrain_give_identical_positions()   // three spheres rolling on a bumpy 64 x 64 terrain for 5 s, run twice: every position bit-equal
```

- [ ] **Step 2: Run; expect failures.** (`tests/Bolt.Tests --filter TerrainHeightChanges` and `tests/Bolt.Physics.Tests --filter TerrainBody`)
- [ ] **Step 3: Implement.** In `BodySync.Prepare` the early return for an unchanged matrix must come after the staleness check, so a stale terrain whose matrix is unchanged is still rebuilt (and, being static, put in place with Part 1's `Place`).
- [ ] **Step 4: Run all of `tests/Bolt.Tests` and `tests/Bolt.Physics.Tests`; expect pass.**
- [ ] **Step 5: Commit** `feat(physics): terrain bodies from the height grid, rebuilt after ModifyTerrain`

---

### Task 4: Joints: the set, the world body, ball and fixed joints

**Files:**
- Create: `src/Bolt.Physics/Joints.cs`, `tests/Bolt.Physics.Tests/JointTests.cs`
- Modify: `src/Bolt.Physics/PhysicsWorld.cs`, `BodySync.cs`, `EntityBody.cs`, `Callbacks.cs`

**Interfaces:**
- Consumes: Tasks 1 to 3; Part 1's `StepState.Related`, `PhysicsWorld.Disown/DisownStatic`, `BodySync.Move` (whose static-to-kinematic part becomes `MakeKinematic`).
- Produces:

```csharp
public enum JointKind { Ball, Hinge, Fixed, Spring }
public sealed class Joint
{
    public JointKind Kind { get; }
    public Entity Entity1 { get; }
    public Entity? Entity2 { get; }            // null: the world
    public bool Removed { get; }               // FreeJoint, a body freed or removed, or the world disposed
    internal bool Connected { get; }           // its constraints are in the solver now
    internal EntityBody Body1 { get; set; }    // followed through EntityBody again
    internal EntityBody? Body2 { get; set; }
    internal EntityBody? Other(EntityBody body);
}
// PhysicsWorld
public Joint CreateBallJoint(Entity entity1, Entity? entity2, Vector3 point);
public Joint CreateFixedJoint(Entity entity1, Entity? entity2);
public void FreeJoint(Joint joint);            // a removed joint: nothing
public int JointCount { get; }                 // joints not removed
internal bool JoinedToStatic(Entity entity);   // its body has a joint whose other side is static or the world
// EntityBody
internal List<Joint> Joints { get; }
// JointSet (internal sealed, one per PhysicsWorld)
internal const float Stiffness = 240;          // SpringSettings(240, 1) for ball, hinge, fixed and limits (verified below)
internal void Disconnect(EntityBody body);      // its connected joints leave the solver (dynamic sides woken first)
internal void ConnectWaiting();                 // every joint not removed and not connected whose bodies are both in: constraints added
internal void Remove(EntityBody body);          // the body is going: its joints are disconnected and Removed
internal void Move(EntityBody from, EntityBody to);   // EntityBody again: joints follow the new body
internal void Clear();                          // Dispose: every joint Removed
```

- Exceptions (library): `ArgumentException` for an entity of another world; `InvalidOperationException` messages `this entity has no body` (entity1, then entity2), `an entity cannot be joined to itself`, `two static bodies cannot be joined` (the world is static); `ArgumentOutOfRangeException` for a point that is not finite. Checked in that order, before anything changes.
- **Bodies:** Bepu side A is entity2 (or the world body), side B is entity1. The world body is one kinematic Bepu body with no shape at the origin, identity rotation, made with the first joint to the world and freed with the simulation. It is in no owner, friction or bounce table and is not counted in `BodyCount`. A static body that gets a joint becomes a kinematic body at once (`BodySync.MakeKinematic`, then `DisownStatic`), as a moved static does in Part 1. It stays kinematic after the joint goes. A static body that is out of the simulation is only marked `Kinematic` and comes back as one.
- **What is stored at creation** (from each entity's current `M`, `Q`, world centre `W = Transform(Centre, M)`; the world side has `M = I`, `Q = I`, `W = 0`): Ball: the point `P` in each side's entity space, `Transform(P, Invert(M))`, so the anchor follows a rescale. Fixed (**planner's call: entity1 held to entity2 as they stand, centre to centre**): entity1's centre in entity2's space, `Transform(W1, Invert(M2))`, and `R = Conjugate(Q2) * Q1`.
- **Connecting** (`ConnectWaiting`) computes each body offset from current matrices: `offset = Transform(Transform(stored, M) - W, Conjugate(Q))`; the world side's offset is the world point itself. Ball: `BallSocket { LocalOffsetA, LocalOffsetB, SpringSettings = new(240, 1) }`. Fixed: `Weld { LocalOffset = offset of entity1's stored centre on side A, LocalOrientation = R, SpringSettings = new(240, 1) }`. Dynamic sides are woken before `Solver.Add` and before `Solver.Remove`.
- **When things happen to a jointed body:**
  - It leaves the simulation (hidden, zero size, matrix not finite): `BodySync.TakeOut` calls `Disconnect` first. When it returns, `ConnectWaiting` (run after the `Prepare` loop of every update, and at the end of `SetBody` and of every `Create...Joint`) restores the joint from the stored anchors, with its new Bepu handle.
  - It is rescaled or its terrain rebuilt (`Resize`): disconnected and reconnected after the loop, so the anchors follow the new scale.
  - `EntityBody` again: the joints are kept and move to the new body **(planner's call)**, unless the new mass is 0 and a joint's other side is static or the world: then `SetBody` throws `BodyRefusedException(JointToStatic)` before anything changes.
  - `RemoveBody` (FreeEntityBody, FreeEntity through `EntityFreeing`): its joints are `Removed` and leave both bodies' lists.
  - `Dispose`: every joint `Removed`; their constraints and the world body go with the simulation.
- **Jointed pairs make no contacts (planner's call):** `StepState.Related(a, b)` is also true when `first.Joints` holds a joint whose `Other(first)` is `second`. The walk does not allocate. A door then never fights its frame at the hinge, and two jointed bodies never report a collision with each other.
- **What this does to Part 1 (checked):** `Contacts.Report` reads only the narrow phase's pair cache, which holds contact constraints only, so joint constraints never appear there, and the world body has no collidable, so it is in no pair. `BounceWorld` notes only from `ConfigureContactManifold`. Its energy budget measures every tracked dynamic body's kinetic energy across the solve, which now includes joint impulses: energy a spring joint stores counts as "removed" and can be lent to a bounce within the same 3-step window. This is accepted, as Part 1 accepted unrelated losses. The owner tables are untouched by joints.

- [ ] **Step 1: Write the failing tests** (`g` 9.81 unless stated)

```csharp
[Fact] public void A_ball_joint_holds_its_point()
{   // bar = cube scaled (0.5,2,0.5) (1 x 4 x 1), centre (0,8,0), mass 1, CreateBallJoint(bar, null, (0,10,0)), Spin (0,0,360):
    // over 10 s the bar's top-centre point stays within 0.01 of (0,10,0); JointCount 1; Connected
}
[Fact] public void A_fixed_joint_holds_a_heavy_part_on_a_light_one()
{   // a (mass 1) hung by a ball joint from the world, b (mass 10) 1.5 to its side, both turned 30 yaw first, CreateFixedJoint(b, a):
    // over 10 s b's centre stays within 0.02 of where a's pose puts it and the relative turn within 0.5 degrees
}
[Fact] public void Jointed_bodies_do_not_collide_with_each_other()
{   // no gravity: two unit cubes overlapping by 0.5, ball-jointed at the middle of the overlap: after 1 s both speeds < 0.01.
    // Mutation caught: without the Related check they fly apart
}
[Fact] public void A_joint_to_a_static_body_follows_it_when_it_moves()
{   // static beam cube, weight ball-jointed 1 below it; the beam moved +0.05 x per update for 60 updates:
    // the joint point on the weight within 0.05 of the beam's anchor; the beam's body is Kinematic
}
[Fact] public void Hiding_either_body_suspends_the_joint_and_showing_restores_it()
{   // pendulum of the first test: Hide bar -> Connected false, JointCount 1; 30 updates; Show; 60 updates: gap <= 0.01, Connected.
    // Same with a static beam as entity2 hidden and shown
}
[Fact] public void ScaleEntity_on_a_jointed_body_keeps_the_joint()   // bar scaled x2 in y: after 2 s its new top-centre within 0.02 of the anchor
[Fact] public void EntityBody_again_keeps_the_joint_and_refuses_two_statics()
{   // SetBody(bar, 5): Removed false, Connected, gap holds; SetBody(bar, 0) -> BodyRefusedException JointToStatic, bar still dynamic with mass 5
}
[Fact] public void Freeing_or_removing_either_body_removes_the_joint()
{   // FreeEntity(bar): Removed, JointCount 0, no exception; beam case: FreeEntity(beam) -> weight falls 4.9 within 5% in 1 s;
    // RemoveBody(beam) the same; FreeJoint on the removed joint does nothing
}
[Fact] public void FreeJoint_lets_go()   // weight falls after FreeJoint; Removed; a second FreeJoint does nothing
[Fact] public void A_resting_jointed_body_falls_asleep()   // weight hanging still under a static beam: asleep within 3 s
[Fact] public void Joint_arguments_are_checked()          // each exception and message above; NaN point; nothing created (JointCount 0)
[Fact] public void Dispose_removes_every_joint()          // two joints, physics.Dispose(): both Removed
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run all physics tests; expect pass.**
- [ ] **Step 5: Commit** `feat(physics): ball and fixed joints that follow their bodies out and back`

---

### Task 5: Hinge with limits, spring

**Files:**
- Create: `tests/Bolt.Physics.Tests/HingeSpringTests.cs`
- Modify: `src/Bolt.Physics/Joints.cs`, `PhysicsWorld.cs`

**Interfaces:**
- Consumes: Task 4.
- Produces:

```csharp
// PhysicsWorld
public Joint CreateHingeJoint(Entity entity1, Entity? entity2, Vector3 point, Vector3 axis);  // axis shorter than 1e-6 or not finite -> ArgumentOutOfRangeException
public Joint CreateSpringJoint(Entity entity1, Entity? entity2, float length, float frequency, float damping);
    // length < 0, frequency <= 0, damping < 0, or any not finite -> ArgumentOutOfRangeException
// Joint
public (float Min, float Max)? Limits { get; }                // degrees; null until set
public void SetLimits(float minDegrees, float maxDegrees);
    // not a hinge -> InvalidOperationException("only a hinge joint has limits"); Removed -> InvalidOperationException("the joint was removed with one of its bodies");
    // not finite or outside -180..180 -> ArgumentOutOfRangeException; min > max -> ArgumentOutOfRangeException
internal float Angle { get; }   // hinge: degrees about the axis since the joint was made (Bepu's twist measure, from the current poses)
```

- Hinge: stored at creation are the point (as for Ball), the unit axis `a` in each side's rotation frame (`Transform(a, Conjugate(Q))`), and the twist basis of each side, `Conjugate(Q) * Z(a)`, where `Z(a)` turns +Z onto `a` (identity when `a` is +Z, a half turn about X when -Z). Connected as `Hinge { LocalOffsetA/B, LocalHingeAxisA/B, SpringSettings = new(240, 1) }`, plus, while limits are set, `TwistLimit { LocalBasisA, LocalBasisB, MinimumAngle, MaximumAngle (radians), SpringSettings = new(240, 1) }`.
- **Angle sign (planner's call, verified):** the angle is entity1's turn relative to entity2 (or the world), right-handed about the axis as given (Bepu's and `System.Numerics`' sense). About `1,0,0` and `0,0,1` that is the way positive pitch and roll turn; about `0,1,0` it is the way a negative yaw turns (Part 1's yaw spin is about -Y). A door that should open as `TurnEntity door, 0, 90, 0` does is hinged on `0,-1,0`. This is open to the owner: see "Questions for the owner", question 1. Build it as written; choice (b) there would change only `Angle`, the stored twist bases and the documentation.
- `SetLimits` again replaces the limits **(planner's call)**: `Solver.ApplyDescription` on the existing `TwistLimit`, or `Solver.Add` when there is none. On a joint that is waiting (a body out), they are kept and applied when it connects. Limits are measured from where the joint was made, so a joint made outside them is pushed inside.
- Spring (**planner's call:** centre to centre): `DistanceServo(offsetA, Vector3.Zero, length, new SpringSettings(frequency, damping), ServoSettings.Default)`. `offsetA` is 0 for a body. For the world it is 0 too, so the fixed end is the world's centre, the point 0,0,0 **(planner's call)**. `frequency` is in oscillations per second, whatever the masses; `damping` is the damping ratio (0 none, 1 just no overshoot).

- [ ] **Step 1: Write the failing tests** (no gravity unless stated; `door` = cube scaled (1,2,0.1), mass 1, hinged to the world at its left edge `(x-1, y, z)` on axis (0,1,0))

```csharp
[Fact] public void A_hinged_door_turns_only_about_its_axis()
{   // Push 2 along +z at the free edge: after 1 s the hinge point within 0.01 of where it was, the door turned, pitch and roll within 0.5 degrees
}
[Theory] [InlineData(0,1,0)] [InlineData(1,1,0)] [InlineData(0,0,-1)] [InlineData(0.3f,-0.5f,0.8f)]
public void The_angle_is_right_handed_about_the_axis_as_given(float ax, float ay, float az)
{   // a box (1 x 2 x 3) turned (yaw 63, pitch -40, roll 17) first, hinged to the world through its centre on the axis;
    // angular velocity +axis * 1440 deg/s: Angle after one update is 24 within 0.5; with -axis: -24 within 0.5
}
[Theory] /* the same four axes */ public void JointLimits_hold_within_2_degrees_at_1440_degrees_per_second(float ax, float ay, float az)
{   // as above with SetLimits(-30, 45): over 3 s, for +axis and -axis, Angle stays in -32..47 (the design's test; measured -30.0..45.0)
}
[Fact] public void Limits_count_from_where_the_joint_was_made()   // door turned 60 yaw before the joint, SetLimits(0, 10), pushed: Angle never above 12
[Fact] public void JointLimits_again_replaces_them()              // SetLimits(0,10) then (-90,90), pushed: Angle above 30 within 2 s
[Fact] public void Limits_set_while_the_door_is_hidden_apply_when_it_returns()
[Fact] public void SetLimits_is_checked()   // Ball joint -> InvalidOperationException; (10,0), (-181,0), (NaN,0) -> ArgumentOutOfRangeException; removed hinge -> InvalidOperationException
[Theory] [InlineData(1f, 1f, 1.0f)] [InlineData(10f, 1f, 1.0f)] [InlineData(1f, 2f, 0.5f)]
public void A_spring_swings_at_its_frequency_whatever_the_mass(float mass, float frequency, float period)
{   // two bodies of that mass, centres 3 apart, length 2, damping 0: time between the 1st and 3rd crossings of distance 2 is period within 3%
    // (measured exactly 1.000 and 0.517)
}
[Fact] public void A_critically_damped_spring_does_not_overshoot()      // damping 1: distance never below 1.99, within 0.02 of 2 after 3 s
[Fact] public void A_spring_to_the_world_pulls_towards_the_origin()      // body at (5,0,0), length 2, f 2, damping 1: after 3 s its distance from 0,0,0 within 0.02 of 2
[Fact] public void Spring_and_hinge_arguments_are_checked()             // length -1, frequency 0, damping -1, NaN, axis 0,0,0 -> ArgumentOutOfRangeException; nothing created
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run all physics tests; expect pass.**
- [ ] **Step 5: Commit** `feat(physics): hinge joints with limits in degrees, spring joints`

---

### Task 6: The Blitz commands

**Files:**
- Create: `src/Bolt.Blitz/Runtime/Commands/JointCommands.cs`, `tests/Bolt.Blitz.SmokeTests/PhysicsShapeJointCommandsTests.cs`
- Modify: `src/Bolt.Blitz/Runtime/Commands/PhysicsCommands.cs`, `tests/Bolt.Blitz.SmokeTests/PhysicsCommandsTests.cs` (the `Errors` row for shape 2 becomes the `MustBeStatic` message), `tests/Bolt.Blitz.Tests/Commands/BuiltInSignatureTests.cs`, `docs/blitz-differences.md`, and any generated report or count test that fails only because six commands were added (`docs/reports/command-coverage.md` from `CommandCoverageReport`)

**Interfaces:**
- Consumes: Tasks 1 to 5; Part 1's `PhysicsCommands.Open` (made `internal`), `Finite` (made `internal`), `Blitz3DState.Entity(int)`, `HandleTable.Add/TryGet/Remove`.
- Produces:

```csharp
[BlitzCommand] public static int CreateBallJoint(BlitzRuntime runtime, int entity1, int entity2, float x, float y, float z)
[BlitzCommand] public static int CreateHingeJoint(BlitzRuntime runtime, int entity1, int entity2, float x, float y, float z, float ax, float ay, float az)
[BlitzCommand] public static int CreateFixedJoint(BlitzRuntime runtime, int entity1, int entity2)
[BlitzCommand] public static int CreateSpringJoint(BlitzRuntime runtime, int entity1, int entity2, float length, float frequency, float damping)
[BlitzCommand] public static void JointLimits(BlitzRuntime runtime, int joint, float min, float max)
[BlitzCommand] public static void FreeJoint(BlitzRuntime runtime, int joint)
internal sealed class JointHandle { internal object Joint = null!; }   // what the HandleTable holds; names no Bolt.Physics type
internal static void JointCommands.Forget(BlitzRuntime runtime);      // removes every joint handle of the run from the HandleTable
```

- `JointCommands` is a `[BlitzCommands]` class. It names no `Bolt.Physics` type in any field, signature or static constructor; everything physical goes through `internal static class JointBridge`, whose methods are `[MethodImpl(MethodImplOptions.NoInlining)]`, exactly as `PhysicsBridge`. Its run state (`runtime.State<RunState>()`) keeps the list of the run's joint handles.
- `PhysicsCommands.Closing` becomes: if `Used`, `try { PhysicsBridge.Dispose(world); } finally { JointCommands.Forget(runtime); }`. So `Graphics3D`, `Graphics`, `EndGraphics` and the end of the run forget joint handles exactly as they forget entity handles.
- `EntityBody`: the "not implemented yet" check is removed. `PhysicsBridge.SetBody` checks, in order: parent (Part 1), `ShapeBuilder.Refusal(entity, kind, mass)`, no size (`TryMeasure(entity, kind, mass)` is null), `physics.JoinedToStatic(entity)` when mass is 0, then `physics.SetBody` inside `try`; a `BodyRefusedException` from any of these becomes `BlitzRuntimeException("EntityBody: " + e.Message)`.
- Joint commands check, in order: 3D mode (`Open`); `state.Entity(entity1)`; `entity2` 0 is the world, anything else `state.Entity(entity2)`; every float `Finite` (in groups of three); the command's own value checks; then in the bridge: same entity, entity1 has a body, entity2 has a body, two statics. A handle is `runtime.Handles.Add(new JointHandle { Joint = joint })`, recorded in the run state, and returned.
- `JointLimits` / `FreeJoint`: `Open`; a handle that is not a `JointHandle` in the table is `Joint does not exist`. `FreeJoint` frees the joint (nothing if it was removed with a body **(planner's call)**), removes the handle from the table and the run state; using it again is `Joint does not exist`. `JointLimits` order: handle, `Finite`, not a hinge, removed, range, min above max.
- Messages, verbatim:

| Condition | Message |
|---|---|
| handle not a joint, freed, or of a closed 3D world | `Joint does not exist` |
| entity1 and entity2 the same entity | `<Cmd>: an entity cannot be joined to itself` |
| an entity without a body | `<Cmd>: this entity has no body; call EntityBody first` |
| both static (entity2 = 0 counts as static) | `<Cmd>: two static bodies (mass 0) cannot be joined; the world (0) counts as static` |
| a float not finite | `<Cmd>: every number must be finite` |
| hinge axis shorter than 0.000001 | `CreateHingeJoint: the axis must not be 0,0,0` |
| spring length below 0 | `CreateSpringJoint: length must be 0 or more` |
| spring frequency 0 or less | `CreateSpringJoint: frequency must be more than 0` |
| spring damping below 0 | `CreateSpringJoint: damping must be 0 or more` |
| `JointLimits` on a ball, fixed or spring joint | `JointLimits: only a hinge joint has limits` |
| `JointLimits` on a joint removed with a body | `JointLimits: the joint was removed with one of its bodies` |
| a limit outside -180..180 | `JointLimits: min and max must be between -180 and 180` |
| min above max | `JointLimits: min must not be above max` |
| each `BodyRefusal` | `EntityBody: ` + the Task 1 table's text |

- `BuiltInSignatureTests.BoltOwn` gains: `"CreateBallJoint -> %(% entity1, % entity2, # x, # y, # z)"`, `"CreateHingeJoint -> %(% entity1, % entity2, # x, # y, # z, # ax, # ay, # az)"`, `"CreateFixedJoint -> %(% entity1, % entity2)"`, `"CreateSpringJoint -> %(% entity1, % entity2, # length, # frequency, # damping)"`, `"JointLimits -> %(% joint, # min, # max)"`, `"FreeJoint -> %(% joint)"`.

- [ ] **Step 1: Write the failing tests** (same collection, traits, header `Graphics3D 320,240,0,2` and helpers as `PhysicsCommandsTests`; `Ground` as there, which stays a box)

```csharp
[Fact] public void A_hull_rock_falls_and_rests()            // CreateSphere(16) scaled 0.5, EntityBody rock,1,5 dropped on Ground: EntityY after 200 updates in 0.96..1.01 (top 0.5 + r 0.5 x 0.93..1.01)
[Fact] public void A_terrain_holds_a_ball_and_follows_ModifyTerrain()
{   // CreateTerrain(32), ModifyTerrain every point 0.5 after EntityBody t,0, ScaleEntity t,1,4,1, PositionEntity t,-16,0,-16:
    // a ball (CreateSphere scaled 0.5, mass 1) dropped from 8 prints EntityY in 2.47..2.51
}
[Fact] public void A_door_on_a_hinge_stops_at_its_limit()
{   // door = CreateCube scaled 1,2,0.1 at (1,2,0), EntityBody door,1; h = CreateHingeJoint(door,0, 0,2,0, 0,1,0); JointLimits h,0,45;
    // PushEntity door,0,0,-5, 2,2,0 (turns it positively about +Y); 120 updates: Print EntityYaw(door) in -47..-43
    // (positive about +Y is negative yaw); with axis 0,-1,0 and PushEntity door,0,0,5, 2,2,0 it prints 43..47
}
[Fact] public void A_ball_joint_holds_and_FreeJoint_lets_go()   // pendulum; handle printed > 0; after FreeJoint and 30 updates EntityY dropped by more than 1
[Fact] public void A_fixed_joint_carries_one_body_with_the_other()   // two crates welded, the lower pushed sideways: EntityDistance stays within 0.02 of where it started
[Fact] public void A_spring_joint_settles_at_its_length()      // CreateSpringJoint(a,b,3,2,1), no gravity, centres 5 apart: EntityDistance after 180 updates in 2.98..3.02
[Fact] public void A_hidden_door_keeps_its_hinge()             // HideEntity door : 30 updates : ShowEntity door : 60 updates: the hinge edge is within 0.02 of the hinge point; no error
[Fact] public void FreeEntity_removes_the_joint_and_FreeJoint_then_does_nothing()
{   // FreeEntity door : FreeJoint h -> no error; a second FreeJoint h -> "Joint does not exist"
}
[Fact] public void Graphics3D_again_forgets_joint_handles()     // h made, Graphics3D 320,240,0,2 again, FreeJoint h -> "Joint does not exist"
[Theory]  // one row per line of the message table, each with its exact message, for example:
[InlineData("c=CreateCube() : EntityBody c,1 : CreateBallJoint c,c,0,0,0", "CreateBallJoint: an entity cannot be joined to itself")]
[InlineData("c=CreateCube() : EntityBody c,0 : CreateFixedJoint c,0", "CreateFixedJoint: two static bodies (mass 0) cannot be joined; the world (0) counts as static")]
[InlineData("c=CreateCube() : CreateBallJoint c,0,0,0,0", "CreateBallJoint: this entity has no body; call EntityBody first")]
[InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : CreateHingeJoint c,0,0,0,0,x/x,1,0", "CreateHingeJoint: every number must be finite")]
[InlineData("c=CreateCube() : EntityBody c,1 : CreateHingeJoint c,0,0,0,0,0,0,0", "CreateHingeJoint: the axis must not be 0,0,0")]
[InlineData("c=CreateCube() : EntityBody c,1 : CreateSpringJoint c,0,2,0,1", "CreateSpringJoint: frequency must be more than 0")]
[InlineData("c=CreateCube() : EntityBody c,1 : j=CreateBallJoint(c,0,0,0,0) : JointLimits j,0,10", "JointLimits: only a hinge joint has limits")]
[InlineData("c=CreateCube() : EntityBody c,1 : j=CreateHingeJoint(c,0,0,0,0,0,1,0) : JointLimits j,10,0", "JointLimits: min must not be above max")]
[InlineData("FreeJoint 99", "Joint does not exist")]
[InlineData("c=CreateCube() : EntityBody c,1,2", "EntityBody: polygons and terrain cannot move; give it mass 0 or shape 5")]
[InlineData("p=CreatePivot() : EntityBody p,0,5", "EntityBody: shapes 2 (polygons) and 5 (hull) need an entity with a mesh")]
[InlineData("m=CreateMesh() : s=CreateSurface(m) : AddVertex s,0,0,0 : AddVertex s,1,0,0 : AddVertex s,0,0,1 : AddVertex s,1,0,1 : EntityBody m,1,5", "EntityBody: a hull needs a mesh with volume, not one that is flat or in a line")]
[InlineData("t=CreateTerrain(2048) : EntityBody t,0", "EntityBody: a terrain larger than 1024 x 1024 cannot have a body")]
[InlineData("c=CreateCube() : EntityBody c,1 : CreateBallJoint c,0,0,0,0 : EntityBody c,0", "EntityBody: this entity is joined to a static body or the world; free the joint before giving it mass 0")]
public void Errors(string program, string message)   // as Part 1's: GraphicsRun.Fails(Header + program).BlitzMessage
[Fact] public void Joint_commands_need_the_3D_mode()   // after Graphics 320,240,0,2: "3D Graphics mode not set" for each
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement `JointCommands`, `JointBridge`, the `EntityBody` changes, `Closing`.**
- [ ] **Step 4: Documentation.** In `docs/blitz-differences.md`, section "Added commands: physics (3D)": append the six commands to the table, with the design's one-line meanings. Replace the bullet "**Shapes** 2 (polygons) and 5 (hull) ... not implemented yet" with a **Shapes** bullet, and append a **Joints** bullet after it. Each sentence must be true of the code.
  - **Shapes:** with the default shape, a static `CreateCube` is a solid box and a static `CreateSphere` a solid ball. Once you edit a cube's mesh (`VertexCoords`, `AddVertex`, `AddTriangle`, `PositionMesh`, `ScaleMesh`, `RotateMesh`, `FitMesh`, `FlipMesh`, `AddMesh` into it, `ClearSurface`), the default for it becomes its triangles. Any other static mesh is its own triangles (shape 2, which can also be asked for on a cube), and a terrain is its height grid. Triangles and grids must have mass 0, and are solid only on the side Bolt draws (a mirrored mesh too). A hull uses at most 64 of the mesh's points (for a round mesh the body is a little smaller than the picture). Hull and polygons need a mesh; a skinned or animated model gives its vertices as loaded. Mesh edits are used at the next rebuild only. `ScaleEntity` and `ModifyTerrain` rebuild the shape at the next `UpdateWorld`, once, at the cost of a first build (512 x 512 terrain about half a second). Terrains larger than 1024 x 1024 cannot have a body.
  - **Joints:** `entity2` 0 is the world. The points are world points. A fixed joint keeps the two as they stand. A spring joins the centres, its fixed end at 0,0,0 for the world; frequency is in swings per second and damping 1 means no overshoot. The hinge angle is right-handed about the axis as given: about 0,1,0 it is a negative yaw, so to open as `TurnEntity`'s yaw does, use 0,-1,0. Limits are counted from where the joint was made, and `JointLimits` again replaces them. Two joined bodies never collide with or report each other. Hiding a body suspends its joints until shown. `EntityBody` again keeps them. Freeing either entity or its body removes them, and the handle then only accepts `FreeJoint`. `Graphics3D` forgets every joint handle. A swinging joint keeps its bodies awake; at rest they sleep.
- [ ] **Step 5: Run the whole solution's tests** (`dotnet test Bolt.sln -c Release`). Update only reports and counts that changed because six commands were added. `A_program_without_physics_commands_does_not_load_the_physics_assemblies` (Part 1, `PhysicsNamesTests`) must pass unchanged: it reflects over every `[BlitzCommands]` class, `JointCommands` included. Mutation it catches: a `Joint`-typed field in `JointHandle` or `JointCommands`.
- [ ] **Step 6: Commit** `feat(blitz): hull, polygon and terrain bodies; joint commands`

---

### Task 7: Sample and final check

**Files:**
- Modify: `samples/blitz/physics3d.bb`, `tests/Bolt.Blitz.SmokeTests/DemoTests.cs` (inside `Physics3d_fires_the_ball_by_itself_and_Esc_ends_it`, and a helper `IsDoor` beside `IsCrate`)

**Interfaces:**
- Consumes: Task 6's commands only.

- [ ] **Step 1: Extend the sample** with each Part 2 command once, in plain commented lines a Blitz beginner can read, and a comment on the ground saying a static cube is a solid box:
  - a door (cube scaled 1.5, 2, 0.1, colour 120,80,40, mass 3) on a static post at the right of the wall, joined with `CreateHingeJoint door, post, ...` on axis `0,-1,0`, with `JointLimits` 0, 100; at frame 150 and on key D it is kicked open with `PushEntity` at its free edge;
  - a lamp (sphere, colour 230,230,200) on `CreateBallJoint lamp, 0, ...` from a world point above the platform; key J does `FreeJoint` on it;
  - a weight (colour 90,90,100) on `CreateSpringJoint weight, beam, 3, 1.5, 0.2` under a static beam;
  - a shade (colour 90,90,100) held to the lamp with `CreateFixedJoint shade, lamp`;
  - a rock: `CreateSphere(12)` with `EntityBody rock, 4, 5`.
  The help line names D and J. None of the new colours counts as a crate in `IsCrate` (red above 150, green above 100, blue below 110).
- [ ] **Step 2: Extend the smoke test.** Keep every existing assertion. Add: door-coloured pixels (`IsDoor`: R 100..140, G 60..100, B 20..60) differing between the frame-110 and the final picture in more than 300 places. A sample whose door is not kicked fails this.
- [ ] **Step 3: Full check.** `dotnet build Bolt.sln -c Release` (0 warnings, 0 errors); `dotnet test Bolt.sln -c Release` (all pass); `dotnet run -c Release --project spikes/physics-trial -- followup` still runs (the spike is untouched).
- [ ] **Step 4: Commit** `feat(samples): physics3d.bb gains a hinged door, a lamp, a spring and a hull rock`

---

## Verified library facts

Measured with a throwaway console program outside the repository, BepuPhysics 2.5.0-beta.33, 1/60 s steps, one thread, 8 velocity iterations. Each fact is used by the task named.

1. `Bodies.Remove` removes the body's constraints itself (`ConstraintExists` false afterwards, and the next step runs). Bolt still removes a joint's constraints first, so its handles are never stale (Task 4).
2. `new ConvexHull(points, pool, out center)` throws `ArgumentException` ("Could not create a convex hull from the point set; is it degenerate?") for 0, 1 and 3 points, 4 points in a square, 4 points on a line, 5 equal points, and 4 points 1e-6 from flat. `center` is the hull's centre of mass before recentring: (1,1,1) for the tetrahedron (0,0,0), (4,0,0), (0,4,0), (0,0,4) (Task 2).
3. Mesh triangles are one-sided: they collide when seen clockwise in right-handed coordinates (XML on `Mesh`, `Triangle`). The trial's terrain `(v00, v10, v01)` is Blitz's front order with the last two swapped (Tasks 1, 3).
4. A `Mesh` built with a `ThreadDispatcher` is not repeatable: two 512 x 512 builds on 24 threads gave different tree bytes, while two single-thread builds were identical. Single thread: 438 ms for 512 x 512, 861 ms for 1024 x 1024. 24 threads: 42 to 99 ms and 156 ms (Global Constraints, Task 3).
5. `Shapes.Remove` does not return a mesh's buffers: replacing a 64 x 64 terrain mesh 50 times grew the pool from 9.3 MB to 66 MB; with `Shapes.RemoveAndDispose(index, pool)` it stayed at 6.8 MB (Tasks 1, 3).
6. `CenterDistanceConstraint` and `DistanceServo` with `ServoSettings.Default` behave the same as springs. Frequency 1 swings with a period of exactly 1.000 s at mass 1 and at mass 10, to the world or between two dynamic bodies; frequency 2 gives 0.517 s. Damping ratio 1 does not overshoot; 0.2 swings and dies away. Frequency 0 makes the position NaN within 60 steps. The `SpringSettings` constructor checks nothing (negative damping and NaN pass) (Task 5).
7. `Weld` at `SpringSettings(30, 1)` holding a mass-100 part on a mass-1 part drifts 0.52 of 1.5 units and 18.5 degrees; at 240 Hz, 0.006 and 0.22 degrees. Mass 10 on 1 at 240 Hz: 0.0012 and 0.10 degrees. Substeps do not help (Task 4).
8. `BallSocket` at 240 Hz: a 4-unit bar spun at 360 degrees per second keeps its point within 0.0008 (0.0122 at 30 Hz). A chain of 10 ball-jointed links is stable from 30 to 240 Hz (Task 4).
9. `Hinge` + `TwistLimit` with `LocalBasis = Conjugate(Q) * Z(axis)` on each side, A = entity2 or the world, B = entity1: the angle is right-handed about the axis as given, for axes (0,1,0), (1,1,0), (0,0,-1) and (0.3,-0.5,0.8) on bodies turned beforehand (+24.0 and -24.0 degrees after one step at ±1440 degrees per second). At 240 Hz, limits -30..45 held exactly (-30.0..45.0) and the body stopped at the limit. At 30 Hz it overshot by 1.5 degrees and rebounded (Task 5).
10. A constraint between two kinematic bodies is accepted without error. Bolt refuses it as "two static bodies" anyway (Task 4).
11. A door hinged to a shapeless kinematic body and at rest falls asleep (after 32 steps) (Task 4).

## Files shared with the other part

| File | What Part 2 does to it |
|---|---|
| `src/Bolt.Physics/Bolt.Physics.csproj` | nothing |
| `docs/third-party.md` | nothing |
| `src/Bolt.Blitz/Runtime/World3D/Blitz3DState.cs` | nothing (joint handles are forgotten from `PhysicsCommands.Closing`) |
| `docs/blitz-differences.md` | six rows appended to the end of the 3D table; the last bullet of the 3D section ("Shapes ... not implemented yet") replaced by two bullets. If Part 3 appends its 2D section right after that bullet, the merge conflict is adjacent text: keep both, 3D first |
| `tests/Bolt.Blitz.Tests/Commands/BuiltInSignatureTests.cs` | six entries appended after `CollisionForce` in `BoltOwn` |
| `samples/blitz/` | `physics3d.bb` changed (Part 2's own file; Part 3 adds only `physics2d.bb`) |
| `tests/Bolt.Blitz.SmokeTests/DemoTests.cs` | lines inside the existing physics3d test and one helper after `IsCrate`; Part 3's appended test is a separate hunk |

## Differences from the design

- The design allows preparing shapes on several threads; Part 2 uses one, because a threaded build is not repeatable (fact 4).
- A static body with a joint is a kinematic body inside, as a moved static already is in Part 1 (Bepu joins only bodies, not statics).
- A terrain given shape 5 becomes a hull of its grid points: this makes the design's own message "give it mass 0 or shape 5" true for a terrain.
- Terrains above 1024 x 1024 are refused (design: "larger than 512 x 512 is not planned for"; a 16384 grid would exhaust memory).
- The design calls for `physics3d.bb` to show the door; editing it departs from "new files only" in `samples/blitz/`. Part 3 does not touch it.
- `EntityBody` again keeps the entity's joints. The design removes joints when a body is removed; Part 1's code treats replacement as keeping what it can (friction, bounce, velocity), and Part 2 follows the code.
- The design says "static mesh entity = polygons". By the controller's ruling, a static `CreateCube` stays a box and a static `CreateSphere` a sphere (both solid and cheaper; Part 1 programs keep their grounds). Only other static meshes, and cubes whose geometry was edited, default to polygons.

## Not in this plan

2D (Part 3). Motors, sliders, cone joints, breakable joints. Following mesh edits without a rebuild. Preparing shapes on several threads, and rebuilding only the changed part of a terrain. Terrains above 1024 x 1024. Dynamic polygon bodies. Compound bodies.

## Questions for the owner

1. **Which way a hinge angle counts.**
   - The plan measures it right-handed about the axis as given. With the axis 0,1,0, a positive limit therefore opens the door the opposite way to a positive `TurnEntity` yaw, because Blitz's yaw runs the other way round from its pitch and roll.
   - Choice (a), as planned: keep this rule, document it, and hinge the sample's door on 0,-1,0.
   - Choice (b): count the angle the way `EntitySpin` and `TwistEntity` already do in Part 1. Then for an axis along x, y or z a positive angle is a positive pitch, yaw or roll.
   - Consequence of (b): Blitz's convention is not one rotation rule, so a slanted axis needs an arbitrary cut. The plan would count right-handed about the axis when it is nearer horizontal than vertical (ax² + az² ≥ ay²), and the other way round when it is nearer vertical. The sign then jumps for axes at 45 degrees from the vertical, and the documentation has to say so. This changes only `Joint.Angle`, the twist bases and the documentation, not the commands.
2. **Terrains above 1024 x 1024.**
   - Choice: refuse them (as planned), or allow up to 2048 x 2048.
   - Consequence of allowing 2048: about 3.5 s and roughly 0.5 GB to prepare on one thread, every time the terrain is rebuilt.
3. **`EntityBody` again on a jointed body.**
   - Choice: keep its joints (as planned), or remove them as the design's "removing its body removes the joint" could be read.
   - Consequence of keeping them: changing a door's mass keeps it hinged; removing them means a program must re-create every joint after changing a mass.
4. **The fixed end of a spring to the world.**
   - Choice: the world origin 0,0,0 (as planned), or the point `length` straight above the body when the joint was made.
   - Consequence of the origin: hanging a weight on a spring needs a static pivot with a body at the hanging point. "Straight above" works at once but picks a direction (up) that the design does not name.
