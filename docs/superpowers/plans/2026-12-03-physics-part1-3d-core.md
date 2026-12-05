# Physics Part 1 (3D core) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Blitz program can give entities rigid bodies (`EntityBody crate, 10`), set gravity, push them, and read contacts through Blitz's collision commands, with physics stepped inside `UpdateWorld`.

**Architecture:** A new assembly `Bolt.Physics` owns a BepuPhysics simulation per `Bolt.Scene.World` and attaches itself through one new event on `World`. `Bolt.Blitz` gets one command class that checks arguments and calls it. `Bolt` gains no package dependency.

**Tech Stack:** .NET 10, BepuPhysics + BepuUtilities 2.5.0-beta.33 (pinned exactly), xUnit 2.9.3.

**Spec:** `docs/superpowers/specs/2026-12-03-physics-design.md` (read it first). Measurements behind every number: `spikes/physics-trial/RESULTS.md`. Working code to port from: `spikes/physics-trial/BepuTrial.cs` (callbacks) and `BepuBounce.cs` (bounce).

**Scope:** this is Part 1 of the design's three parts. Part 2 (hull, polygons, terrain, joints) and Part 3 (2D) get their own plans once Part 1 has proved the seams; they do not depend on each other.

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

## Review Focus

1. **Arguments that are not finite numbers** (`EntityBody e, 0.0/0.0`, `PushEntity e, 1e39, 0, 0`): a runtime error naming the command, never a NaN body that silently poisons the simulation. Test in Task 8.
2. **An entity freed while it has a body, mid-contact** (`FreeEntity crate` while another body rests on it): the body goes, the other falls, no record points at freed memory, no exception. Test in Task 4.
3. **`UpdateWorld` with a huge or odd time step** (`UpdateWorld 1000`, `UpdateWorld 0`, `UpdateWorld -1`): at most 10 physics steps per call, none for 0 or less; the program does not hang. Test in Task 3.
4. **An entity with no size** (a mesh with no vertices, `ScaleEntity e, 0, 0, 0`, a camera or light given a body): a runtime error "EntityBody: the entity has no size" for a mesh with zero bounds; a pivot, camera or light falls back to `EntityRadius` / `EntityBox` as the design says. Test in Task 3 and Task 8.
5. **`Graphics3D` called again, or the run ending, with bodies alive**: the old world's physics is disposed with it (native-sized buffers returned), and the new world starts with no bodies and no gravity. Test in Task 2.

---

## File Structure

| File | Responsibility |
|---|---|
| `src/Bolt/Scene/World.cs` (modify) | `Updated` event |
| `src/Bolt/Scene/EntityCollisions.cs` (modify) | `CollisionInfo.Force`, `Entity.PhysicsDriven` |
| `src/Bolt/Scene/Collision/CollideLoop.cs` (modify) | skip physics-driven sources |
| `src/Bolt/Scene/Model.cs`, `Primitives.cs` (modify) | `MadeAsSphere` marker |
| `src/Bolt.Physics/Bolt.Physics.csproj` (create) | the assembly; packages |
| `src/Bolt.Physics/PhysicsWorld.cs` (create) | one per `World`: attach, gravity, rate, step loop, body map |
| `src/Bolt.Physics/PhysicsSettings.cs` (create) | the numbers that follow gravity |
| `src/Bolt.Physics/EntityBody.cs` (create) | one body: mass, material, velocity, pushes, sleep |
| `src/Bolt.Physics/ShapeBuilder.cs` (create) | entity to shape and size |
| `src/Bolt.Physics/BodySync.cs` (create) | program to physics before the step, physics to entity after |
| `src/Bolt.Physics/Callbacks.cs` (create) | Bepu narrow-phase and integrator callbacks |
| `src/Bolt.Physics/Bounce.cs` (create) | bounce from contact data |
| `src/Bolt.Physics/Contacts.cs` (create) | contacts to collision records |
| `src/Bolt.Blitz/Runtime/Commands/PhysicsCommands.cs` (create) | the Blitz commands |
| `tests/Bolt.Physics.Tests/` (create) | library tests |
| `tests/Bolt.Blitz.SmokeTests/PhysicsCommandsTests.cs` (create) | commands through Blitz programs |
| `samples/blitz/physics3d.bb` (create) | the sample |
| `docs/third-party.md`, `docs/blitz-differences.md` (modify) | packages; added commands |

---

### Task 1: Seams in `Bolt`

**Files:**
- Modify: `src/Bolt/Scene/World.cs` (the `Update` method, about line 222), `src/Bolt/Scene/EntityCollisions.cs`, `src/Bolt/Scene/Collision/CollideLoop.cs:55-58`, `src/Bolt/Scene/Model.cs`, `src/Bolt/Scene/Primitives.cs:63`, `src/Bolt/Bolt.csproj`
- Test: `tests/Bolt.Tests/Scene/PhysicsSeamTests.cs` (put it beside the existing world tests; follow their way of making a `World` without a device)

**Interfaces:**
- Produces:
  - `public event Action<float>? World.Updated`: raised once at the end of every `World.Update(elapsed)` with that `elapsed`, after the entity loop and after the "updating" guard is cleared (a handler may move entities; calling `Update` from it still throws).
  - `CollisionInfo` gains a last positional member `float Force = 0`.
  - `internal bool Entity.PhysicsDriven { get; set; }`: while true the entity is never a *source* in Blitz collisions; it can still be a destination. Not copied by `CopyEntity`.
  - `internal bool Model.MadeAsSphere { get; }`: true only for a model made by `Primitives.CreateSphere`; copied by `CopyEntity`.
  - `InternalsVisibleTo` for `Bolt.Physics` and `Bolt.Physics.Tests`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void Updated_is_raised_once_after_the_entities_with_the_elapsed_time()
{   // a pivot moved in the handler keeps the move; elapsed arrives unchanged
    var seen = new List<float>();
    world.Updated += e => { seen.Add(e); pivot.SetPosition(1, 2, 3); };
    world.Update(0.5f);
    Assert.Equal([0.5f], seen);
    Assert.Equal(new Vector3(1, 2, 3), pivot.GetPosition(true));
}
[Fact] public void Update_called_from_Updated_still_throws() =>
    Assert.Throws<InvalidOperationException>(() => { world.Updated += _ => world.Update(); world.Update(); });
[Fact] public void A_physics_driven_entity_is_not_a_collision_source_but_is_a_destination()
{   // two spheres of radius 1, types 1 and 2, rule 1->2 and 2->1, method 1, response 2; a moves into b
    a.PhysicsDriven = true;            // a is moved 1.5 towards b, which is 3 away
    world.Update();
    Assert.Empty(a.Collisions);        // a did not collide as a source
    b.SetPosition(...towards a...); world.Update();
    Assert.Single(b.Collisions);       // b, a normal source, still hits a
}
[Fact] public void CollisionInfo_force_is_0_unless_given() =>
    Assert.Equal(0f, new CollisionInfo(default, default, 0, pivot, null, 0).Force);
[Fact] public void Only_CreateSphere_models_are_marked_and_a_copy_keeps_the_mark() { /* sphere true, cube false, copy of sphere true */ }
```

- [ ] **Step 2: Run them; expect compile failures.** `dotnet test tests/Bolt.Tests -c Release --filter PhysicsSeamTests`
- [ ] **Step 3: Implement the five seams.** In `CollideLoop.Collide(Entity, float)` the test becomes `entity.CollisionTypeValue != 0 && !entity.PhysicsDriven`.
- [ ] **Step 4: Run all of `tests/Bolt.Tests`; expect all pass** (nothing else may change).
- [ ] **Step 5: Commit** `feat(scene): seams for the physics add-on (World.Updated, CollisionInfo.Force, PhysicsDriven)`

---

### Task 2: `Bolt.Physics` assembly and `PhysicsWorld` shell

**Files:**
- Create: `src/Bolt.Physics/Bolt.Physics.csproj`, `src/Bolt.Physics/PhysicsWorld.cs`, `src/Bolt.Physics/PhysicsSettings.cs`, `tests/Bolt.Physics.Tests/Bolt.Physics.Tests.csproj`, `tests/Bolt.Physics.Tests/PhysicsWorldTests.cs`, `tests/Bolt.Physics.Tests/PhysicsSettingsTests.cs`
- Modify: `Bolt.sln` (both projects, under `src` and `tests`), `docs/third-party.md`

**Interfaces:**
- Consumes: `World.Updated`, `World.EntityFreeing`.
- Produces (namespace `Bolt.Physics`):

```csharp
public sealed class PhysicsWorld : IDisposable
{
    public static PhysicsWorld For(World world);    // the world's physics, made and attached on first call
    public static PhysicsWorld? Find(World world);  // null if never made or disposed
    public Vector3 Gravity { get; set; }            // default Vector3.Zero; non-finite -> ArgumentOutOfRangeException
    public float Rate { get; set; }                 // UpdateWorld units per second; default 60; <= 0 or non-finite -> ArgumentOutOfRangeException
    public int BodyCount { get; }
    public int StepsTaken { get; }                  // total fixed steps so far (for tests)
    public void Dispose();                          // detaches from the world, frees the simulation; Find then returns null
}
internal readonly record struct PhysicsSettings(float MaxRecoveryVelocity, float SleepThreshold, float BounceThreshold, int Substeps, float ContactHz)
{
    internal static PhysicsSettings For(float gravityLength, float smallestDynamicSize);
}
```

- Stepping rule (in `PhysicsWorld`, on `World.Updated(elapsed)`): if `BodyCount == 0` or `elapsed <= 0` or not finite, do nothing. Otherwise `t = elapsed / Rate`, `n = min(10, ceil(t * 60 - 0.0001))`, and take `n` steps of `min(t / n, 1/60)` seconds (so one oversized call advances at most 10/60 s).
- `PhysicsSettings.For(g, size)`: `k = max(g, 9.81) / 9.81`; `MaxRecoveryVelocity = 2k`; `SleepThreshold = 0.01 k²`; `BounceThreshold = k`; with `r = g / size` (size <= 0 or no dynamic body: r = 0): `r >= 500` gives 8 substeps and 240 Hz, `r >= 50` gives 4 and 120 Hz, else 1 and 30 Hz.
- `Bolt.Physics.csproj`: `PackageReference` `BepuPhysics` `[2.5.0-beta.33]` (exact), `AllowUnsafeBlocks` true, `ProjectReference` to `Bolt`, `InternalsVisibleTo` `Bolt.Physics.Tests`, `Bolt.Blitz`, `Bolt.Blitz.SmokeTests`. Do **not** add Aether yet (Part 3).
- `docs/third-party.md`: rows for BepuPhysics and BepuUtilities 2.5.0-beta.33, Apache-2.0, used by `Bolt.Physics`, "rigid-body physics in 3D, fully managed", and the note "prerelease, pinned exactly".

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void For_returns_the_same_object_and_Find_is_null_before()
[Fact] public void Gravity_starts_at_zero_and_Rate_at_60()
[Theory] [InlineData(0f)] [InlineData(-1f)] [InlineData(float.NaN)] public void Rate_must_be_positive(float rate)   // ArgumentOutOfRangeException
[Fact] public void Dispose_detaches() // after Dispose: Find(world) == null; world.Update() does not throw; For(world) makes a fresh one with zero gravity
[Fact] public void A_world_without_bodies_takes_no_steps() // world.Update(); StepsTaken == 0

// PhysicsSettingsTests: exact values
[Theory]
[InlineData(0f,     1f,   2f,   0.01f,  1f,   1, 30f)]   // no gravity
[InlineData(9.81f,  1f,   2f,   0.01f,  1f,   1, 30f)]
[InlineData(981f,   100f, 200f, 100f,   100f, 1, 30f)]   // ratio 9.81
[InlineData(98.1f,  1f,   20f,  1f,     10f,  4, 120f)]  // ratio 98.1
[InlineData(981f,   1f,   200f, 100f,   100f, 8, 240f)]  // ratio 981
[InlineData(9.81f,  0f,   2f,   0.01f,  1f,   1, 30f)]   // no dynamic body
public void Settings_follow_gravity(float g, float size, float recovery, float sleep, float bounce, int substeps, float hz)
```

- [ ] **Step 2: Run; expect failures.** `dotnet test tests/Bolt.Physics.Tests -c Release`
- [ ] **Step 3: Implement.** `For` keeps instances in a `ConditionalWeakTable<World, PhysicsWorld>`. The Bepu `Simulation` is created lazily with the first body (Task 3), so this task needs no Bepu call yet.
- [ ] **Step 4: Run; expect pass. Build the solution; expect 0 warnings.**
- [ ] **Step 5: Commit** `feat(physics): Bolt.Physics assembly, PhysicsWorld shell, gravity-following settings`

---

### Task 3: Bodies, shapes and stepping

**Files:**
- Create: `src/Bolt.Physics/EntityBody.cs`, `ShapeBuilder.cs`, `Callbacks.cs`, `BodySync.cs`; `tests/Bolt.Physics.Tests/BodyTests.cs`, `StackTests.cs`, `TestScene.cs` (helpers: a `World` with no device, `Cube(size, position)`, `Sphere(...)`, `Run(world, seconds)` calling `world.Update()` 60 times a second)
- Modify: `src/Bolt.Physics/PhysicsWorld.cs`

**Interfaces:**
- Consumes: Task 1 and Task 2.
- Produces:

```csharp
public enum BodyShape { Auto = 0, Sphere = 1, Polygons = 2, Box = 3, Capsule = 4, Hull = 5 }

public sealed class EntityBody
{
    public Entity Entity { get; }
    public float Mass { get; }            // 0 = static
    public bool IsStatic { get; }
    public BodyShape Shape { get; }       // the shape actually used, never Auto
    public Vector3 Size { get; }          // world size used: box extents; sphere (d, d, d); capsule (d, height, d)
}
// on PhysicsWorld:
public EntityBody SetBody(Entity entity, float mass, BodyShape shape = BodyShape.Auto);  // replaces an existing body
public bool RemoveBody(Entity entity);
public EntityBody? BodyOf(Entity entity);
```

- Exceptions from `SetBody`: `ArgumentOutOfRangeException` for mass negative or not finite; `NotSupportedException` for `Polygons` and `Hull` (Part 2); `InvalidOperationException("the entity has no size")` when the size has a zero or non-finite extent; `InvalidOperationException("a parent of this entity already has a body")` when an ancestor has a dynamic body.
- Size rules (`ShapeBuilder`): for a `Model` with at least one vertex, the mesh's local bounding box (`model.Mesh.Box`) times the entity's world scale (`entity.GetScale(true)`, absolute values). Box = those extents. Sphere = diameter of the largest extent. Capsule = radius from the larger of x and z, total height from y (if height <= diameter it is a sphere of that radius). `Auto` = `Sphere` if `MadeAsSphere`, else `Box`. An entity that is not a model with vertices: `Sphere`/`Capsule` use `RadiusX`, `RadiusY` (capsule height 2 x `RadiusY`); `Box` and `Auto` use `CollisionBoxMin/Max`; all times world scale.
- The body's centre is the centre of that box in world space (a mesh need not be centred on its entity); the offset is kept so that the entity is placed back correctly.
- Transform exchange uses the public `Entity.WorldMatrix`: rotation and position are taken from it with the scale divided out, and written back as rotation x the entity's current world scale. Static bodies are Bepu statics; dynamic bodies use the shape's own `ComputeInertia(mass)`.
- `Callbacks.cs`: port `TrialNarrowPhase` and `TrialIntegrator` from the spike. Material per pair: friction = sqrt(frictionA x frictionB) (0.5 each until Task 5), spring from `PhysicsSettings`. Integrator: gravity plus 3% per second damping on linear and angular velocity. Settings are re-read at the start of every step, so `Gravity` may change at any time; apply `Substeps` through the solver's substep count (if beta.33 does not allow changing it on a live simulation, rebuild the simulation when it changes and say so in the commit).
- After each `Updated`: every dynamic body's entity is moved to its body's pose and has `PhysicsDriven = true`; removing the body sets it back to false.
- `World.EntityFreeing` removes the body of the entity being freed.

- [ ] **Step 1: Write the failing tests** (`g` is set with `PhysicsWorld.For(world).Gravity`)

```csharp
// BodyTests
[Fact] public void Auto_shape_is_a_box_for_a_cube_and_a_sphere_for_a_sphere()      // Shape and Size: CreateCube scaled (2,0.5,3) -> Box, Size (4,1,6); CreateSphere scaled 3 -> Sphere, Size (6,6,6)
[Fact] public void A_pivot_uses_EntityRadius_and_EntityBox()                        // SetRadius(2,5): Sphere size (4,4,4), Capsule size (4,10,4); SetBox(-1,-2,-3,2,4,6): Box size (2,4,6)
[Fact] public void A_capsule_no_taller_than_wide_is_a_sphere()
[Fact] public void A_mesh_with_no_size_is_refused()                                 // cube scaled (0,1,1): InvalidOperationException, message "the entity has no size"
[Theory] [InlineData(-1f)] [InlineData(float.NaN)] [InlineData(float.PositiveInfinity)] public void Mass_must_be_0_or_more(float mass)
[Fact] public void Polygons_and_hull_are_not_supported_yet()                         // NotSupportedException
[Fact] public void Without_gravity_a_body_stays_where_it_is()                        // 2 s: position unchanged to 1e-4
[Fact] public void With_gravity_a_body_falls_as_physics_says()                       // g = (0,-9.81,0), 1 s, no ground: y drop is 4.9 within 0.15
[Fact] public void A_static_body_does_not_move() 
[Fact] public void SetBody_again_replaces_the_body()                                 // BodyCount stays 1; new Mass
[Fact] public void RemoveBody_leaves_the_entity_and_clears_PhysicsDriven()
[Fact] public void A_child_of_a_dynamic_body_cannot_have_a_body()                    // message "a parent of this entity already has a body"
[Fact] public void An_off_centre_mesh_rests_where_it_is_drawn()                      // a cube whose vertices are moved +5 in x (PositionMesh) rests on the ground with EntityX unchanged within 0.01
[Theory] [InlineData(1000f, 10)] [InlineData(0f, 0)] [InlineData(-1f, 0)] [InlineData(float.NaN, 0)] [InlineData(1f, 1)] [InlineData(2f, 2)] [InlineData(0.5f, 1)]
public void Steps_per_update(float elapsed, int steps)                               // one body; StepsTaken after one world.Update(elapsed)

// StackTests: the trial's stack as a regression (ground = static cube 20 x 1 x 20, ten cubes of side s, gap 0.01 s)
[Theory] [InlineData(1f, 9.81f)] [InlineData(100f, 981f)] [InlineData(100f, 9.81f)]
public void A_stack_of_10_stands_and_sleeps(float s, float g)
{   // after 10 s: top box within 0.5 s of its ideal height, no box more than 0.25 s sideways,
    // no neighbour overlap above 1% of s, and every box asleep (PhysicsWorld internal IsAsleep(body))
}
[Fact] public void A_small_stack_under_strong_gravity_gets_substeps_and_stands()   // s = 1, g = 98.1: stands (same limits)
[Fact] public void Two_runs_give_identical_positions()                              // the stack run twice: every position bit-equal
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement** `ShapeBuilder`, `EntityBody`, `Callbacks`, the simulation's creation with the first body, the step loop and the write-back.
- [ ] **Step 4: Run `tests/Bolt.Physics.Tests`; expect pass. Run `tests/Bolt.Tests`; expect unchanged.**
- [ ] **Step 5: Commit** `feat(physics): bodies from an entity's own size, stepping inside World.Update`

---

### Task 4: What the program does to an entity with a body

**Files:**
- Modify: `src/Bolt.Physics/BodySync.cs`, `PhysicsWorld.cs`
- Test: `tests/Bolt.Physics.Tests/SyncTests.cs`

**Interfaces:**
- Consumes: Task 3.
- Produces: no new public members. Behaviour, applied at the start of each `Updated` before stepping, by comparing each entity's `WorldMatrix` with the one physics last wrote (no hook in `Entity`):
  - dynamic body, rotation or position differs: teleport (pose set, velocity kept, body woken);
  - static body, pose differs: the static is moved and, for this update only, treated as moving at `(new - old) / (elapsed / Rate)` so that it carries and pushes what touches it (use a Bepu kinematic body for a static that has moved at least once);
  - world scale differs: the shape is rebuilt at the new size, mass and velocity kept;
  - the entity or an ancestor is hidden: the body leaves the simulation; shown again: it returns at the entity's pose, awake, velocity zero.
- `CopyEntity` gives the copy no body.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void PositionEntity_teleports_and_keeps_velocity()        // falling body at vy = v; SetPosition(0,50,0,true); one update: y within 0.5 of 50, vy within 0.3 of v
[Fact] public void A_teleport_wakes_a_sleeping_body()
[Fact] public void RotateEntity_on_a_resting_body_is_kept()             // SetRotation(0,45,0,true); next update yaw 45 within 0.5
[Fact] public void A_static_moved_every_frame_carries_what_stands_on_it() // platform moved 0.05 in x per update for 2 s (6 units): a box on it has moved at least 5 in x and is still on top
[Fact] public void A_static_moved_into_a_body_pushes_it()               // wall moved 0.05 per update into a resting box: the box is ahead of the wall, never inside it by more than 2% of its size
[Fact] public void ScaleEntity_resizes_the_body()                       // box of side 2 resting on ground, SetScale(2,2,2): after 2 s its centre is 2 above the ground top (within 0.05)
[Fact] public void A_hidden_body_stops_colliding_and_falling()          // hide a box mid-fall: y unchanged after 1 s; a second box falls through where it is
[Fact] public void Showing_it_again_brings_it_back()                    // then show: it falls again
[Fact] public void Freeing_an_entity_under_a_resting_body_lets_it_fall() // Review Focus 2: free the lower of two stacked boxes; the upper lands on the ground; no exception; BodyCount == 2 (ground and upper)
[Fact] public void CopyEntity_does_not_copy_the_body()
[Fact] public void A_dynamic_body_is_not_a_Blitz_collision_source()      // entity types and a Collisions rule set as in Task 1; body falls onto a typed destination: Collisions from Blitz's own loop stay empty for it
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run all physics tests; expect pass.**
- [ ] **Step 5: Commit** `feat(physics): teleports, moved statics, rescale, hide and show`

---

### Task 5: Velocity, spin, pushes, friction, sleep

**Files:**
- Modify: `src/Bolt.Physics/EntityBody.cs`, `Callbacks.cs`
- Test: `tests/Bolt.Physics.Tests/MotionTests.cs`

**Interfaces:**
- Produces on `EntityBody`:

```csharp
public float Friction { get; set; }                 // default 0.5; negative or non-finite -> ArgumentOutOfRangeException
public Vector3 Velocity { get; set; }               // units per second; set wakes the body; set on a static -> InvalidOperationException
public Vector3 Spin { get; set; }                   // (pitch, yaw, roll) in degrees per second, world axes; same rules
public bool Asleep { get; }                         // a static is never asleep (false)
public void Wake();
public void Push(Vector3 impulse, Vector3? worldPoint = null);   // changes velocity by impulse / mass now; wakes
public void Force(Vector3 force, Vector3? worldPoint = null);    // acts during the next update only: impulse = force x (elapsed / Rate)
public void Twist(Vector3 impulse);                              // angular impulse about world x, y, z
```

- `Push`, `Force`, `Twist` on a static body: `InvalidOperationException("a static body cannot be pushed")`. Non-finite components: `ArgumentOutOfRangeException`.
- Spin's sign is fixed by this rule: with no gravity, `Spin = (p, y, r)` for a short time `t` turns an unrotated entity as `TurnEntity e, p*t, y*t, r*t` would.

- [ ] **Step 1: Write the failing tests** (no gravity unless stated)

```csharp
[Fact] public void Velocity_moves_the_body()                 // (3,0,0) for 1 s: x = 3 less 3% damping, within 0.1
[Fact] public void Push_changes_velocity_by_impulse_over_mass() // mass 4, Push((8,0,0)): Velocity.X == 2 within 1e-4, at once
[Fact] public void Push_off_centre_also_spins()              // Push at a point above the centre: Spin length > 0
[Fact] public void Force_lasts_one_update()                  // mass 2, Force((120,0,0)): after one update Velocity.X is 1 within 0.01; after a second update without Force it has not grown
[Fact] public void Force_every_update_accelerates_steadily()  // 60 updates: Velocity.X within 3% of 60
[Theory] [InlineData(0, 90, 0)] [InlineData(90, 0, 0)] [InlineData(0, 0, 90)]
public void Spin_turns_as_TurnEntity_would(float p, float y, float r)  // after 0.25 s: pitch, yaw, roll each within 1.5 of p/4, y/4, r/4
[Fact] public void Twist_on_a_sphere_spins_it_about_that_axis()
[Fact] public void A_static_body_cannot_be_pushed_or_given_velocity()
[Fact] public void Friction_0_slides_and_friction_1_stops()   // box on a 20 degree static slope under g 9.81, 2 s: friction 0 on both has moved more than 5; friction 1 has moved less than 0.1
[Fact] public void Pair_friction_is_the_geometric_mean()      // 1 and 0 slides like 0
[Fact] public void A_resting_body_falls_asleep_and_Wake_wakes_it() // Asleep true within 3 s; Wake(): false; with gravity it stays in place
[Fact] public void A_push_wakes_a_sleeping_body()
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run; expect pass.**
- [ ] **Step 5: Commit** `feat(physics): velocity, spin, push, force, twist, friction, sleep`

---

### Task 6: Bounce

**Files:**
- Create: `src/Bolt.Physics/Bounce.cs`
- Modify: `src/Bolt.Physics/EntityBody.cs`, `Callbacks.cs`, `PhysicsWorld.cs`
- Test: `tests/Bolt.Physics.Tests/BounceTests.cs`

**Interfaces:**
- Produces: `public float EntityBody.Bounce { get; set; }` (default 0; outside 0..1 or non-finite -> `ArgumentOutOfRangeException`).
- Port `BounceWorld` from `spikes/physics-trial/BepuBounce.cs` as an internal class. Keep its algorithm exactly (note closing pairs in the narrow phase with normal, per-body contact offsets and peak closing speed; after the step give one impulse to pairs that were within one step's travel and whose closing speed fell to 5% of the peak or less; pair bounce = the larger of the two; threshold = `PhysicsSettings.BounceThreshold`). Changes for product use: key bounce by body rather than a dictionary of handles; one notes list per narrow-phase worker index (one worker today); skip everything when no body has a bounce above 0.

- [ ] **Step 1: Write the failing tests** (values from RESULTS.md, third trial)

```csharp
[Theory] // no gravity, spheres of diameter 1 meeting along x: m1, u1, m2, u2, bounce -> v1, v2 (each within 0.02)
[InlineData(1f, 5f, 1f, -5f, 0.5f, -2.5f, 2.5f)]
[InlineData(1f, 5f, 1f, -5f, 1f,   -5f,   5f)]
[InlineData(1f, 5f, 10f, 0f, 0.5f, -1.82f, 0.68f)]
[InlineData(10f, 5f, 1f, 0f, 0.5f,  4.32f, 6.82f)]
[InlineData(1f, 8f, 1f, 3f,  0.5f,  4.25f, 6.75f)]
public void Head_on_bounce_matches_the_textbook(float m1, float u1, float m2, float u2, float e, float v1, float v2)
[Fact] public void The_larger_bounce_of_a_pair_is_used()            // 0.8 and 0: as 0.8
[Fact] public void Slow_arrivals_do_not_bounce()                    // closing speed 0.8 with no gravity: they stop (relative speed after < 0.1)
[Fact] public void A_drop_under_gravity_bounces_close_to_what_was_asked() // sphere dropped 2 on static ground, g 9.81, bounce 0.5: first rebound height / 2 is between 0.19 and 0.25 (speed kept 0.44..0.50)
[Fact] public void A_throw_at_45_degrees_keeps_its_speed_along_the_ground() // friction 0 both, bounce 0.5, velocity (5,-5,0): after, x speed 5 within 0.02, y speed 2.5 within 0.05, Spin length < 1
[Fact] public void A_bouncy_stack_still_stands_and_sleeps()         // Task 3's stack with bounce 0.9 on every box
[Fact] public void A_row_of_touching_balls_struck_at_one_end_gains_no_energy_and_keeps_momentum()
{   // five spheres of mass 1 in a row along x, touching, bounce 1, friction 0, no gravity; a sixth arrives at 5.
    // After 3 s: total momentum x is 5 within 0.05; total kinetic energy is at most 12.5 x 1.01.
}
[Fact] public void Bodies_without_bounce_cost_nothing()             // internal counter of noted pairs stays 0 in a scene with no bounce set
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run; expect pass.** If the row-of-balls test shows energy growing, do not loosen it: report it, because the design lists this case as the one untested risk.
- [ ] **Step 5: Commit** `feat(physics): bounce from Bepu's contact data`

---

### Task 7: Contacts into the collision lists

**Files:**
- Create: `src/Bolt.Physics/Contacts.cs`
- Modify: `src/Bolt.Physics/Callbacks.cs`, `PhysicsWorld.cs`
- Test: `tests/Bolt.Physics.Tests/ContactTests.cs`

**Interfaces:**
- Consumes: `Entity.AddCollision(in CollisionInfo)` (internal, existing), `CollisionInfo.Force`.
- Produces: after each `Updated` that stepped, for every pair of bodies touching in the last step (deepest contact depth >= 0), one `CollisionInfo` on each of the two entities: `Position` = that contact's world point; `Normal` = unit normal pointing from the other body towards this entity; `Time` = 0; `Entity` = the other; `Surface` = null; `Triangle` = 0; `Force` = the size of the normal impulse the solver applied for the pair in that step plus any bounce impulse, divided by the step time (so a box of mass m at rest reports about m x g). Pairs with a sleeping body report nothing. Records are added after Blitz's own, and are cleared with them at the entity's next turn in `Update` (existing behaviour); an entity that is hidden has no turn, so its body's removal (Task 4) must also clear its physics records.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void A_box_resting_on_the_ground_reports_one_collision_each_way()
{   // g = 9.81, mass 3, after 0.5 s (awake): box.Collisions has 1 record: Entity == ground, Normal.Y > 0.99,
    // Position.Y within 0.02 of the ground's top, Time == 0, Surface == null, Triangle == 0,
    // Force within 15% of 3 * 9.81. ground.Collisions has 1 record with Entity == box and Normal.Y < -0.99.
}
[Fact] public void Nothing_is_reported_before_they_touch()
[Fact] public void A_hard_landing_reports_more_force_than_resting()   // first touching update's Force > 5 x the resting Force
[Fact] public void A_sleeping_pair_reports_nothing()
[Fact] public void Entity_Collided_finds_a_body_by_its_type()         // other.SetCollisionType(7): box.Collided(7) == other
[Fact] public void Blitz_and_physics_records_share_one_list()         // an entity that is a Blitz destination and touches a body has both, Blitz's first, Force 0 on Blitz's
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.** Read the normal impulse from the pair's contact constraint after the solve (Bepu's contact impulse extraction); if beta.33 makes that impractical, compute it from the change in relative normal velocity across the step times the pair's effective mass, and say which was used in the commit.
- [ ] **Step 4: Run; expect pass.**
- [ ] **Step 5: Commit** `feat(physics): contacts reported through the entity collision lists`

---

### Task 8: The Blitz commands

**Files:**
- Create: `src/Bolt.Blitz/Runtime/Commands/PhysicsCommands.cs`, `tests/Bolt.Blitz.SmokeTests/PhysicsCommandsTests.cs`, `tests/Bolt.Blitz.Tests/Conformance/PhysicsNamesTests.cs`
- Modify: `src/Bolt.Blitz/Bolt.Blitz.csproj` (reference `Bolt.Physics`), `src/Bolt.Blitz/Runtime/Commands/CollisionCommands.cs` (add `CollisionForce` beside `CollisionTime`), `docs/blitz-differences.md`, and whatever generated reports or count tests list every command (run the whole suite once and update each that fails only because 17 commands were added; `docs/reports/command-coverage.md` is produced by `CommandCoverageReport`)

**Interfaces:**
- Consumes: everything above. Resolve entities with `Blitz3DState.Of(runtime).Entity(handle)` as `CollisionCommands` does; every command first needs the 3D mode (`World`).
- Produces these commands (signatures as the binder sees them; `float.NaN` defaults mean "not given": confirm `CommandRegistry.Bind` accepts a NaN default, and if not, allow it there with a test in `CommandRegistryTests`):

```csharp
[BlitzCommand] public static void EntityBody(BlitzRuntime runtime, int entity, float mass, int shape = 0)
[BlitzCommand] public static void FreeEntityBody(BlitzRuntime runtime, int entity)                    // no body: does nothing
[BlitzCommand] public static void WorldGravity(BlitzRuntime runtime, float x, float y, float z)
[BlitzCommand] public static void PhysicsRate(BlitzRuntime runtime, float updates_per_second)
[BlitzCommand] public static void PushEntity(BlitzRuntime runtime, int entity, float x, float y, float z, float px = float.NaN, float py = float.NaN, float pz = float.NaN)
[BlitzCommand] public static void ForceEntity(BlitzRuntime runtime, int entity, float x, float y, float z, float px = float.NaN, float py = float.NaN, float pz = float.NaN)
[BlitzCommand] public static void TwistEntity(BlitzRuntime runtime, int entity, float x, float y, float z)
[BlitzCommand] public static void EntityVelocity(BlitzRuntime runtime, int entity, float x, float y, float z)
[BlitzCommand] public static float EntityVelocityX(BlitzRuntime runtime, int entity)   // and Y, Z
[BlitzCommand] public static void EntitySpin(BlitzRuntime runtime, int entity, float pitch, float yaw, float roll)
[BlitzCommand] public static void EntityFriction(BlitzRuntime runtime, int entity, float friction)
[BlitzCommand] public static void EntityBounce(BlitzRuntime runtime, int entity, float bounce)
[BlitzCommand] public static int EntityAsleep(BlitzRuntime runtime, int entity)
[BlitzCommand] public static void WakeEntity(BlitzRuntime runtime, int entity)
[BlitzCommand] public static float CollisionForce(BlitzRuntime runtime, int entity, int collision_index)
```

- Messages, verbatim (`<Cmd>` is the command's name as written above):

| Condition | Message |
|---|---|
| any float argument NaN or infinite (a NaN default that was not given is not an argument) | `<Cmd>: every number must be finite` |
| a point given in part (one or two of px, py, pz) | `<Cmd>: give all of px, py, pz or none` |
| the entity has no body (every command except `EntityBody`, `FreeEntityBody`) | `<Cmd>: this entity has no body; call EntityBody first` |
| mass below 0 | `EntityBody: mass must be 0 or more` |
| shape outside 0..5 | `EntityBody: shape must be 0 to 5` |
| shape 2 or 5 (until Part 2) | `EntityBody: shapes 2 (polygons) and 5 (hull) are not implemented yet` |
| no size | `EntityBody: the entity has no size` |
| parent has a body | `EntityBody: a parent of this entity already has a body` |
| push, force, twist, velocity or spin on a static | `<Cmd>: a static body (mass 0) cannot be moved this way` |
| friction below 0 | `EntityFriction: friction must be 0 or more` |
| bounce outside 0..1 | `EntityBounce: bounce must be between 0 and 1` |
| rate 0 or less | `PhysicsRate: the rate must be more than 0` |
| collision index outside 1..count | the message `CollisionTime` gives today (`Collision index out of range`) |

- `Graphics3D`, `EndGraphics`, `Graphics` and the end of the run dispose the world's `PhysicsWorld` where `Blitz3DState` frees the world. That code must not load `Bolt.Physics` when no physics command ran: keep a flag in the command class's run state set by the first physics command, and call `PhysicsWorld.Find` only when it is set, from a separate method that is not inlined.

- [ ] **Step 1: Write the failing tests.** In `PhysicsCommandsTests` (same collection, traits and `GraphicsRun` helper as `World3DEntityTests` in that project; every program starts `Graphics3D 320,240,0,2`):

```csharp
[Fact] public void The_design_example_runs_and_the_crates_come_to_rest()
{   // the 3D example of the design with WorldGravity 0,-20,0 and no ball, 300 x UpdateWorld, then
    // Print Int(EntityY(crate)*10) for the lowest crate (cube half-height 1 on a ground whose top is at 0.5) -> "15"
    // and Print EntityAsleep(crate) -> "1"
}
[Fact] public void Without_WorldGravity_nothing_falls()                    // 60 updates: EntityY unchanged
[Fact] public void PushEntity_sets_the_velocity_that_EntityVelocityX_reads() // mass 4, PushEntity e,8,0,0 : Print EntityVelocityX(e) -> "2.0"
[Fact] public void EntityVelocity_round_trips()                             // 1,2,3 -> "1.0 2.0 3.0"
[Fact] public void A_resting_crate_reports_the_ground_through_the_Blitz_commands()
{   // after 30 updates: CountCollisions(crate) = 1, CollisionEntity(crate,1) = ground, CollisionNY > 0.99,
    // CollisionForce within 15% of mass * 20, CollisionTime = 0, CollisionSurface = 0, CollisionTriangle = 0
}
[Fact] public void EntityCollided_works_for_a_body()                        // EntityType ground,7 : EntityCollided(crate,7) = ground
[Fact] public void FreeEntityBody_twice_is_harmless_and_the_entity_stays()
[Fact] public void Graphics3D_again_starts_with_no_bodies_and_no_gravity()  // Review Focus 5: bodies and WorldGravity, then Graphics3D 320,240,0,2 again, a new crate with a body, 60 updates: it has not moved
[Fact] public void UpdateWorld_with_a_huge_step_returns()                   // Review Focus 3: UpdateWorld 1000000 finishes; the crate fell no further than 10 steps allow
[Theory]  // one row per line of the message table: program fragment, exact message
[InlineData("c=CreateCube() : EntityBody c,-1", "EntityBody: mass must be 0 or more")]
[InlineData("c=CreateCube() : EntityBody c,1,6", "EntityBody: shape must be 0 to 5")]
[InlineData("c=CreateCube() : EntityBody c,1,2", "EntityBody: shapes 2 (polygons) and 5 (hull) are not implemented yet")]
[InlineData("c=CreateCube() : ScaleEntity c,0,1,1 : EntityBody c,1", "EntityBody: the entity has no size")]
[InlineData("c=CreateCube() : x#=0 : EntityBody c,x/x", "EntityBody: every number must be finite")]
[InlineData("c=CreateCube() : PushEntity c,1,0,0", "PushEntity: this entity has no body; call EntityBody first")]
[InlineData("c=CreateCube() : EntityBody c,1 : PushEntity c,1,0,0,5", "PushEntity: give all of px, py, pz or none")]
[InlineData("c=CreateCube() : EntityBody c,0 : PushEntity c,1,0,0", "PushEntity: a static body (mass 0) cannot be moved this way")]
[InlineData("c=CreateCube() : EntityBody c,1 : EntityFriction c,-0.1", "EntityFriction: friction must be 0 or more")]
[InlineData("c=CreateCube() : EntityBody c,1 : EntityBounce c,1.5", "EntityBounce: bounce must be between 0 and 1")]
[InlineData("PhysicsRate 0", "PhysicsRate: the rate must be more than 0")]
[InlineData("p=CreateCube() : c=CreateCube(p) : EntityBody p,1 : EntityBody c,1", "EntityBody: a parent of this entity already has a body")]
[InlineData("EntityBody 7,1", "Entity does not exist")]
public void Errors(string program, string message)
[Fact] public void A_pivot_a_camera_and_a_light_can_have_bodies()           // Review Focus 4: each given EntityBody e,1 with gravity falls
```

In `PhysicsNamesTests` (plain `BlitzRun`, no window), beside the existing `A_user_function_shadows_a_command`:

```csharp
[Fact] public void A_user_function_shadows_a_physics_command() =>
    // not comparable with real Blitz3D (it has no PushEntity), so Bolt's own output is asserted
    Assert.Equal("10\n", BlitzRun.Output("Print PushEntity(5)\nFunction PushEntity(x)\nReturn x * 2\nEnd Function"));
[Fact] public void A_variable_named_like_a_physics_command_behaves_as_one_named_like_a_Blitz_command()
{   // First find out what Bolt does today with "cls = 3 : Print cls" (it either prints 3 or fails to compile with
    // some message) and pin that in its own test. Then assert that "worldgravity = 3 : Print worldgravity" has the
    // same outcome: the same output, or the same compile error message.
}
[Fact] public void A_program_without_physics_commands_does_not_load_the_physics_assemblies()
{   // run "Print 1" and a Graphics3D + CreateCube + UpdateWorld program in a fresh AssemblyLoadContext or child
    // process (use whichever the suite already uses for isolation; a child `bolt run` via the CLI test helper is fine)
    // and assert no loaded assembly is named Bolt.Physics, BepuPhysics or BepuUtilities.
}
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement `PhysicsCommands` and `CollisionForce`.** Validate in the command (messages above), then call `PhysicsWorld.For(world)`; convert nothing but the handle and the optional point.
- [ ] **Step 4: Add to `docs/blitz-differences.md`** a section "Added commands: physics (3D)" listing the 17 names with their one-line meanings from the design, and the sentence "Real Blitz3D has none of these; a program's own function of the same name replaces the command, as for any Blitz3D command."
- [ ] **Step 5: Run the whole solution's tests** (`dotnet test Bolt.sln -c Release`); update only reports and counts that changed because commands were added; everything else must pass unchanged.
- [ ] **Step 6: Commit** `feat(blitz): physics commands for 3D bodies`

---

### Task 9: Sample and final check

**Files:**
- Create: `samples/blitz/physics3d.bb` (if Blitz samples live elsewhere, put it beside the existing `.bb` samples the smoke tests run and say where in the commit)
- Modify: the smoke test that runs bundled Blitz samples headless (`tests/Bolt.Blitz.SmokeTests/DemoTests.cs` or `BundledExamplesTests.cs`, whichever lists them)

**Interfaces:**
- Consumes: Task 8's commands only.

- [ ] **Step 1: Write the sample**: the design's 3D example, extended to show every Part 1 command once: a ground, a wall of 5 x 4 crates (`EntityBody crate, 10`), a ball with `EntityBounce ball, 0.6` fired with `PushEntity` when the space bar is hit, a platform (mass 0) moved with `MoveEntity` each frame, `WorldGravity 0,-20,0`, on-screen `Text` of `CountCollisions(ball)` and `CollisionForce`, Esc to quit. Comments in plain words; no line a Blitz beginner could not read.
- [ ] **Step 2: Add it to the headless smoke test** as the other samples are (run for a fixed number of frames, no window shown, no sound); assert it ends without error.
- [ ] **Step 3: Full check.** `dotnet build Bolt.sln -c Release` (0 warnings, 0 errors); `dotnet test Bolt.sln -c Release` (all pass); `dotnet run -c Release --project spikes/physics-trial -- bounce` still runs (the spike is untouched).
- [ ] **Step 4: Commit** `feat(samples): physics3d.bb`

---

## Not in this plan (Part 2 and Part 3)

Hull, polygon and terrain shapes; the four joints, `JointLimits`, `FreeJoint`; all 2D commands and Aether. `EntityBody` shapes 2 and 5 stop with the "not implemented yet" message until Part 2.
