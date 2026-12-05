# Physics add-on: design

Date: 2026-12-03. Status: **awaiting the owner's approval**. Builds on
`main` at `9ae95bf` (Milestones 1 to 3). Replaces the proposal
`2026-12-03-physics-commands-proposal.md`, which stays as the record of
the reasoning. Evidence for every number: `spikes/physics-trial/RESULTS.md`.
Things marked **(decided)** are the owner's; **(my call)** are mine and
open to correction.

## Intent

Rigid-body physics for Blitz programs, in 3D and in 2D, through commands
short enough that `EntityBody crate, 10` is the whole job. It is an
addition to the Blitz3D command set, not part of it: there is no real
Blitz3D behaviour to match, so "correct" here means "does what this
document says, and what a Blitz programmer would expect".

## Decisions so far

| Decision | Who |
|---|---|
| Libraries: BepuPhysics 2.5.0-beta.33 for 3D, Aether.Physics2D 2.2.0 for 2D, both pure C# | decided |
| 3D commands carry `Entity` (`EntityBody`, `PushEntity`); 2D commands carry `Body` (`CreateBody`, `PushBody`) | decided |
| A program's own function with the name of a physics command replaces the command in that program, exactly as for any Blitz3D command (`Rnd`, say) today. Corrected 2026-12-03: the earlier "compile error" choice rested on my wrong statement of what Blitz3D does | decided |
| No gravity until the program sets it (`WorldGravity`) | decided |
| Plain typed commands, no string constants; angles in degrees; out-of-range arguments are runtime errors with a clear message | decided |
| A program that uses no physics command behaves exactly as today | decided |
| The same "no gravity until set" rule for 2D (`BodyGravity`) | my call |
| 2D works in pixels, converted inside at 32 pixels per unit | my call, from the trial |
| Bounce is wrapper code on Bepu's contact data, as built in the third trial | my call, from the trial |
| Physics steps on one thread | my call |

## Goals

1. The 3D commands below exist and do what their line says: bodies from
   an entity's own size, forces, velocity, friction, bounce, sleeping,
   four joints, collision reports through Blitz's own collision commands.
2. The 2D commands below exist: bodies with their own handles, in pixels,
   drawn with one command.
3. A Blitz programmer never enters a size twice, never converts units,
   never writes per-frame code to make an entity or image follow its body.
4. Every existing test passes unchanged, the 21 `samples/mak` programs run
   as before, and a program without physics commands never loads the
   physics libraries.
5. Each part ships with a small sample program and automated tests with
   fixed expected numbers (physics on one thread is repeatable).

## Non-goals (first version)

Compound bodies; motors, sliders and cone joints; filtering who may hit
whom; sensors; 2D polygon bodies; a character body that stays upright;
per-body gravity; debug drawing of shapes; soft bodies, cloth, fluids,
vehicles; stepping on several threads; interaction between the 2D and the
3D world.

## Commands

`#` marks a float; a name followed by `( )` returns a value. Use: **A**
almost always, **C** common, **N** narrow.

### 3D (20 commands, 3 readers)

| Command | Meaning | Use |
|---|---|---|
| `EntityBody entity, mass# [, shape]` | Gives the entity a body sized from the entity itself. Mass 0 = static. | A |
| `FreeEntityBody entity` | Removes the body; the entity stays. | N |
| `WorldGravity x#, y#, z#` | Gravity for all bodies. None until called. | A |
| `PushEntity entity, x#, y#, z# [, px#, py#, pz#]` | An impulse, once. Optional world point where it hits. | A |
| `ForceEntity entity, x#, y#, z# [, px#, py#, pz#]` | A force for the next update only; call every frame while it acts. | C |
| `TwistEntity entity, x#, y#, z#` | A turning impulse about the world axis x, y, z. | N |
| `EntityVelocity entity, x#, y#, z#` | Sets the velocity, units per second. | C |
| `EntityVelocityX( entity )`, `...Y`, `...Z` | Reads it. | C |
| `EntitySpin entity, pitch#, yaw#, roll#` | Sets the turning speed, degrees per second. | N |
| `EntityFriction entity, friction#` | 0 = ice, 1 = rubber. Default 0.5. | C |
| `EntityBounce entity, bounce#` | 0 = none, 1 = keeps bouncing. Default 0. | C |
| `EntityAsleep( entity )` | True when the body is at rest and not being simulated. | N |
| `WakeEntity entity` | Wakes it. | N |
| `CollisionForce#( entity, index )` | How hard collision `index` hit. | C |
| `CreateBallJoint( entity1, entity2, x#, y#, z# )` | Joins two bodies at a world point. | C |
| `CreateHingeJoint( entity1, entity2, x#, y#, z#, ax#, ay#, az# )` | Joins them at a point, turning only about the axis. | C |
| `CreateFixedJoint( entity1, entity2 )` | Welds them as they stand. | N |
| `CreateSpringJoint( entity1, entity2, length#, frequency#, damping# )` | Holds their centres `length` apart on a spring. | N |
| `JointLimits joint, min#, max#` | Limits a hinge, degrees from where it was made. | N |
| `FreeJoint joint` | Removes a joint. | N |
| `PhysicsRate updates_per_second#` | How long one `UpdateWorld` is. Default 60. | N |

`shape`: 0 chosen for you; 1 sphere; 2 polygons (the entity's triangles,
static only); 3 box; 4 capsule, upright; 5 hull. 1, 2 and 3 are Blitz's own
numbers for `Collisions` methods and `EntityPickMode`. Chosen for you
means: static mesh entity = polygons; terrain = its height grid as
triangles; dynamic = box, or sphere if made by `CreateSphere`. Sizes come
from the mesh's bounds times the entity's scale; an entity with no mesh
uses `EntityRadius` (shapes 1, 4) or `EntityBox` (shape 3). `entity2` = 0
in a joint means "the world".

### 2D (38 commands and readers)

| Command | Meaning | Use |
|---|---|---|
| `CreateBody( image, mass# [, shape] )` | A body the size of the image. Shape 3 = box (default), 1 = circle. Mass 0 = static. | A |
| `CreateBoxBody( width#, height#, mass# )` | A box body with no image. | C |
| `CreateCircleBody( radius#, mass# )` | A circle body with no image. | C |
| `CreateLineBody( x1#, y1#, x2#, y2# )` | A static line: floors, walls, slopes. | A |
| `FreeBody body` | Removes the body and its joints. | C |
| `PositionBody body, x#, y#` | Puts it there (a teleport). | A |
| `RotateBody body, angle#` | Sets its angle, degrees. | C |
| `BodyX( body )`, `BodyY( body )`, `BodyAngle( body )` | Where it is. | A |
| `DrawBody body [, frame]` | Draws the body's image at its place and angle. | A |
| `UpdateBodies [elapsed#]` | Steps 2D physics by one frame. | A |
| `BodyGravity x#, y#` | Gravity, pixels per second squared. None until called. | A |
| `PushBody body, x#, y# [, px#, py#]` | An impulse, once. | A |
| `ForceBody body, x#, y# [, px#, py#]` | A force for the next update only. | C |
| `BodyVelocity body, x#, y#` | Sets the velocity, pixels per second. | C |
| `BodyVelocityX( body )`, `BodyVelocityY( body )` | Reads it. | C |
| `SpinBody body, degrees_per_second#` | Sets the turning speed. | N |
| `BodySpin( body )` | Reads it. | N |
| `BodyFriction body, friction#`, `BodyBounce body, bounce#` | As in 3D. | C |
| `BodyBullet body, enable` | A small fast body that must not pass through moving bodies. | N |
| `BodyAsleep( body )`, `WakeBody body` | As in 3D. | N |
| `CountBodyCollisions( body )` | How many bodies it touched in the last update. | C |
| `BodyCollisionBody( body, index )` | The other body. | C |
| `BodyCollisionX( body, index )`, `BodyCollisionY( body, index )` | The contact point. | N |
| `BodyPick( x1#, y1#, x2#, y2# )` | The first body the line meets, or 0. | C |
| `BodyPickX( )`, `BodyPickY( )` | Where the last `BodyPick` hit. | N |
| `CreateBodyPin( body1, body2, x#, y# )` | Pins two bodies at a point. | C |
| `CreateBodyWeld( body1, body2 )` | Welds them as they stand. | N |
| `CreateBodySpring( body1, body2, length#, frequency#, damping# )` | A spring between their centres. | N |
| `BodyJointLimits joint, min#, max#` | Limits a pin, degrees. | N |
| `FreeBodyJoint joint` | Removes a joint. | N |
| `PixelsPerUnit pixels#` | Pixels per physics unit. Default 32. Only before the first body. | N |

## Behaviour

### Names

The physics commands are commands like any other. A program's `Function`
with one of their names replaces the command in that program, as real
Blitz3D allows for its own commands and Bolt already does (a conformance
test pins it for `Rnd`) **(decided)**. So no existing program can break.
A variable with such a name is treated exactly as Bolt treats one with
the name of a Blitz3D command today; the plan pins that with a test.

### 3D: stepping

`UpdateWorld [elapsed]` does, in order:

1. everything it does today (animation, Blitz collisions, velocities);
2. if any body exists: sends to physics what the program changed since
   the last update (teleports, moved statics, rescaled shapes, forces);
3. steps physics by `elapsed / PhysicsRate` seconds, in equal steps of at
   most 1/60 s and at most 10 steps per call (a huge `elapsed` cannot hang
   the program; nothing happens for 0 or less);
4. moves each entity with a dynamic body to its body's place;
5. adds the physics contacts to the entities' collision lists.

With no bodies, steps 2 to 5 do not run and the physics library is not
loaded.

### 3D: gravity and the settings that follow it

There is no gravity until `WorldGravity` **(decided)**. Bodies made before
that float; that is the visible reminder to set it. The documentation gives
the rule of thumb: about 5 times the height of your player.

From the trial, three internal settings follow gravity and are never shown
to the programmer. With g the length of the gravity vector and
k = max(g, 9.81) / 9.81:

- maximum recovery velocity = 2 k;
- sleep threshold = 0.01 k²;
- no bounce for closing speeds under k units per second;
- substeps: 1 normally; 4 with a 120 Hz contact spring when g is 50 times
  the smallest dynamic body's size or more; 8 with 240 Hz when 500 times
  or more (the trial needed 4 at a ratio of 98 and 8 at 981);
- bodies lose 3% of their speed and spin per second, as in the trials.

`WorldGravity` may be called at any time; the settings are recalculated.

### 3D: what existing commands do to an entity with a body

- Reading (`EntityX`, `EntityPitch`, ...) is unchanged: after `UpdateWorld`
  the entity is where its body is.
- `PositionEntity`, `RotateEntity`, `MoveEntity`, `TurnEntity`,
  `TranslateEntity`, `PointEntity` on a dynamic body are a teleport: the
  body is put there at the next `UpdateWorld`, keeps its velocity and is
  woken together with what touches it.
- The same on a static body moves it, and physics takes its velocity from
  the move, so a platform moved every frame carries and pushes what
  stands on it.
- `ScaleEntity` rebuilds the shape at the next `UpdateWorld`.
- `HideEntity` takes the body out of the simulation, `ShowEntity` puts it
  back, `FreeEntity` removes it and its joints.
- `EntityParent`: a body lives in world space; its children follow as
  children always do. Giving a body to a child of an entity that has a
  dynamic body is a runtime error ("EntityBody: a parent of this entity
  already has a body") **(my call)**: two bodies cannot both own one
  transform.
- `CopyEntity` does not copy the body **(my call)**: bodies are made on
  purpose.

### 3D: Blitz collisions and physics

Two systems, visible to each other one way. An entity with a dynamic body
is never a source in Blitz's `Collisions`; it can be a destination. So a
classic Blitz character is stopped by a physics crate but does not push
it. To push things, the character gets a body.

### 3D: collision reports

Physics contacts appear in the entity's collision list after
`UpdateWorld`: `CountCollisions`, `CollisionEntity`, `EntityCollided`,
`CollisionX/Y/Z`, `CollisionNX/NY/NZ` work as documented.
`CollisionTime`, `CollisionSurface` and `CollisionTriangle` return 0 for
a physics contact. `CollisionForce` is the size of the push the contact
gave in that update (0 for a Blitz collision). One record per touching
pair per update, on both entities; a resting contact is reported every
update, as Blitz reports a sliding one. A sleeping body reports nothing.

### 3D: ray casts

No new command. `LinePick`, `CameraPick` and `EntityPick` work on entities
as today, with `EntityPickMode` set by the programmer.

### 3D: bounce

As built and measured in the third trial: Bepu reports each closing pair
before it solves; after the step, a pair the solver has stopped gets one
impulse along the contact normal, shared by mass and inertia, so that it
separates at bounce times its closing speed. A pair uses the larger of its
two bodies' bounce values. Exact between moving bodies; 0.47 for an asked
0.5 when dropped 2 units under gravity.

### 3D: shapes

- Hull (shape 5): the mesh's points are reduced to at most 64 before the
  hull is built **(my call)**; the trial showed step cost growing with
  hull points and a 2.5 s build for a round 20000-point mesh.
- Polygons (shape 2) and terrain are one-sided, wound to match how the
  entity is drawn. A 512 x 512 terrain is 524288 triangles and takes about
  0.5 s to prepare on one thread; preparing may use several threads even
  though stepping does not. `ModifyTerrain` after `EntityBody` marks the
  shape to be prepared again at the next `UpdateWorld`.
- A joint to the world (`entity2` = 0) is built on one hidden unmoving
  body, because Bepu joins bodies to bodies only.

### 2D

- Everything the programmer sees is in pixels, degrees and screen
  directions (y down, angles as `RotateImage` turns). Inside, positions
  and sizes are divided by `PixelsPerUnit`; the trial showed Aether's
  limits are compiled in and suit bodies of 0.1 to 10 units.
- Top speed is 2 x `PixelsPerUnit` x steps per second = 3840 pixels per
  second by default. Asking for more is not an error; the body goes no
  faster. Documented.
- `CreateBody( image, ... )` takes its size from the image and its origin
  from the image's handle point (`MidHandle`, `HandleImage`), read once
  when the body is made.
- `DrawBody` draws the body's image, turned to the body's angle, through
  the same sprite batch as `DrawImage`, honouring the mask colour. It is
  an error on a body made without an image. `FreeImage` on an image a body
  still uses leaves the body in place; `DrawBody` on it is then a runtime
  error.
- `UpdateBodies [elapsed]` steps by `elapsed / 60` seconds in steps of at
  most 1/60 s. It is separate from `UpdateWorld`; the two worlds never
  touch.
- `Graphics`, `Graphics3D`, `EndGraphics` and the end of the run free all
  bodies and joints, as they free images and entities.

### Runtime errors

Each stops the program with a message that names the command, in the form
Blitz programmers already see ("EntityBody: mass must be 0 or more"):

- a handle that is not an entity / body / joint of the right kind;
- a command naming an entity that has no body ("PushEntity: this entity
  has no body; call EntityBody first");
- negative mass; shape outside its range; polygons or terrain with mass
  above 0 ("give it mass 0 or shape 5"); polygons or hull on an entity
  with no mesh;
- friction below 0; bounce outside 0..1; `PhysicsRate` or `PixelsPerUnit`
  0 or less; `PixelsPerUnit` after a body exists;
- `JointLimits` with min above max, or on a joint that is not a hinge or
  pin; a joint between a body and itself; a joint between two static
  bodies;
- any argument that is not a finite number;
- a collision index outside 1..count (the message Blitz uses today).

`EntityBody` on an entity that already has a body replaces it (my call;
it is how a program changes mass or shape).

## Architecture

```
Bolt.Blitz ──> Bolt.Physics ──> Bolt (Scene)
    │               ├──> BepuPhysics, BepuUtilities
    │               └──> Aether.Physics2D
    └──> Bolt, Bolt.Audio (as today)
```

- **`src/Bolt.Physics`** (new assembly). Holds everything that touches the
  two libraries, so `Bolt` itself gains no dependency.
  - `World3D/PhysicsWorld`: owns the Bepu simulation and the map between
    entities and bodies; applies the gravity-following settings; steps.
  - `World3D/ShapeBuilder`: entity to shape, by the rules above (bounds,
    hull reduction, polygon and terrain meshes with the right winding).
  - `World3D/BodySync`: sends teleports, moved statics, rescales and
    forces before the step; reads poses back after it.
  - `World3D/Bounce`: the third trial's `BounceWorld`, rewritten for
    product use (one notes list per worker so that threads can be added
    later).
  - `World3D/Contacts`: turns Bepu's contacts into collision records and
    forces.
  - `World3D/Joints`: the four joints, limits in degrees, the hidden
    world body.
  - `World2D/PhysicsWorld2D`: owns the Aether world, the pixel
    conversion, bodies, joints, contacts and the pick.
- **`src/Bolt` (Scene)**: small seams, nothing else (the plan found they
  can be smaller than first thought).
  - `World` raises an `Updated` event at the end of `Update`; physics
    steps there. `World.EntityFreeing` exists already.
  - Physics sees what the program did by comparing each entity's world
    matrix with the one it last wrote, so `Entity` needs no hooks.
  - An entity can be marked as driven by physics, which keeps it from
    being a source in Blitz collisions; the collision record gains a
    force, 0 by default; a model made by `CreateSphere` is marked so.
- **`src/Bolt.Blitz`**: two command classes,
  `Runtime/Commands/PhysicsCommands.cs` (3D) and `BodyCommands.cs` (2D),
  marked `[BlitzCommands]` like the others. They only check arguments,
  convert degrees and handles, and call `Bolt.Physics`. Bodies and joints
  of the 2D world and 3D joints are handles in the run's `HandleTable`.
  The physics worlds are created on the first physics command of a run,
  never before.
- **Compiler**: unchanged. Commands stay `[BlitzCommand]` methods called
  through expression trees; every registered command is already merged
  into the compiler's table, so no list file changes.

One thread, fixed steps and no use of real time make every run of a
program repeat exactly on one machine, which is what the tests rely on.

## Testing

- **`tests/Bolt.Physics.Tests`** (new): the trials turned into tests with
  fixed expectations. A stack of 10 stands and sleeps at sizes 1 and 100;
  the settings follow gravity; a fast sphere does not pass through a
  mesh; head-on bounces match the textbook; a hinge keeps its limits
  within 2 degrees at 1440 degrees per second; a hull stack matches a box
  stack; 2D stacks sleep at 32 pixels per unit; the 2D speed cap is what
  the documentation says; teleports, moved statics, hide, show and free.
- **`tests/Bolt.Blitz.Tests`**: every command through a Blitz program:
  it exists, its defaults, each runtime error and its message, that a
  program function named like a physics command replaces it, and
  that a program without physics commands does not load `Bolt.Physics`.
- **No oracle**: real Blitz3D has no physics, so nothing is compared with
  it. `docs/blitz-differences.md` gets a section listing the added
  commands as additions.
- **Unchanged**: all existing tests and the corpus reports. The 61 names
  were checked against Blitz3D's 536 commands, Bolt's 488 and the 347
  names the corpus programs use: no clash.
- **Samples**: `samples/blitz/physics3d.bb` (crates, a ball, a hinged
  door) and `physics2d.bb` (crates and a pinned plank), run headless in
  the smoke tests. Tests make no sound and do not move the real mouse.

## Third-party

`docs/third-party.md` gains three rows: BepuPhysics and BepuUtilities
2.5.0-beta.33 (Apache-2.0) and Aether.Physics2D 2.2.0 (MS-PL), all used by
`Bolt.Physics`. Two notes go with them: the Bepu version is a prerelease
and is pinned exactly; MS-PL allows binary use freely and asks that the
library's own source, if redistributed, stays under MS-PL (Bolt does not
redistribute it).

## Build order

Three parts, each ending with tests green, 0 warnings, and its sample:

1. **3D core**: the assembly and seams, `EntityBody` (box, sphere,
   capsule), `FreeEntityBody`, `WorldGravity`, `PhysicsRate`, stepping in
   `UpdateWorld`, push, force, twist, velocity, spin, friction, bounce,
   sleep and wake, teleports and moved statics, collision reports with
   `CollisionForce`.
2. **3D shapes and joints**: hull, polygons, terrain; the four joints,
   limits, `FreeJoint`.
3. **2D**: everything in the 2D table.

Part 1 is the proof that the seams are right; parts 2 and 3 do not
depend on each other.

## Risks

- **A prerelease library.** Bepu 2.5.0 is a beta. It is pinned; all use of
  it is inside `Bolt.Physics`; the trials are kept as a quick check for a
  future version.
- **Bounce is our code.** About 100 lines to own. Untested so far: several
  bodies touching at once. Part 1 adds that test.
- **Jointed things never sleep while they swing**, so they keep costing
  step time. Accepted; documented.
- **Float precision far from the origin**: bodies of 1 unit jitter at
  100000 units. The same limit rendering has. Documented.
- **Names.** A program that defines its own `PushEntity` keeps working
  and simply cannot reach the physics command of that name.

## Still open (none blocks the build; my call applies unless corrected)

1. One `UpdateWorld` is 1/60 s of physics, changed with `PhysicsRate`
   (my call), rather than measured real time.
2. A body does not make its entity pickable; `EntityPickMode` stays the
   programmer's (my call).
3. A classic `Collisions` character cannot push bodies in the first
   version (my call); a character body is a later addition.
4. A terrain body is the full grid as triangles (my call); larger than
   512 x 512 is not planned for.
5. 2D has no gravity until `BodyGravity`, to match the 3D decision
   (my call).
