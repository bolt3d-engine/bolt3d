# Physics Part 3 (2D) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Blitz program can make 2D bodies in pixels (`b = CreateBody(crate, 1)`), set gravity, push them, join them, read their contacts and draw each with one `DrawBody`, with physics stepped by `UpdateBodies`.

**Architecture:** `Bolt.Physics` gains `World2D/`: a `PhysicsWorld2D` that owns one Aether world, converts pixels to units at its edge and steps in fixed steps. `Bolt.Blitz` gets one command class, `BodyCommands`, whose run state owns the 2D world, gives its bodies and joints handles in the run's `HandleTable`, and frees them on the display-closing hook; `BlitzGraphics` gains one method that draws an image frame as a turned quad in the open sprite batch.

**Tech Stack:** .NET 10, Aether.Physics2D 2.2.0 (MS-PL), xUnit 2.9.3.

**Spec:** `docs/superpowers/specs/2026-12-03-physics-design.md` ("### 2D" table and behaviour, "Runtime errors", "Architecture", "Testing", "Third-party"). Measurements: `spikes/physics-trial/RESULTS.md` (Aether sections); working Aether code: `spikes/physics-trial/AetherTrial.cs`. Patterns to copy: `src/Bolt.Blitz/Runtime/Commands/PhysicsCommands.cs` (validation first, `PhysicsBridge`, run-state flag) and `tests/Bolt.Blitz.SmokeTests/PhysicsCommandsTests.cs`.

**Scope:** Part 3 of the design: every command of the "### 2D" table (38), the 2D behaviour, the 2D runtime errors, the sample `physics2d.bb`. Built in parallel with Part 2 (3D shapes and joints) on its own branch cut from `cedca3f`; the two never depend on each other.

## Global Constraints

- Never modify, run or commit anything under `Original/`, `My Code/`, `External/`, `.superpowers/`. Push nothing. Merge nothing into `main`.
- Build must end with `0 Warning(s)` and `0 Error(s)`: `dotnet build Bolt.sln -c Release` (warnings are errors).
- A program that uses no physics command behaves exactly as today and never loads `Bolt.Physics.dll`, `BepuPhysics.dll`, `BepuUtilities.dll` or `Aether.Physics2D.dll`. A program that uses only 2D physics commands never loads `BepuPhysics.dll`; one that uses only 3D physics commands never loads `Aether.Physics2D.dll`.
- The compiler stays on `System.Linq.Expressions`; commands are `[BlitzCommand]` static methods in a `[BlitzCommands]` class. `BlitzProgram.cs:47` already merges every registered command into the compiler's table, so no command list file changes.
- Angles in degrees at the command surface. No string constants as arguments.
- Every runtime error is a `BlitzRuntimeException` whose message is given verbatim in this plan.
- Physics steps on one thread, in fixed steps, never reading a clock: the same program gives the same numbers every run.
- No gravity until the program calls `BodyGravity`.
- A program's own function may replace a physics command, exactly as it may replace `Rnd` today (owner's decision, corrected 2026-12-03).
- Tests make no sound and do not move the real mouse. Never kill processes by name.
- Commit after every task; messages end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`.
- Part 3's own: everything the programmer sees is pixels, pixels per second, degrees (clockwise on screen, y down) and degrees per second; the conversion to Aether's units happens only inside `src/Bolt.Physics/World2D/` and Aether's `Vector2` never appears in a public or internal signature outside that folder (the API uses `System.Numerics.Vector2`).
- Never change a static of Aether's `Settings` class (they are process-wide; the trial measured the defaults).
- GPU 2D only (owner's standing rule): `DrawBody` is one textured quad in the open frame's sprite batch; no rotated image is ever made per draw, no pixel of a body is drawn on the CPU except by `DrawImage`'s own small-draw path at angle 0.
- `BodyCommands` names no type of `Bolt.Physics` or Aether outside `BodyBridge` (methods `[MethodImpl(MethodImplOptions.NoInlining)]`), not in fields, signatures, locals or its run state.
- Edits to files Part 2 also touches are append-only and limited to what "Files shared with the other part" lists.

## Review Focus

1. **Arguments that are not finite numbers** (`PositionBody b, 0.0/0.0, 0`, `BodyGravity 0, 1/0`, `PushBody b, 1e39*10, 0`): a runtime error naming the command, never a NaN reaching Aether. Tests in Task 5 (commands) and Tasks 1-2 (library throws `ArgumentOutOfRangeException`).
2. **`FreeBody` on a body that others rest on or that has joints**: the others fall and wake, no collision record names the freed body, its joints' handles give "Body joint does not exist", no exception. Tests in Task 3, Task 4 and Task 7.
3. **`FreeImage`, `Graphics`, `Graphics3D`, `EndGraphics` or the end of the run while bodies live**: `FreeImage` leaves the body and only `DrawBody` fails; the other four free the 2D world (disposed, every body and joint handle dead, a new world with defaults afterwards). Tests in Task 5 and Task 6.
4. **`UpdateBodies` with a huge or odd time** (`UpdateBodies 1000000`, `0`, `-1`, NaN): at most 10 steps of 1/60 s, none for 0 or less; the program does not hang. Tests in Task 1 and Task 5.
5. **`DrawBody` under `Viewport`, `Origin`, a mask colour, or into an image buffer**: a turned quad cannot be clipped on the CPU as `DrawImage` is, so the viewport must clip it on the GPU, the origin must move it and masked pixels must stay transparent. Tests in Task 6.

## Verified library facts (Aether.Physics2D 2.2.0)

From the XML docs and a throwaway program outside the repository (2026-12-04); the plan relies on each.

- `new World()` has gravity (0, -9.80665): always construct `new World(Vector2.Zero)`.
- Angles: a body at rotation θ maps local (1, 0) to (cos θ, sin θ). With y down on screen that is clockwise, which is how `RotateImage` (`ImageTransform.Rotation(d)`: x' = cos·x − sin·y, y' = sin·x + cos·y, so (1,0) → (cos, sin)) and `Frame.DrawTexture(..., rotationDegrees, origin)` turn. So **Blitz degrees = Aether radians × 180/π, no sign change, no y flip**: Aether's y is Blitz's y divided by `PixelsPerUnit`.
- `Body.Rotation` is not wrapped (1 rad/s for 10 s reads 10). Angular speed is capped at π/2 per step (asked 200 rad/s, got 94.25): 5400 degrees per second at 60 steps.
- Linear speed cap 2 units per step: asked 200 units/s, moved and read back 120.
- Mass: a fixture's density × area gives `Body.Mass` and inertia together; setting `Body.Mass` afterwards changes the mass but not the inertia (2 × 1 box: mass 5, inertia still 0.8333). So mass is set through density = mass / area in units², never through `Body.Mass`.
- `ApplyForce` acts for one step and is cleared (one step of 60 on mass 1 gave +1, the next step +0).
- Fixture defaults: friction 0.2, restitution 0. `Settings.MixFriction(a, b)` = √(ab) (0.25, 1 → 0.5; 0, 1 → 0); `Settings.MixRestitution` = max (0.2, 0.8 → 0.8): the same pair rules as Part 1. A contact keeps the mixed values it was made with: setting `Fixture.Friction` to 0 under a resting box moved it 0 in 2 s; also setting each existing `Contact.Friction` moved it 6.8 units. `Contact.Friction` and `Contact.Restitution` are settable.
- Restitution, ball dropped 2 units under 9.81: asked 0, 0.5, 1 gave 0, 0.51, 1.03 of the arrival speed. With no gravity, an arrival at 0.8 units/s with restitution 1 stops; at 1.5 it bounces back at 1.5 (`VelocityThreshold` = 1 unit/s). The 1.03 is a single hit's speed ratio read across a step; over 15 bounces in 20 s (no damping) restitution 1 rose to peaks of 1.933 and 1.997 alternately for a drop of 2.0, never above the start; 0.98 decayed to 0.98, 0.97 to 0.75, 0.95 to 0.55 in 20 s.
- Moved statics (kinematic sweep), measured with the plan's scheme (set velocity = Δ/dt, step, then `SetTransform` to the target and velocity 0): `Body.BodyType = BodyType.Kinematic` works on a live static body and wakes the sleeping box on it; a moving kinematic body also wakes what it touches by itself. A box (friction 0.5, gravity 9.81) on a platform moved 1/16 unit per step for 120 steps was carried 6.09 of 7.5 units (81%): the shortfall, 1.41, is exactly the slip from rest v²/(2μg) = 1.43, and after the platform stopped (velocity 0) the box slid on 1.38 the same way; it stayed on top. A kinematic wall moved 1/32 unit per step into a resting box pushed it with no overlap at all. A kinematic plank turned 15 degrees in 30 steps turned the box lying on it by 14.94 degrees and carried it down. So the carry test uses friction 1 and gravity 600 px/s², where the slip is 12 px of 240.
- `Body.Awake` is true for a static body. `SetTransform` keeps velocity but does not wake the body; setting `LinearVelocity` or `Awake = true` wakes it. Moving a static from under a sleeping box leaves the box asleep in the air; waking the bodies found by `World.QueryAABB` around the static (`Fixture.GetAABB(out aabb, 0)`) first made it fall. `World.Remove(body)` wakes the bodies that touched it.
- Contacts: after `Step`, `Body.ContactList` (`ContactEdge.Other`, `.Contact`, `.Next`) holds touching and merely-near pairs (`IsTouching` false for AABB overlap only). `Contact.GetWorldManifold(out normal, out points)` gives a normal from `FixtureA`'s body to `FixtureB`'s and `Manifold.PointCount` points (a box flat on an edge: 2, midway between the surfaces). A resting pair that fell asleep still reads `IsTouching`. A ball bouncing with restitution 1 is touching after exactly one step per bounce (steps 37 and 113), so reading after every step catches every hit.
- `World.RayCast(callback, p1, p2)`: the callback gets (fixture, point, normal, fraction) in any order; returning the fraction clips the ray. A fixture containing the start point is skipped (start inside box a: b behind it was hit). Edges are hit from both sides. A zero-length ray calls nothing and throws nothing. A body with no fixture is never hit.
- `RevoluteJoint(bodyA, bodyB, worldAnchor, useWorldCoordinates: true)`; `LimitEnabled`, `SetLimits(lower, upper)` in radians on `JointAngle` = angle(B) − angle(A) − `ReferenceAngle` (the difference when made). A bar pinned at its left end to a fixture-less static body (A = world, B = bar) under gravity +y with limits 0..30° swung to at most 31.7° (−30..0: stayed at 0); with A and B swapped the sign flips. Pin drift 0. A bar resting on its limit fell asleep.
- `WeldJoint(bodyA, bodyB, anchorA, anchorB, true)` with `FrequencyHz` 0 keeps distance and relative angle exactly (two overlapping welded boxes dropped on an edge: unchanged after 5 s). `Joint.CollideConnected` is false by default.
- `DistanceJoint(bodyA, bodyB, anchorA, anchorB, true)`: `Length` defaults to the distance when made; `Frequency` 1 Hz, `DampingRatio` 0 oscillates with a period of 60 steps; ratio 1 settles to `Length` (error 0.0002 after 5 s); `Frequency` 0 is a rigid rod (error 0).
- `World.Remove(body)` removes the body's joints (`JointList.Count` 1 → 0).
- `IsBullet`: a ball of radius 0.1 at 100 units/s passed a dynamic wall 0.1 thick without it and not with it.
- Boxes of 1/32 and 0.001 units and a zero-length edge are accepted without an exception (so sizes are checked by the wrapper, not by Aether).

---

## File Structure

| File | Responsibility |
|---|---|
| `src/Bolt.Physics/Bolt.Physics.csproj` (modify) | package reference to Aether.Physics2D 2.2.0 |
| `src/Bolt.Physics/World2D/PhysicsWorld2D.cs` (create) | the Aether world: pixels per unit, gravity, stepping, bodies, joints, contacts, the pick |
| `src/Bolt.Physics/World2D/Body2D.cs` (create) | one body: pose, motion, surface, sleep, its contact records; `Contact2D` |
| `src/Bolt.Physics/World2D/BodyJoint2D.cs` (create) | one joint: pin, weld or spring; limits |
| `src/Bolt.Physics/World2D/Units2D.cs` (create) | the pixel/degree to unit/radian conversions, in one place |
| `src/Bolt.Blitz/Runtime/Commands/BodyCommands.cs` (create) | the 38 commands, their run state, `BodyBridge`, `BodyLook` |
| `src/Bolt.Blitz/Runtime/Graphics/BlitzGraphics.Blit.cs` (modify) | `DrawImageTurned`: an image frame as a turned quad |
| `tests/Bolt.Physics.Tests/World2D/` (create) | library tests |
| `tests/Bolt.Blitz.SmokeTests/BodyCommandsTests.cs` (create) | commands through Blitz programs, lifetime, loading |
| `tests/Bolt.Blitz.Tests/Conformance/BodyNamesTests.cs` (create) | names and loading without a window |
| `samples/blitz/physics2d.bb` (create) | the sample |
| `docs/third-party.md`, `docs/blitz-differences.md`, `BuiltInSignatureTests.cs`, `DemoTests.cs` (modify, append) | package row and note; added commands; signatures; the sample's smoke test |

---

### Task 1: Aether in `Bolt.Physics`: the 2D world, its bodies and stepping

**Files:**
- Modify: `src/Bolt.Physics/Bolt.Physics.csproj` (add `<PackageReference Include="Aether.Physics2D" Version="2.2.0" />` beside BepuPhysics), `docs/third-party.md`
- Create: `src/Bolt.Physics/World2D/PhysicsWorld2D.cs`, `Body2D.cs`, `Units2D.cs`
- Test: `tests/Bolt.Physics.Tests/World2D/Scene2D.cs` (helpers: `Run(world, updates, elapsed = 1)`, `Ground(world, y)` = a line from (-1000, y) to (2000, y)), `World2DTests.cs`, `Stack2DTests.cs`

**Interfaces:**
- Consumes: nothing of Part 1 (the 2D world never touches `PhysicsWorld` or Bepu).
- Produces (namespace `Bolt.Physics`; `Vector2` is `System.Numerics.Vector2`, in pixels):

```csharp
public sealed class PhysicsWorld2D : IDisposable
{
    public PhysicsWorld2D();                       // Aether world with zero gravity, plus one hidden static body with no fixture (the joints' "world")
    public float PixelsPerUnit { get; set; }       // default 32; <= 0 or non-finite -> ArgumentOutOfRangeException;
                                                   // set while BodyCount > 0 -> InvalidOperationException("bodies exist")
    public Vector2 Gravity { get; set; }           // pixels per second squared; default zero; non-finite -> ArgumentOutOfRangeException
    public float TopSpeed { get; }                 // 2 * PixelsPerUnit * 60 pixels per second
    public int BodyCount { get; }                  // bodies made and not removed (not the hidden one)
    public int StepsTaken { get; }
    public bool IsDisposed { get; }
    public Body2D CreateBox(float width, float height, float mass, Vector2 origin);   // origin: the body's origin as a point of the box from its top-left
    public Body2D CreateCircle(float radius, float mass, Vector2 centre);              // centre: from the body's origin
    public Body2D CreateLine(Vector2 from, Vector2 to);                               // static; origin at the midpoint, angle 0
    public IReadOnlyList<BodyJoint2D> RemoveBody(Body2D body);                         // the joints removed with it (empty until Task 4)
    public void Update(float elapsed);
    public void Dispose();                         // Aether world cleared and dropped; every body IsRemoved; later calls -> ObjectDisposedException
}
public sealed class Body2D
{
    public PhysicsWorld2D World { get; }
    public bool IsStatic { get; }  public bool IsRemoved { get; }
    public float Mass { get; }                     // as given; 0 = static
    public int Handle { get; set; }                // the caller's number for it (Bolt.Blitz: its handle); 0 until set
    public object? Tag { get; set; }               // the caller's data (Bolt.Blitz: the image it draws)
    public Vector2 Position { get; set; }          // the origin, pixels; set: dynamic = teleport, static = moved (see below)
    public float Angle { get; set; }               // degrees clockwise; get in [-180, 180); set: as Position, about the origin
    public Vector2 Velocity { get; set; }          // pixels per second; (0,0) for a static; set on a static -> InvalidOperationException("a static body cannot be moved this way"); set wakes
    public bool Asleep { get; }                    // false for a static (Aether says Awake = true for statics)
}
```

- New bodies start at (0, 0), angle 0, friction 0.5, bounce 0, linear and angular damping 0.03 (3% per second, as the trial and Part 1) **(planner's call)**. Box: Aether `CreateRectangle(w/ppu, h/ppu, density, offset)` with offset = ((w/2 − origin.X)/ppu, (h/2 − origin.Y)/ppu). Circle: `CreateCircle(r/ppu, density, centre/ppu)`. Density = mass / (area in units²); static bodies use `BodyType.Static` and density 0. Line: static body at the midpoint with `CreateEdge(from − mid, to − mid)` in units. Aether `Body.Tag` = the `Body2D`.
- Exceptions: width, height or radius not finite or `<= 0`, mass not finite or `< 0`, any vector component not finite: `ArgumentOutOfRangeException`. `CreateLine` with `from == to`: `ArgumentException("the two ends must not be the same point")`. A body of another world or removed: `ArgumentException`.
- **Units (planner's call, the whole table):** length, position, push point, spring length: px / ppu. Velocity: (px/s) / ppu. Gravity: (px/s²) / ppu. Angle: rad = deg × π/180 (same sign). Spin: rad/s = (deg/s) × π/180. Mass: the same number (a plain mass, as in `EntityBody`). Impulse: (mass·px/s) / ppu, so `Push(J)` changes the velocity by J / mass pixels per second at any ppu. Force: (mass·px/s²) / ppu. Friction, bounce, spring frequency and damping ratio: unchanged. With mass unchanged and every length divided by ppu, inertia scales by 1/ppu² and an off-centre push gives the same spin at any ppu. The bounce threshold (Aether's `VelocityThreshold`, 1 unit/s) is ppu pixels per second: 32 by default.
- Dynamic body, teleport rule (planner's call, the 3D rule kept): setting `Position` or `Angle` wakes every dynamic body whose fixtures' AABBs overlap this body's before the move (`World.QueryAABB`), calls `SetTransform` (velocity kept), wakes those overlapping after it, and wakes the body itself.
- Static body (mass 0, lines included), moved statics (controller's ruling, the 3D rule of Part 1's `BodySync.Move`/`FinishMove`): setting `Position` or `Angle` only records the asked pose (`Target`); reads return it at once. At the next `Update`, before the steps:
  - the first time, the Aether body becomes `BodyType.Kinematic` (verified to work on a live body; it keeps its fixtures and stays "static" to every caller: `IsStatic` true, `Mass` 0, `Asleep` false, velocity and spin read 0, mass-0 errors unchanged);
  - with `n` steps of `dt`, its sweep velocity is (target position − current position) / (n·dt) and its angular velocity (target angle − current angle, the short way round) / (n·dt); it is set awake;
  - if the update takes no step, or the velocities are not finite, or a step would move it more than Aether can (`|Δposition| / n > 2` units, `|Δangle| / n > 90` degrees), it is repositioned instead: `SetTransform` to the target with zero velocity, waking what overlaps it before and after (the teleport's `QueryAABB` wake);
  - after the steps a swept body is put exactly at its target with `SetTransform`, linear and angular velocity 0, so a platform the program stops moving does not keep pushing.
  A moved static therefore carries and pushes what touches it (friction carries a box on a platform; a box at rest slips until it reaches the platform's speed, over v²/(2·friction·g), as a real box does). A kinematic body does not collide with statics or other kinematic bodies (Aether), as Part 1's moved statics do not.
- `Angle` get: `d = rotation × 180/π; d − 360 × floor((d + 180) / 360)` **(planner's call: as `EntityYaw`, never unbounded)**.
- Stepping, `Update(elapsed)`: if `BodyCount == 0`, or `elapsed` is not finite or `<= 0`, take no step. Otherwise `t = elapsed / 60`, `n = max(1, min(10, ceil(t × 60 − 0.0001)))`, and take `n` steps of `min(t / n, 1/60)` seconds (the same rule and cap as Part 1's `UpdateWorld`; so one call advances at most 10/60 s).
- `docs/third-party.md`: a row after the BepuUtilities row, `| Aether.Physics2D | 2.2.0 | MS-PL | `Bolt.Physics` | rigid-body physics in 2D, fully managed |`, and after the table a section `## Aether.Physics2D and the MS-PL`: MS-PL allows use of the binary freely; it asks that the library's own source, if redistributed, stays under MS-PL; Bolt does not redistribute it.

- [ ] **Step 1: Write the failing tests**

```csharp
// World2DTests
[Fact] public void PixelsPerUnit_is_32_and_changes_only_without_bodies()   // 64 accepted; after CreateBox: set throws InvalidOperationException; after RemoveBody of it: accepted
[Theory] [InlineData(0f)] [InlineData(-1f)] [InlineData(float.NaN)] [InlineData(float.PositiveInfinity)]
public void PixelsPerUnit_must_be_positive_and_finite(float ppu)
[Fact] public void Gravity_starts_at_zero_and_must_be_finite()
[Fact] public void Sizes_and_masses_are_checked()                         // width 0, radius -1, NaN mass, mass -1: ArgumentOutOfRangeException; line (5,5)-(5,5): ArgumentException
[Fact] public void A_box_rests_on_its_origin_offset()                     // CreateBox(40, 20, 2, origin (10, 5)) at (100, 100), gravity (0, 600), ground at 200: after 3 s Position.Y within 0.5 of 185, Mass == 2
[Fact] public void A_circle_rests_on_its_centre_offset()                  // CreateCircle(10, 1, centre (0, 5)): rests at Position.Y 185 within 0.5
[Fact] public void A_line_is_static_with_its_origin_in_the_middle()        // (0,200)-(640,220): IsStatic, Position (320, 210), Angle 0; a box dropped on it stops above it
[Fact] public void Without_gravity_a_body_stays_where_it_is()             // 120 updates: Position unchanged within 1e-3
[Fact] public void With_gravity_a_body_falls_as_physics_says()            // gravity (0, 600), 60 updates: Velocity.Y in 580..600, fell 290..305 px
[Fact] public void Bodies_lose_3_percent_of_their_speed_per_second()      // Velocity (100, 0), no gravity, 60 updates: 97 within 0.5
[Theory] [InlineData(32f, 64f)] [InlineData(16f, 32f)]
public void Nothing_goes_faster_than_the_top_speed(float ppu, float perUpdate) // Velocity (10000, 0); one update moves perUpdate within 0.5; Velocity.X == TopSpeed within 1 (3840 at 32)
[Fact] public void Position_and_Angle_round_trip()                         // (123.5, -40) and 30: same within 1e-3; Angle 190 reads -170, -190 reads 170; setting Angle leaves Position
[Fact] public void A_teleport_keeps_velocity_and_wakes()                  // falling at vy; Position up 100 px; next update vy within 2% of before; a sleeping body set elsewhere is awake
[Fact] public void Repositioning_a_static_wakes_what_rested_on_it()      // box asleep on a static box; static moved 5000 px down in one update (a reposition): box awake, falls more than 10 px in 30 updates (fails without the QueryAABB wake)
// moved statics: gravity (0, 600), platform = static box 200 x 8, box of 32 mass 1 resting on it, friction 1 on both
[Fact] public void A_platform_moved_every_update_carries_what_stands_on_it() // Position += (2, 0) before each of 120 updates (240 px): the box moved at least 216 px (90%; measured slip from rest is v²/2μg = 12 px) and its bottom is within 1 px of the platform's top
[Fact] public void A_wall_moved_into_a_resting_box_pushes_it()            // static wall 8 x 64 moved 1 px per update for 240 updates into a box on a ground line: the box is ahead of the wall, never overlapping it by more than 1 px
[Fact] public void A_platform_that_stops_stops_pushing()                  // after the carry test, 60 updates without moves: the platform's Position is where it was put (within 1e-3), its velocity 0; the box comes to rest within v²/(2·μ·g) + 1 px of where it was
[Fact] public void A_jump_too_far_for_one_step_is_a_reposition()          // the platform moved 5000 px sideways in one update: it is exactly there; the box it leaves does not gain more than 1 px/s sideways (not thrown) and then falls
[Fact] public void Turning_a_static_plank_turns_what_lies_on_it()         // static plank 192 x 8, box 16 x 32 resting 64 px right of its origin; Angle += 0.5 for 30 updates: box Angle in 13..16, the box has moved down
[Fact] public void A_moved_static_stays_static_to_callers()               // after moves: IsStatic, Mass 0, Asleep false, Velocity (0,0), Velocity set still throws
[Fact] public void A_moved_line_carries_too()                             // CreateLine as the platform: the carry test's 90%
[Theory] [InlineData(1000f, 10)] [InlineData(0f, 0)] [InlineData(-1f, 0)] [InlineData(float.NaN, 0)] [InlineData(float.PositiveInfinity, 0)]
[InlineData(1f, 1)] [InlineData(2f, 2)] [InlineData(0.5f, 1)]
public void Steps_per_update(float elapsed, int steps)                    // one body; StepsTaken after one Update(elapsed)
[Fact] public void A_world_without_bodies_takes_no_steps()
[Fact] public void Dispose_frees_everything()                              // IsDisposed; bodies IsRemoved; CreateBox -> ObjectDisposedException
// Stack2DTests (the trial's measures: ground line, ten boxes of side s, gap 1% of s)
[Theory] [InlineData(32f, 313.9f)] [InlineData(128f, 1255.7f)]
public void A_stack_of_10_stands_and_sleeps(float s, float g)             // after 10 s: top within s/2 of ideal, none more than s/4 sideways, no overlap above 1% of s; every box Asleep, first all asleep before 5 s
[Fact] public void Two_runs_give_identical_positions()                    // the 32 px stack mid-fall (after 0.5 s): every coordinate bit-equal
```

- [ ] **Step 2: Run; expect failures.** `dotnet test tests/Bolt.Physics.Tests -c Release --filter FullyQualifiedName~World2D`
- [ ] **Step 3: Implement** `Units2D` (static conversions, the only place `PixelsPerUnit` is applied), `PhysicsWorld2D`, `Body2D` (pose, velocity, asleep, the moved-static `Target` and internal `Kinematic` flag, cleared by `RemoveBody`). Gravity is stored in pixels and written to Aether as `Gravity / ppu` whenever either changes.
- [ ] **Step 4: Run all of `tests/Bolt.Physics.Tests`; expect pass. Build the solution; expect 0 warnings.**
- [ ] **Step 5: Commit** `feat(physics): 2D world on Aether, in pixels, stepped in fixed steps`

---

### Task 2: Spin, pushes, forces, surface, bullets, sleep

**Files:**
- Modify: `src/Bolt.Physics/World2D/Body2D.cs`, `PhysicsWorld2D.cs`
- Test: `tests/Bolt.Physics.Tests/World2D/Motion2DTests.cs`

**Interfaces:**
- Produces on `Body2D`:

```csharp
public float Spin { get; set; }                       // degrees per second, positive turns as Angle grows (clockwise); 0 for a static; set rules as Velocity
public float Friction { get; set; }                   // default 0.5; < 0 or non-finite -> ArgumentOutOfRangeException
public float Bounce { get; set; }                     // default 0; outside 0..1 or non-finite -> ArgumentOutOfRangeException
public bool Bullet { get; set; }                      // Aether IsBullet; allowed on a static (no effect)
public void Wake();                                   // nothing for a static
public void Push(Vector2 impulse, Vector2? point = null);   // at once; point is a world point in pixels; wakes
public void Force(Vector2 force, Vector2? point = null);    // collected; acts during the next Update only
```

- `Push`, `Force`, `Spin` set on a static body: `InvalidOperationException("a static body cannot be moved this way")`. Non-finite components: `ArgumentOutOfRangeException`.
- Force: `Update` applies each body's collected force (`ApplyForce(force / ppu, point / ppu)`) before every one of its `n` steps, so it acts for the time actually simulated (Part 1's final-review ruling), then clears every collected force at the end of the call, also when no step was taken.
- Friction and bounce change the body's fixtures and also every existing contact on its `ContactList` (`Contact.Friction = Settings.MixFriction(a, b)`, `Contact.Restitution = Settings.MixRestitution(a, b)`), because Aether keeps a contact's mixed values (verified). **Pair rules (planner's call): Aether's defaults, √(ab) for friction and the larger for bounce, which are Part 1's rules exactly.**
- `SpinBody` sign **(planner's call)**: positive spin makes `Angle` grow, i.e. turns clockwise on screen, the way a positive `RotateBody` angle turns.

- [ ] **Step 1: Write the failing tests** (no gravity unless stated)

```csharp
[Theory] [InlineData(16f)] [InlineData(32f)] [InlineData(64f)]
public void Push_changes_velocity_by_impulse_over_mass(float ppu)       // mass 4, Push((8,0)): Velocity.X == 2 within 1e-3, at once (forgetting /ppu gives 2*ppu)
[Fact] public void An_off_centre_push_spins_the_same_at_any_scale()     // box 32 mass 1, Push((0,100)) at Position + (16,0): Spin > 0 (clockwise), equal at ppu 16 and 64 within 0.1%
[Fact] public void Force_lasts_one_update()                             // mass 2, Force((120,0)): after one update Velocity.X 1 within 0.01; after one more without it, not grown
[Fact] public void A_force_acts_for_the_time_simulated()                // mass 2, gravity (0,600), Force((0,-1200)) before each of Update(1), (10), (20), (100): vy within 0.5 of 0 after each
[Fact] public void Force_every_update_accelerates_steadily()            // mass 2, Force((120,0)) for 60 updates: Velocity.X within 3% of 60
[Fact] public void Spin_turns_clockwise_as_Angle_grows()               // Spin 90 for 60 updates: Angle in 86..90
[Fact] public void Spin_has_a_top_speed()                               // Spin 10000, one update: Spin == 5400 within 1
[Fact] public void A_static_body_cannot_be_pushed_spun_or_given_velocity() // each throws; Velocity (0,0), Spin 0 read
[Fact] public void Non_finite_values_are_refused()                      // every setter and Push/Force with NaN or infinity: ArgumentOutOfRangeException
// slope: a static box 800 x 20 at Angle 20 (top falls to the right), a box of 32 resting on it at Angle 20, gravity (0, 313.9)
[Fact] public void Friction_0_slides_and_friction_1_holds()             // 2 s: both 0 moved more than 150 px; both 1 less than 3 px; default 0.5 less than 3 px
[Fact] public void Pair_friction_is_the_geometric_mean()               // 1 and 0: slides like 0
[Fact] public void Friction_changed_while_resting_applies_at_once()    // rest 2 s at 1, set both to 0: moves more than 100 px in the next 2 s (fails if contacts are not updated)
// bounce: ball radius 16, centre 80 px above a ground line, gravity (0, 313.9)
[Fact] public void Bounce_gives_back_about_that_much_speed()           // 0.5: rebound / arrival speed in 0.45..0.56; 0: rebound below 1 px/s
[Fact] public void The_larger_bounce_of_a_pair_is_used()               // ball 0, ground 0.5: as 0.5
[Theory] [InlineData(32f, 25.6f, false)] [InlineData(32f, 48f, true)] [InlineData(64f, 48f, false)]
public void Arrivals_slower_than_PixelsPerUnit_do_not_bounce(float ppu, float speed, bool bounces) // bounce 1, no gravity, onto the line
[Theory] [InlineData(false, true)] [InlineData(true, false)]
public void Only_a_bullet_stops_at_a_thin_moving_wall(bool bullet, bool through) // ball r 3.2 at 3200 px/s from 160 px, dynamic wall 3.2 x 320; a static wall stops both
[Fact] public void A_resting_body_falls_asleep_and_Wake_wakes_it()     // gravity, ground: Asleep within 3 s; Wake: false; a static is never asleep
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run; expect pass.**
- [ ] **Step 5: Commit** `feat(physics): 2D spin, push, force, friction, bounce, bullets, sleep`

---

### Task 3: Contacts and the pick

**Files:**
- Modify: `src/Bolt.Physics/World2D/PhysicsWorld2D.cs`, `Body2D.cs`
- Test: `tests/Bolt.Physics.Tests/World2D/Contacts2DTests.cs`, `Pick2DTests.cs`

**Interfaces:**
- Produces:

```csharp
public readonly record struct Contact2D(Body2D Other, Vector2 Point);     // Point in pixels
public IReadOnlyList<Contact2D> Body2D.Contacts { get; }                  // what it touched in the last Update that took a step
public Body2D? PhysicsWorld2D.Pick(Vector2 from, Vector2 to, out Vector2 point);  // point (0,0) on a miss
```

- Records (planner's call): at the start of an `Update` that takes steps every body's records are cleared. After **each** step, every Aether contact that `IsTouching` and `Enabled`, whose two bodies are not the hidden one, and of which at least one body is dynamic and `Awake`, gives one record to each of its bodies: the other body, and the point = the mean of the world manifold's `PointCount` points × ppu (on the surface, midway between the two shapes). A body keeps one record per other body per update, in the order first seen; a later step replaces that record's point. So a contact that lasted one step of a ten-step update is reported, a resting pair that is asleep reports nothing, and an update with no step leaves the records as they were. No normal is kept (no command reads one).
- `RemoveBody` also removes every record naming the removed body from the bodies it touched (records are symmetric, so walk its own list), clears its own, sets its Aether `Tag` to null.
- Pick (planner's call): a zero-length line returns null with no cast. Otherwise `World.RayCast` from `from/ppu` to `to/ppu`; keep the fixture with the smallest fraction; return its `Body2D` and the hit point × ppu. Static bodies and lines are seen; a body whose shape contains `from` is skipped (Aether's rule), so a pick starting inside a body finds what lies beyond it; the hidden joint body has no fixture and is never hit.

- [ ] **Step 1: Write the failing tests**

```csharp
// Contacts2DTests (gravity (0,600), ground line at 400, box 32 mass 1 dropped from Y 350)
[Fact] public void A_landed_box_and_the_ground_report_each_other()      // update 20 (awake): box.Contacts == [ (ground, P) ] with P.Y within 1 of 400 and P.X within 16 of the box's X; ground.Contacts == [ (box, same P) ]
[Fact] public void Nothing_is_reported_before_they_touch()             // updates 1..5: empty
[Fact] public void A_sleeping_pair_reports_nothing()                   // after 5 s, both Asleep/static: both empty
[Fact] public void A_touch_inside_a_long_update_is_reported()           // ball bounce 1 dropped onto the ground, Update(10) repeatedly: some update reports the ground although the ball is in the air at that update's end (fails if only the last step is read)
[Fact] public void One_record_per_pair_per_update()                    // a box resting with two manifold points: Count 1
[Fact] public void Removing_a_body_takes_its_records_from_the_others()  // two boxes stacked on the ground, update 20; RemoveBody(lower): upper has no record naming it; next updates: upper falls onto the ground and reports it; no exception
// Pick2DTests (no gravity)
[Fact] public void Pick_returns_the_nearest_body_and_where_it_was_hit() // boxes of 40 at x 100 and 200 on y 100; pick (0,100)-(400,100): the one at 100, point (80, 100) within 0.5
[Fact] public void Pick_sees_statics_and_lines()                        // a line from (300,0) to (300,200) is hit at (300,100)
[Fact] public void A_pick_starting_inside_a_body_finds_the_next_one()   // from (100,100): the box at 200
[Fact] public void A_miss_and_a_zero_length_pick_return_null_and_0_0()
[Theory] [InlineData(90f, true)] [InlineData(-90f, false)]
public void Angle_turns_clockwise_on_screen(float angle, bool below)    // bar 64 x 8, origin (0, 4), at (100, 100), Angle = angle: a pick (90,150)-(110,150) hits it only when below, a pick (90,50)-(110,50) only when not
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run; expect pass.**
- [ ] **Step 5: Commit** `feat(physics): 2D contact records and the pick`

---

### Task 4: Joints

**Files:**
- Create: `src/Bolt.Physics/World2D/BodyJoint2D.cs`
- Modify: `src/Bolt.Physics/World2D/PhysicsWorld2D.cs`, `Body2D.cs`
- Test: `tests/Bolt.Physics.Tests/World2D/Joints2DTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum BodyJointKind { Pin, Weld, Spring }
public sealed class BodyJoint2D
{
    public BodyJointKind Kind { get; }
    public Body2D Body1 { get; }  public Body2D? Body2 { get; }   // null: the world
    public bool IsRemoved { get; }
    public int Handle { get; set; }
    public float Angle { get; }                    // pin: how far Body1 has turned relative to Body2 since made, degrees (JointAngle); 0 otherwise
    public void SetLimits(float minDegrees, float maxDegrees);
}
// on PhysicsWorld2D
public BodyJoint2D CreatePin(Body2D body1, Body2D? body2, Vector2 point);            // point in pixels
public BodyJoint2D CreateWeld(Body2D body1, Body2D? body2);
public BodyJoint2D CreateSpring(Body2D body1, Body2D body2, float length, float frequency, float damping);
public void RemoveJoint(BodyJoint2D joint);                                            // a removed joint: nothing
public IReadOnlyList<BodyJoint2D> Body2D.Joints { get; }
```

- Aether mapping: bodyA = `body2` (or the hidden static body), bodyB = `body1`, so that a pin's `JointAngle` is body1's turn relative to body2 (verified). Pin: `new RevoluteJoint(A, B, point / ppu, true)`. Weld: `new WeldJoint(A, B, body1's origin in units, the same, true)`, `FrequencyHz` 0. Spring: `new DistanceJoint(A, B, A.WorldCenter, B.WorldCenter, true)` with `Length = length / ppu`, `Frequency`, `DampingRatio`. Every joint: `CollideConnected = false` **(planner's call: joined bodies never collide with each other, so a plank can be pinned through a post)**. `World.Add(joint)`.
- **`body2` null means the world for pins and welds; a spring needs two bodies (planner's call: "between their centres" has no centre for the world; a spring to a fixed point is made to a static body).**
- `SetLimits`: Pin only, else `InvalidOperationException("only a pin has limits")`; non-finite: `ArgumentOutOfRangeException`; min > max: `ArgumentException("min must not be above max")`. Sets `LimitEnabled = true` and `SetLimits(min·π/180, max·π/180)`: degrees body1 may turn, clockwise positive, relative to body2, from where the pin was made.
- Exceptions on creation: `body1 == body2`: `ArgumentException("a joint needs two different bodies")`; both static (null counts as static): `InvalidOperationException("a joint needs a body with mass above 0")`; spring length not finite or `<= 0`, frequency or damping not finite or `< 0`: `ArgumentOutOfRangeException`; a removed body: `ArgumentException`.
- `RemoveBody` returns the joints Aether removed with it, each now `IsRemoved` and gone from the other body's `Joints`. `RemoveJoint` calls `World.Remove(joint)` and wakes both bodies.

- [ ] **Step 1: Write the failing tests** (gravity (0, 600) unless stated; bar = box 64 x 8 mass 1, origin (0, 4))

```csharp
[Fact] public void A_bar_pinned_at_its_end_to_the_world_swings_down_clockwise() // pin at the bar's origin (100,100): after 1 s Angle > 45; the pinned end stays within 1 px of (100,100)
[Theory] [InlineData(0f, 30f, -1f, 33f)] [InlineData(-30f, 0f, -1f, 1f)]
public void Pin_limits_hold(float min, float max, float low, float high)  // 10 s: Body1 Angle always in low..high
[Fact] public void Limits_count_from_the_angle_when_pinned()             // bar at Angle 45 when pinned, limits 0..30: Angle stays in 44..77
[Fact] public void A_weld_keeps_distance_and_angle()                     // two overlapping boxes of 32 welded, dropped on a ground: after 5 s centre distance and relative angle unchanged within 0.5 px / 0.5 degrees
[Fact] public void Joined_bodies_do_not_collide()                        // two overlapping boxes pinned at a shared point, no gravity: after 1 s both Velocity lengths below 1 px/s
[Fact] public void A_spring_oscillates_at_its_frequency()                // no gravity; static box and a dynamic one 96 px apart, length 64, 1 Hz, damping 0: velocity minima 60 updates apart within 2
[Fact] public void A_damped_spring_settles_at_its_length()               // damping 1: centre distance 64 within 1 after 5 s
[Fact] public void A_spring_of_frequency_0_is_rigid()                    // dynamic ball hung 64 px below a static box, gravity: distance 64 within 0.5 for 5 s
[Fact] public void Removing_a_body_removes_its_joints()                  // pin of a bar to a dynamic box; RemoveBody(box) returns [pin]; pin.IsRemoved; bar.Joints empty
[Fact] public void Removing_a_joint_lets_the_body_go()                    // pinned bar at rest on its limit; RemoveJoint: it falls more than 50 px in 1 s
[Fact] public void Joint_errors()                                        // same body; two statics; static and null; spring length 0, frequency -1, damping -1; SetLimits on a weld; min 30 max 0: each exception above
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run all of `tests/Bolt.Physics.Tests`; expect pass.**
- [ ] **Step 5: Commit** `feat(physics): 2D pins with limits, welds and springs`

---

### Task 5: `BodyCommands`: run state, handles, bodies and motion

**Files:**
- Create: `src/Bolt.Blitz/Runtime/Commands/BodyCommands.cs`, `tests/Bolt.Blitz.SmokeTests/BodyCommandsTests.cs`, `tests/Bolt.Blitz.Tests/Conformance/BodyNamesTests.cs`
- Modify: `tests/Bolt.Blitz.Tests/Commands/BuiltInSignatureTests.cs` (the 2D block, see "Files shared"), and whatever count test or report fails only because commands were added

**Interfaces:**
- Consumes: Tasks 1-2; `runtime.Graphics` ("This command needs a window"), `BlitzGraphics.DisplayClosing`, `ImageCommands.Image(runtime, handle, frame)` ("Image does not exist", "Image frame out of range"), `runtime.Handles`.
- Produces:

```csharp
[BlitzCommands] public static class BodyCommands
{
    sealed class RunState                       // runtime.State<RunState>(); names no physics type
    {
        internal IDisposable? World;            // the PhysicsWorld2D, made by the first command that needs it
        internal readonly HashSet<int> Issued = new();   // body and joint handles, removed from runtime.Handles by Close
        internal float PickX, PickY;
        internal void Close();                  // World?.Dispose(); remove every Issued handle; World = null; PickX = PickY = 0
    }
    internal static IDisposable? World2DOf(BlitzRuntime runtime);   // for tests
    [BlitzCommand] public static int CreateBody(BlitzRuntime runtime, int image, float mass, int shape = 3)
    [BlitzCommand] public static int CreateBoxBody(BlitzRuntime runtime, float width, float height, float mass)
    [BlitzCommand] public static int CreateCircleBody(BlitzRuntime runtime, float radius, float mass)
    [BlitzCommand] public static int CreateLineBody(BlitzRuntime runtime, float x1, float y1, float x2, float y2)
    [BlitzCommand] public static void FreeBody(BlitzRuntime runtime, int body)
    [BlitzCommand] public static void PositionBody(BlitzRuntime runtime, int body, float x, float y)
    [BlitzCommand] public static void RotateBody(BlitzRuntime runtime, int body, float angle)
    [BlitzCommand] public static float BodyX(BlitzRuntime runtime, int body)            // and BodyY, BodyAngle
    [BlitzCommand] public static void UpdateBodies(BlitzRuntime runtime, float elapsed = 1)
    [BlitzCommand] public static void BodyGravity(BlitzRuntime runtime, float x, float y)
    [BlitzCommand] public static void PushBody(BlitzRuntime runtime, int body, float x, float y, float px = float.NaN, float py = float.NaN)
    [BlitzCommand] public static void ForceBody(BlitzRuntime runtime, int body, float x, float y, float px = float.NaN, float py = float.NaN)
    [BlitzCommand] public static void BodyVelocity(BlitzRuntime runtime, int body, float x, float y)
    [BlitzCommand] public static float BodyVelocityX(BlitzRuntime runtime, int body)    // and BodyVelocityY
    [BlitzCommand] public static void SpinBody(BlitzRuntime runtime, int body, float degrees_per_second)
    [BlitzCommand] public static float BodySpin(BlitzRuntime runtime, int body)
    [BlitzCommand] public static void BodyFriction(BlitzRuntime runtime, int body, float friction)
    [BlitzCommand] public static void BodyBounce(BlitzRuntime runtime, int body, float bounce)
    [BlitzCommand] public static void BodyBullet(BlitzRuntime runtime, int body, int enable)
    [BlitzCommand] public static int BodyAsleep(BlitzRuntime runtime, int body)
    [BlitzCommand] public static void WakeBody(BlitzRuntime runtime, int body)
    [BlitzCommand] public static void PixelsPerUnit(BlitzRuntime runtime, float pixels)
}
internal sealed record BodyLook(BlitzImage Image, int HandleX, int HandleY);   // Body2D.Tag of an image body
internal static class BodyBridge { /* every method [MethodImpl(MethodImplOptions.NoInlining)]; the only code naming Bolt.Physics 2D types */ }
```

- **What a 2D command needs first (planner's call): a window, as images do, and nothing else.** Every command starts with `Open(runtime)`: `runtime.Graphics` (so on a host without a window: "This command needs a window"), then `runtime.State<RunState>()`; the first time, `runtime.Graphics.DisplayClosing += state.Close`. No `Graphics` call is needed (a window host opens a display at the start of the run) and the 3D mode is not needed; the 2D world works the same under `Graphics3D`.
- The world is made (through the bridge, returned as `IDisposable`) by the create commands, `BodyGravity` and `PixelsPerUnit`. `UpdateBodies` with no world does nothing; a body or joint handle with no world is "Body does not exist" / "Body joint does not exist".
- Handles: a new body gets `runtime.Handles.Add(body)`, stored in `Body2D.Handle` and `Issued`. A handle resolves through `runtime.Handles.TryGet<Body2D>` (in the bridge) to a body that is not `IsRemoved`, else "Body does not exist" (no command name: as "Entity does not exist"). `FreeBody` removes the body (`RemoveBody`), its handle and the handles of the joints returned, from `runtime.Handles` and `Issued`; `FreeBody` of a handle that is not a live body is "Body does not exist" (planner's call, as `FreeEntity`).
- **After `Graphics`, `Graphics3D`, `EndGraphics` or the end of the run (all raise `DisplayClosing`, before images are freed) the world is disposed and every body and joint handle is gone: using one is "Body does not exist" / "Body joint does not exist", and the next world starts with no gravity and 32 pixels per unit (planner's call).** Handles are never reused within a run (`HandleTable`).
- `CreateBody`: image through `ImageCommands.Image(runtime, image, 0)`; size `Width x Height`, origin `(HandleX, HandleY)` read once. Shape 3: `CreateBox(w, h, mass, (hx, hy))`. Shape 1 **(planner's call): a circle of radius min(w, h)/2 centred on the image's middle**, `CreateCircle(min(w,h)/2, mass, (w/2 − hx, h/2 − hy))`. `Tag = new BodyLook(img, hx, hy)`. `CreateBoxBody` and `CreateCircleBody` have their origin at the centre; `CreateLineBody` is static, origin at the midpoint.
- `PushBody`/`ForceBody` point: as Part 1's `Point`, for two values: given = up to the last that is not NaN; a NaN for both is no point.
- `BodyBullet`: `enable <> 0`. `BodyAsleep`: 1 or 0. Readers on a static body: velocity 0, spin 0, asleep 0. `WakeBody`, `BodyFriction`, `BodyBounce`, `BodyBullet` are allowed on a static body.
- Check order in every command: window, handle(s), finite numbers, ranges, then what needs the physics (static, bodies exist). Messages, verbatim (`<Cmd>` is the command's name):

| Condition | Message |
|---|---|
| any float argument NaN or infinite (a NaN default not given is not an argument) | `<Cmd>: every number must be finite` |
| one of px, py given | `<Cmd>: give both px and py or none` |
| not a live body | `Body does not exist` |
| mass below 0 (`CreateBody`, `CreateBoxBody`, `CreateCircleBody`) | `<Cmd>: mass must be 0 or more` |
| shape not 1 or 3 | `CreateBody: shape must be 1 (circle) or 3 (box)` |
| width or height 0 or less | `CreateBoxBody: width and height must be more than 0` |
| radius 0 or less | `CreateCircleBody: radius must be more than 0` |
| both ends the same | `CreateLineBody: the two ends must not be the same point` |
| push, force, velocity or spin on a static | `<Cmd>: a static body (mass 0) cannot be moved this way` |
| friction below 0 | `BodyFriction: friction must be 0 or more` |
| bounce outside 0..1 | `BodyBounce: bounce must be between 0 and 1` |
| pixels 0 or less | `PixelsPerUnit: pixels must be more than 0` |
| a body exists | `PixelsPerUnit: it can only be changed while no body exists` |
| no window | `This command needs a window` |

- [ ] **Step 1: Write the failing tests.** `BodyCommandsTests`: same collection, traits and `GraphicsRun` helpers as `PhysicsCommandsTests`; `Header = "Graphics 640,480,0,2\n"`; `Ground = "ground = CreateLineBody(0,400,640,400)\nBodyGravity 0,600\n"`.

```csharp
[Fact] public void Five_crates_come_to_rest()                // Ground; crates of CreateBoxBody(32,32,1) at x 320, y 380-i*34; 300 UpdateBodies: Print Int(BodyY(lowest)) -> "384", Print BodyAsleep(lowest) -> "1"
[Fact] public void Without_BodyGravity_nothing_falls()        // 60 updates: "100.0"
[Theory] [InlineData("")] [InlineData("PixelsPerUnit 64\n")]
public void PushBody_sets_the_velocity_BodyVelocityX_reads(string ppu) // mass 4, PushBody b,8,0 -> "2.0" (forgetting the conversion gives 64 or 128)
[Fact] public void BodyVelocity_round_trips()                // 30,-40 -> "30.0 -40.0"
[Fact] public void ForceBody_pushes_along_its_own_axes()     // mass 2, ForceBody b,0,120, one UpdateBodies: Y about 1, X 0
[Fact] public void SpinBody_turns_BodyAngle_clockwise()       // SpinBody b,90, 15 updates: BodyAngle in 21..22.5, BodySpin about 90
[Fact] public void PositionBody_RotateBody_and_the_readers()  // PositionBody b,123.5,-40 : RotateBody b,190 -> "123.5 -40.0 -170.0" (a static reads the asked place before the next update too)
[Fact] public void A_platform_moved_with_PositionBody_carries_a_crate() // Ground-less: platform = CreateBoxBody(200,8,0), crate on it, BodyFriction 1 on both, gravity 600; PositionBody platform,BodyX(platform)+2,BodyY(platform) before each of 120 UpdateBodies: crate moved at least 216 px and BodyAsleep(platform) prints 0
[Fact] public void BodyFriction_0_slides_and_1_holds()        // static CreateBoxBody(800,20,0) rotated 20 as the slope; Task 2's numbers
[Fact] public void BodyBounce_makes_a_dropped_ball_rebound()  // 0.8: rises again; 0: does not
[Fact] public void BodyBullet_stops_a_fast_ball_at_a_thin_moving_wall() // Task 2's scene: without "through", with BodyBullet b,1 "stopped"
[Fact] public void WakeBody_turns_BodyAsleep_from_1_to_0()
[Fact] public void CreateBody_takes_size_and_origin_from_the_image() // img 40x20, HandleImage img,20,10; no gravity; a wall line at x 300; BodyVelocity 100,0 for 120 updates: box rests at BodyX 280, shape 1 at 290 (circle of radius 10)
[Fact] public void The_image_handle_is_read_once()            // HandleImage img,0,0 after CreateBody: still 280
[Fact] public void FreeImage_leaves_the_body()                // FreeImage img : UpdateBodies : Print BodyX(b) works
[Fact] public void No_Graphics_call_is_needed()               // no header: CreateBoxBody, gravity, 30 updates: fell
[Fact] public void The_2D_and_3D_worlds_never_touch()         // Graphics3D; crate EntityBody + WorldGravity; box body + BodyGravity: 10 UpdateBodies leave EntityY; 10 UpdateWorld leave BodyY
[Fact] public void Graphics_again_starts_a_new_2D_world()     // bodies, BodyGravity, Graphics 640,480,0,2, a new body: not moved after 60 updates; PixelsPerUnit 64 accepted
[Theory] [InlineData("Graphics 640,480,0,2")] [InlineData("Graphics3D 640,480,0,2")] [InlineData("EndGraphics")] [InlineData("")]
public void The_2D_world_is_disposed_with_the_display(string path) // BodyProbe.ProbeKeep2D keeps World2DOf(runtime); after the run ((PhysicsWorld2D)kept).IsDisposed
[Fact] public void UpdateBodies_with_a_huge_step_returns()    // BodyGravity 0,600; UpdateBodies 1000000: fell at most 600*55/3600 + 0.01 px
[Fact] public void Two_runs_print_the_same()                  // the crates program, every BodyX/BodyY printed: identical text twice
[Theory] /* one row per line of the message table, plus: */
[InlineData("b = CreateBoxBody(10,10,1) : Graphics 640,480,0,2 : Print BodyX(b)", "Body does not exist")]
[InlineData("FreeBody 7", "Body does not exist")]
[InlineData("b = CreateBoxBody(10,10,1) : FreeBody b : PositionBody b,1,1", "Body does not exist")]
[InlineData("x# = 0 : b = CreateBoxBody(10,10,1) : PositionBody b,x/x,0", "PositionBody: every number must be finite")]
[InlineData("b = CreateBoxBody(10,10,1) : PushBody b,1,0,5", "PushBody: give both px and py or none")]
[InlineData("b = CreateBody(99,1)", "Image does not exist")]
public void Errors(string program, string message)            // GraphicsRun.Fails(Header + program).BlitzMessage
[Fact] public void A_2D_program_loads_Aether_and_not_Bepu_and_a_plain_one_neither()
{   // LoadedAssembliesRunner, window: "Graphics 320,240,0,2 : i=CreateImage(8,8) : RotateImage i,30 : DrawImage i,10,10 : Graphics 320,240,0,2 : Flip"
    // -> ENDED, none of Bolt.Physics, BepuPhysics, BepuUtilities, Aether.Physics2D; the same plus "b=CreateBoxBody(10,10,1) : UpdateBodies"
    // -> Bolt.Physics and Aether.Physics2D loaded, BepuPhysics not; a Graphics3D + EntityBody + UpdateWorld program -> Aether.Physics2D not loaded
}
// BodyNamesTests (Bolt.Blitz.Tests, plain BlitzRun on TestHost)
[Fact] public void A_user_function_shadows_a_2D_command()      // "Print PushBody(5)\nFunction PushBody(x)\nReturn x * 2\nEnd Function" -> "10\n"
[Fact] public void A_variable_named_like_a_2D_command_behaves_as_one_named_like_a_Blitz_command() // Outcome("cls = 3 : Print cls") == Outcome("bodygravity = 3 : Print bodygravity")
[Fact] public void Without_a_window_a_2D_command_stops_before_loading_anything() // runner: "b = CreateBoxBody(10,10,1)" -> "ERROR This command needs a window", no Bolt.Physics, no Aether.Physics2D
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement** `BodyCommands`, `BodyBridge` and `BodyLook`; add the 25 commands' entries to the 2D block of `BuiltInSignatureTests` (in `Describe`'s form, e.g. `["PushBody"] = "PushBody -> %(% body, # x, # y, # px = NaN, # py = NaN)"`, `["UpdateBodies"] = "UpdateBodies -> %(# elapsed = 1)"`).
- [ ] **Step 4: Run `dotnet test Bolt.sln -c Release`**; update only counts and reports that changed because commands were added.
- [ ] **Step 5: Commit** `feat(blitz): 2D body commands, their handles and lifetime`

---

### Task 6: `DrawBody` and the turned image quad

**Files:**
- Modify: `src/Bolt.Blitz/Runtime/Graphics/BlitzGraphics.Blit.cs`, `src/Bolt.Blitz/Runtime/Commands/BodyCommands.cs`, `BuiltInSignatureTests.cs` (one entry)
- Test: `tests/Bolt.Blitz.SmokeTests/BodyCommandsTests.cs` (region "DrawBody")

**Interfaces:**
- Consumes: `Frame.DrawTexture(Texture, Rect source, Rect destination, float rotationDegrees, Vector2 origin, Color?)` (exists: turns the quad clockwise about `origin`, given from the destination's top-left, and puts that point at `destination.X, Y`), `Frame.Scissor` (target pixels; part of the batch key), `BlitzImage.Prepare`, `Raster.Blit`, `BlitzConvert.ToInt`.
- Produces:

```csharp
// BlitzGraphics (BlitzGraphics.Blit.cs)
/// The frame turned `degrees` clockwise about its point (handleX, handleY), which lands at (x, y) plus the canvas's origin;
/// masked as DrawImage. At exactly 0 degrees it is DrawImage with that handle (CPU clipping and small-draw path included).
internal void DrawImageTurned(BlitzCanvas canvas, BlitzImage image, int frame, int x, int y, int handleX, int handleY, float degrees)
[BlitzCommand] public static void DrawBody(BlitzRuntime runtime, int body, int frame = 0)
```

- **How it rotates (planner's call): nothing is added to `Bolt`'s graphics layer.** `RotateImage` makes a new image on the CPU (`ImageTransform`); `DrawBody` must not. The sprite batch already takes any quad, and `Frame.DrawTexture` already turns one. `DrawImage`'s body becomes a private core taking the handle as arguments (`DrawImage` passes `image.HandleX, HandleY`, unchanged behaviour). At angle 0 `DrawImageTurned` calls that core. Otherwise: `texture = image.Prepare(frame, out tx, out ty)`; `f = DrawInto(canvas)`; `f.Blend = Alpha`; `f.Scissor = canvas.Viewport` as a `Rect`, **or null when the viewport is the whole canvas** (so the usual case shares `DrawImage`'s batch); `f.DrawTexture(texture, new Rect(tx, ty, w, h), new Rect(x + OriginX, y + OriginY, w, h), degrees, new Vector2(handleX, handleY))`; then the scissor is put back as it was; `ImageQuads++`.
- `DrawBody`: `Open`; resolve the body; its `Tag` must be a `BodyLook` ("DrawBody: this body has no image; make it with CreateBody"); `look.Image.IsDisposed` gives "DrawBody: the body's image was freed"; frame outside `0..FrameCount-1` gives "Image frame out of range". The body is drawn on the current buffer at `BlitzConvert.ToInt(BodyX)`, `ToInt(BodyY)` **(planner's call: whole pixels, as `DrawImage img, BodyX(b), BodyY(b)` would land, so angle 0 matches `DrawImage` exactly)**, turned by `BodyAngle`, about the handle read when the body was made.

- [ ] **Step 1: Write the failing tests** (header `Graphics 640,480,0,2`; `quad` = a 40 x 40 image whose quarters are red, green, blue, yellow from top-left, clockwise, `MidHandle`; `ReadPixel` results printed in hex)

```csharp
[Theory] [InlineData(30f)] [InlineData(90f)] [InlineData(-135f)]
public void DrawBody_turns_as_RotateImage_turns(float angle)
{   // TFormFilter 0; b = CreateBody(quad,1) at (150,200), RotateBody b,angle, DrawBody b; copy = CopyImage(quad), RotateImage copy,angle,
    // DrawImage copy,450,200. For the four probe points (±10, ±10) turned by angle clockwise: ReadPixel at (150,200)+p equals
    // ReadPixel at (450,200)+p and is the quarter's colour. (90: the red quarter is at the top right.)
}
[Fact] public void At_angle_0_DrawBody_draws_what_DrawImage_draws()       // body at (100.4, 99.6) -> drawn at (100,100); every pixel of the 40 x 40 area equals DrawImage quad,300,100's
[Fact] public void The_mask_colour_stays_transparent()                    // quad with a black (mask) top-left quarter, background Cls'd to white, angle 45: the turned quarter's centre reads white
[Fact] public void The_viewport_clips_a_turned_body()                    // Viewport 0,0,150,480; body at (150,200), angle 45: (140,200) is the image, (160,200) is the Cls colour (fails without the scissor)
[Fact] public void The_origin_moves_a_turned_body()                      // Origin 50,0; body at (100,200), angle 45: the image is around (150,200)
[Fact] public void DrawBody_into_an_image_buffer()                       // SetBuffer ImageBuffer(target) (a 100 x 100 image), body at (50,50), angle 45, SetBuffer BackBuffer, DrawImage target,300,300: the quad's colours appear around (350,350)
[Fact] public void A_hundred_turned_bodies_cost_what_a_hundred_DrawImages_cost() // host.MostDrawCallsInAPresent for 100 DrawBody (angles k*3.6) of one image equals that of 100 DrawImage of it
[Fact] public void DrawBody_of_a_frame()                                 // an image of 2 frames (frame 1 green): DrawBody b,1 shows green
[Theory]
[InlineData("b = CreateBoxBody(10,10,1) : DrawBody b", "DrawBody: this body has no image; make it with CreateBody")]
[InlineData("i = CreateImage(8,8) : b = CreateBody(i,1) : FreeImage i : DrawBody b", "DrawBody: the body's image was freed")]
[InlineData("i = CreateImage(8,8) : b = CreateBody(i,1) : DrawBody b,1", "Image frame out of range")]
[InlineData("DrawBody 5", "Body does not exist")]
public void DrawBody_errors(string program, string message)
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement.** Add `["DrawBody"] = "DrawBody -> %(% body, % frame = 0)"` to the 2D block.
- [ ] **Step 4: Run the SmokeTests' image and body tests and `tests/Bolt.Blitz.Tests`; expect pass** (every existing `DrawImage` test unchanged).
- [ ] **Step 5: Commit** `feat(blitz): DrawBody, a turned image quad in the sprite batch`

---

### Task 7: Collision, pick and joint commands

**Files:**
- Modify: `src/Bolt.Blitz/Runtime/Commands/BodyCommands.cs`, `BuiltInSignatureTests.cs` (12 entries)
- Test: `tests/Bolt.Blitz.SmokeTests/BodyCommandsTests.cs` (regions "contacts", "pick", "joints")

**Interfaces:**
- Consumes: Tasks 3-5.
- Produces:

```csharp
[BlitzCommand] public static int CountBodyCollisions(BlitzRuntime runtime, int body)
[BlitzCommand] public static int BodyCollisionBody(BlitzRuntime runtime, int body, int index)      // the other body's handle
[BlitzCommand] public static float BodyCollisionX(BlitzRuntime runtime, int body, int index)      // and BodyCollisionY: the contact point, pixels
[BlitzCommand] public static int BodyPick(BlitzRuntime runtime, float x1, float y1, float x2, float y2)  // the body's handle or 0
[BlitzCommand] public static float BodyPickX(BlitzRuntime runtime)                                 // and BodyPickY
[BlitzCommand] public static int CreateBodyPin(BlitzRuntime runtime, int body1, int body2, float x, float y)
[BlitzCommand] public static int CreateBodyWeld(BlitzRuntime runtime, int body1, int body2)
[BlitzCommand] public static int CreateBodySpring(BlitzRuntime runtime, int body1, int body2, float length, float frequency, float damping)
[BlitzCommand] public static void BodyJointLimits(BlitzRuntime runtime, int joint, float min, float max)
[BlitzCommand] public static void FreeBodyJoint(BlitzRuntime runtime, int joint)
```

- `index` from 1; outside `1..CountBodyCollisions`: "Collision index out of range" (the message `CollisionTime` gives). `BodyPick` stores the hit point in `RunState.PickX/PickY` (0, 0 after a miss or with no world, planner's call) and returns `Body2D.Handle`. `body2` = 0 is the world in `CreateBodyPin` and `CreateBodyWeld`; in `CreateBodySpring` it is "Body does not exist". A joint's handle goes into `runtime.Handles`, `BodyJoint2D.Handle` and `Issued`; resolving one that is not a live `BodyJoint2D`: "Body joint does not exist". `FreeBodyJoint` of one: the same message.
- Messages, verbatim:

| Condition | Message |
|---|---|
| `body1` = `body2` | `<Cmd>: a joint needs two different bodies` |
| both static (0 counts as static) | `<Cmd>: a joint needs a body with mass above 0` |
| spring length 0 or less | `CreateBodySpring: length must be more than 0` |
| frequency below 0 | `CreateBodySpring: frequency must be 0 or more` |
| damping below 0 | `CreateBodySpring: damping must be 0 or more` |
| limits on a weld or spring | `BodyJointLimits: only a pin has limits` |
| min above max | `BodyJointLimits: min must not be above max` |
| not a live joint | `Body joint does not exist` |
| index outside 1..count | `Collision index out of range` |

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact] public void A_landed_crate_reports_the_ground()      // Ground; crate dropped from 350; after 20 updates: CountBodyCollisions(crate) 1, BodyCollisionBody(crate,1) = ground,
                                                            // BodyCollisionY within 1 of 400, BodyCollisionX within 16 of BodyX; CountBodyCollisions(ground) 1 naming crate
[Fact] public void A_sleeping_crate_reports_nothing()       // 300 updates: 0
[Fact] public void Freeing_a_body_others_rest_on()          // Review Focus 2: two stacked crates, FreeBody lower at update 20: the upper's records never name it, it lands on the ground (BodyY 384 after 120 more updates), no error
[Fact] public void BodyPick_finds_the_nearest_and_where()   // boxes of 40 at (100,100) and (200,100): BodyPick(0,100,400,100) = first; BodyPickX 80, BodyPickY 100; a miss -> 0 and "0.0 0.0"
[Fact] public void BodyPick_from_inside_a_body_finds_the_next()
[Fact] public void A_pinned_plank_swings_and_keeps_its_limits() // plank 160 x 12 pinned to the world at its left end, BodyJointLimits j,0,30, gravity: after 300 updates BodyAngle in 28..33
[Fact] public void A_weld_carries_one_body_with_another()   // two crates welded, push one: both BodyVelocityX equal within 1
[Fact] public void A_spring_pulls_two_bodies_to_its_length() // static box and crate 96 apart, CreateBodySpring c,s,64,2,1: after 300 updates their distance is 64 within 1
[Fact] public void FreeBody_frees_its_joints()              // pin a to b, FreeBody b: BodyJointLimits j,0,1 -> "Body joint does not exist"
[Fact] public void FreeBodyJoint_lets_the_plank_fall()
[Theory] /* one row per line of the message table, plus "CreateBodySpring b,0,10,1,1" -> "Body does not exist" and "x#=0 : CreateBodyPin b,0,x/x,0" -> "CreateBodyPin: every number must be finite" */
public void Errors(string program, string message)
```

- [ ] **Step 2: Run; expect failures.**
- [ ] **Step 3: Implement**; add the 12 entries to the 2D block.
- [ ] **Step 4: Run `dotnet test Bolt.sln -c Release`; expect all pass.**
- [ ] **Step 5: Commit** `feat(blitz): 2D contacts, pick and joints`

---

### Task 8: Sample, documentation and final check

**Files:**
- Create: `samples/blitz/physics2d.bb`
- Modify: `tests/Bolt.Blitz.SmokeTests/DemoTests.cs` (one test, appended), `docs/blitz-differences.md` (one new section)

**Interfaces:**
- Consumes: the 38 commands only.

- [ ] **Step 1: Write the sample.** `Graphics 640,480,0,2`; images made in the program with `CreateImage` and drawing into their buffers (no files): a crate of 32 x 32, a plank of 200 x 12 and a ball of 24, each `MidHandle`; a ground and two walls with `CreateLineBody`; `BodyGravity 0,600`; a wall of 4 x 3 crates (`CreateBody(crate, 1)`); the plank pinned at its middle to the world on a post (`CreateBodyPin plank,0,...`, `BodyJointLimits j,-25,25`) so it tips as a see-saw; the ball (`BodyBounce ball,0.6`, `BodyBullet ball,1`) thrown at the wall with `PushBody` when space is hit, and by itself after 120 frames; each frame `UpdateBodies`, `Cls`, `DrawBody` for every body with an image, `Line` for the lines, `Text` showing `CountBodyCollisions(ball)` and what `BodyPick` under the mouse finds; Esc to quit. Comments in plain words, no line a Blitz beginner could not read, every comment true of what the program does.
- [ ] **Step 2: Add the smoke test** beside `Physics3d_fires_the_ball_by_itself_and_Esc_ends_it`, the same way: `Physics2d_throws_the_ball_by_itself_and_Esc_ends_it` takes the picture at 110 presents and at 240, then injects Esc: output "", ended by `End`, presents 240..245, status text present, and more than 1500 crate-coloured pixels in the wall's area changed between the two pictures (with no physics none would).
- [ ] **Step 3: Documentation.** In `docs/blitz-differences.md`, a section `### Added commands: physics (2D)` directly before `## Sound`: the 38 names with their meanings from the design's table; the sentence "Real Blitz3D has none of these; a program's own function of the same name replaces the command, as for any Blitz3D command."; and short paragraphs, each true of the code: units (pixels, pixels per second, degrees clockwise, y down; 32 pixels per unit, changed by `PixelsPerUnit` only while no body exists; bodies of about 3 to 320 pixels behave best); top speed `2 x PixelsPerUnit x 60` = 3840 pixels per second, top spin 5400 degrees per second, asking for more is not an error; no gravity until `BodyGravity`; `UpdateBodies` steps 1/60 s per unit of its argument, at most 10 steps per call, none for 0 or less; a window is needed, `Graphics` is not; mass is a plain number and `PushBody` changes the velocity by impulse / mass pixels per second; `CreateBody` reads size and handle once, a circle has radius half the smaller side; a line's origin is its middle; `PositionBody`/`RotateBody` on a body with mass teleport it, keep its velocity and wake what is near; on a static body (or a line) they move it at the next `UpdateBodies` at the speed that gets it there in that update, so a platform moved every frame carries and pushes what touches it (a resting box slips a little before it keeps up, as a real one does) and stops pushing when it stops; a move of more than 2 units (64 pixels at 32 per unit) or 90 degrees per step is a jump that pushes nothing; friction and bounce pair rules, arrivals slower than `PixelsPerUnit` pixels per second do not bounce, bounce 1 may come back very slightly faster; bullets; contacts (one record per other body per update, from any step of it, none for a sleeping pair, the point midway between the surfaces); `BodyPick` (sees statics and lines, skips a body the line starts in, 0 and 0,0 on a miss); joints (0 = the world for pins and welds, springs need two bodies, limits in degrees body1 may turn relative to body2 from where it was pinned, joined bodies do not collide, `FreeBody` frees its joints, swinging things keep costing time); `DrawBody` (whole-pixel position, viewport, origin and mask as `DrawImage`, errors); `Graphics`, `Graphics3D`, `EndGraphics` and the end of the run free every body and joint and their handles; the 2D and 3D worlds never touch.
- [ ] **Step 4: Full check.** `dotnet build Bolt.sln -c Release` (0 warnings, 0 errors); `dotnet test Bolt.sln -c Release` (all pass); `dotnet run -c Release --project spikes/physics-trial -- aether` still runs (the spike is untouched).
- [ ] **Step 5: Commit** `feat(samples): physics2d.bb; docs: the 2D physics commands`

---

## Files shared with the other part

| File | What Part 3 adds (append-only) |
|---|---|
| `src/Bolt.Physics/Bolt.Physics.csproj` | one line `<PackageReference Include="Aether.Physics2D" Version="2.2.0" />` after the BepuPhysics reference |
| `docs/third-party.md` | one table row after BepuUtilities; one section `## Aether.Physics2D and the MS-PL` directly before `## OpenAL Soft and the LGPL` |
| `docs/blitz-differences.md` | one section `### Added commands: physics (2D)` directly before `## Sound`; nothing in the 3D section is changed |
| `tests/Bolt.Blitz.Tests/Commands/BuiltInSignatureTests.cs` | one block of 38 entries in `BoltOwn`, after `["CollisionForce"]`, opened by the comment `// physics (2D): docs/blitz-differences.md "Added commands: physics (2D)"` (Tasks 5-7 fill it) |
| `tests/Bolt.Blitz.SmokeTests/DemoTests.cs` | one test method at the end of the class |
| `samples/blitz/` | the new file `physics2d.bb` |
| `src/Bolt.Blitz/Runtime/World3D/Blitz3DState.cs` | nothing (the 2D world hooks `BlitzGraphics.DisplayClosing` itself) |

Merge note: the merge of the two branches may meet in the `BoltOwn` dictionary and at the end of the 3D section of `blitz-differences.md`; keeping both sides is always right.

## Differences from the design

- The design's architecture names `World3D/` and `World2D/` folders; Part 1 built its 3D files at the root of `src/Bolt.Physics`. Part 3 follows the design for its own files (`World2D/`), in namespace `Bolt.Physics` as Part 1.
- The design's error list has no entry for a body without size, a line of no length, spring arguments, or a bad joint handle; they are added above with their messages. "A handle that is not a body or joint of the right kind" is "Body does not exist" / "Body joint does not exist", in the form Bolt uses for entities and images.
- The design reserves `entity2` = 0 for "the world" in 3D only; Part 3 gives `body2` = 0 the same meaning for pins and welds (not springs).
- Bounce is Aether's restitution (no wrapper code, unlike 3D): measured 0.51 for 0.5 and 1.03 for 1 under gravity (a single hit; the peak height never exceeded the drop over 20 s).
- Moved statics follow the 3D rule: as the design and Part 1 do in 3D, a static body the program moves is swept as a kinematic body for one update, so it carries and pushes (controller's ruling; the plan's first version had made it a plain reposition). The sweep limit is Aether's own (2 units or 90 degrees per step) instead of Part 1's 100000 units per second.
- The design's 3D gravity-following settings have no 2D counterpart: Aether's limits are constants, and the pixels-per-unit factor is what keeps them suitable.

## Not in this plan

Polygon bodies, sensors, filters, motors, per-body gravity, a normal for 2D contacts, debug drawing of shapes, anything of Part 2.

## Questions for the owner

1. **Bounce 1.** Asked for `BodyBounce b, 1`, Aether gives back about 1.03 of the arrival speed on a single hit, although in 20 s of bouncing the ball never rose above where it was dropped (peaks 1.93 and 2.00 of 2.00, measured): pass 1 through as it is and document "about that much, sometimes a hair more" (the plan's choice), or cap it at 0.98 for an asked 1. Capping makes a "keeps bouncing" ball lose half its height in about 20 s (measured 0.98 of 2.0 after 20 s); not capping keeps it bouncing, with a single bounce that may read 3% fast.
2. **A window but no `Graphics`.** The 2D commands work from the first line of a program, as images do, but stop with "This command needs a window" when the program runs without one (the console host); they could instead run without any window, with only `DrawBody` needing one. As planned, a 2D physics program cannot run in Bolt's console mode or in tests without a window, and `Graphics` again always frees its bodies; the other way, bodies would have to outlive the display, and a separate rule would be needed for when they are freed.
3. **Platforms.** A static body moved every frame carries what stands on it, as in 3D, but a box at rest slips until it keeps up (12 pixels for a platform moving 2 pixels per frame, friction 1): keep this real-world behaviour, or add later a way to make a platform hold its riders exactly. Holding them exactly would need a new command or rule; keeping it needs nothing.
