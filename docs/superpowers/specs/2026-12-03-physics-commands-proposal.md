# Physics commands: a proposal

Date: 2026-12-03. Status: **superseded** by `2026-12-03-physics-design.md`
on the same day, after the owner approved both libraries and decided: the
Entity / Body naming split stands; a program's own function named like a
physics command is a compile error; there is no gravity until the program
sets it. Where this text says otherwise (default gravity, open questions 1,
2 and 4) the design is right. It was written as a proposal, not a design
to build from. Nothing here is decided except what is marked **(decided)**;
everything else is **(my call)** and open to correction.

Evidence: the unit-scale trial in `spikes/physics-trial/` (numbers in its
`RESULTS.md`).

## Intent

Physics as an add-on to the Blitz command set: rigid bodies in 3D and in
2D, with commands short enough that a Blitz programmer writes
`EntityBody crate, 10` and is done. A program that uses none of the new
commands behaves exactly as today **(decided)**.

Libraries **(decided, first picks)**: BepuPhysics 2 for 3D,
Aether.Physics2D for 2D, both pure C#.

## What the trial says about units

**3D (Bepu): no scale setting is needed. Gravity is the one number the
programmer must choose.**

- Bepu has no built-in unit. Scenes of 1, 10 and 100 units behave the same
  in proportion when gravity is scaled with them.
- Two numbers the wrapper gives Bepu must follow *gravity*: with
  k = gravity / 9.81, maximum recovery velocity = 2 k and sleep threshold
  = 0.01 k². With them fixed at Bepu's demo values a stack of 100-unit boxes
  under gravity 981 collapses. Scaling them by object size instead is wrong
  (a box falls asleep in mid-air). The wrapper can do this itself from
  `WorldGravity`; the programmer never sees it.
- A programmer who makes everything 100 units big and leaves gravity at
  9.81 gets a stable scene in slow motion (ten times slower). The fix is
  one line, `WorldGravity 0, -981, 0`, and the documentation should give the
  rule: *gravity is about 5 times the height of your player per second
  squared*.
- Strong gravity on small things (gravity more than about 100 times the
  size of a stacked box) needs 4 to 8 substeps, at 2 to 3 times the cost.
  The wrapper can choose the substeps from gravity and the smallest body.
- Fast small bodies did not tunnel through a triangle mesh with Bepu's
  default collision mode, at any scale. Nothing to expose.
- At 100000 units from the origin bodies of 10 units and more are fine;
  1-unit boxes jitter. That is float precision, the same limit rendering has.

**2D (Aether): a pixels-per-unit factor is required, and can be hidden.**

- Aether assumes metres and its limits are compiled-in constants: nothing
  moves faster than 2 units per step (120 pixels per second if a pixel is a
  unit), and the slop and sleep tolerances suit bodies of 0.1 to 10 units.
- In raw pixels a stack of 32-pixel boxes never sleeps and jitters, a stack
  of 128-pixel boxes falls over, and falling things stop accelerating at
  120 pixels per second.
- With 32 pixels per unit everything behaves as in metres and the speed
  limit becomes 3840 pixels per second.
- Proposal: the programmer always works in pixels; the wrapper converts
  with a factor of 32 by default. One narrow command, `PixelsPerUnit`,
  changes it for games with unusually large or small sprites.

## 3D commands: the body is a property of the entity

"Use" is how often a physics program needs the command: **A** almost
always, **C** common, **N** narrow. `#` marks a float, as in Blitz
documentation; a name followed by `( )` returns a value.

| Command | Meaning | Use |
|---|---|---|
| `EntityBody entity, mass# [, shape]` | Gives the entity a body sized from the entity itself. Mass 0 = static. | A |
| `FreeEntityBody entity` | Removes the body; the entity stays. `FreeEntity` removes it too. | N |
| `WorldGravity x#, y#, z#` | Gravity for all bodies. Default 0, -9.81, 0. | A |
| `PushEntity entity, x#, y#, z# [, px#, py#, pz#]` | An impulse, once: a kick, a jump, an explosion. Optional world point where it hits (default: centre). | A |
| `ForceEntity entity, x#, y#, z# [, px#, py#, pz#]` | A force for this update only; call it every frame while it acts (thrust, wind). | C |
| `TwistEntity entity, x#, y#, z#` | A turning impulse about the world axis x, y, z. | N |
| `EntityVelocity entity, x#, y#, z#` | Sets the body's velocity, units per second. | C |
| `EntityVelocityX( entity )`, `...Y`, `...Z` | Reads the velocity. | C |
| `EntitySpin entity, pitch#, yaw#, roll#` | Sets the turning speed, degrees per second. | N |
| `EntityFriction entity, friction#` | 0 = ice, 1 = rubber. Default 0.5. | C |
| `EntityBounce entity, bounce#` | 0 = none, 1 = keeps bouncing. Default 0. See "Bounce" below. | C |
| `EntityAsleep( entity )` | True when the body has come to rest and is not being simulated. | N |
| `WakeEntity entity` | Wakes a sleeping body. | N |
| `CollisionForce#( entity, index )` | How hard collision `index` hit (for sounds and damage). | C |
| `CreateBallJoint( entity1, entity2, x#, y#, z# )` | Joins two bodies at a world point; they turn freely about it. | C |
| `CreateHingeJoint( entity1, entity2, x#, y#, z#, ax#, ay#, az# )` | Joins them at a point, turning only about the axis (doors, wheels). | C |
| `CreateFixedJoint( entity1, entity2 )` | Welds them as they stand now. | N |
| `CreateSpringJoint( entity1, entity2, length#, frequency#, damping# )` | Holds their centres `length` apart, springing `frequency` times a second; damping 0..1. | N |
| `JointLimits joint, min#, max#` | Limits a hinge's angle, in degrees from where it was made. | N |
| `FreeJoint joint` | Removes a joint. Freeing either entity removes it too. | N |
| `PhysicsRate updates_per_second#` | Tells physics how long one `UpdateWorld` is. Default 60. | N |

20 commands and 3 readers. In every joint command `entity2` may be 0: the
joint then holds `entity1` to the world.

### Shapes

`shape` is a number, in Blitz's own numbering where one exists (the
`method` of `Collisions` and the mode of `EntityPickMode`):

| shape | Meaning | Size comes from |
|---|---|---|
| 0 (default) | Chosen for you: see below | |
| 1 | Sphere | the mesh's bounds times the entity's scale; the largest half-extent |
| 2 | Polygons: the entity's own triangles. Static only. | the mesh |
| 3 | Box | the mesh's bounds times the entity's scale |
| 4 | Capsule, upright | the bounds: height from y, radius from x and z |
| 5 | Hull: the tightest convex wrap of the mesh's points | the mesh |

Default shape: a static mesh entity gets 2 (polygons); a terrain gets its
height grid as triangles; a dynamic entity gets 3 (box), or 1 (sphere) if
it was made by `CreateSphere`. An entity with no mesh (a pivot) uses
`EntityRadius` for shape 1 and 4 and `EntityBox` for shape 3.

Runtime errors, each with a plain message: negative mass; shape 2 or a
terrain with mass above 0 ("a polygon body must be static: give it mass 0
or shape 5"); shape 2 or 5 on an entity with no mesh; a shape outside 0..5;
friction below 0; bounce outside 0..1; a joint between an entity and
itself, or naming an entity with no body.

Costs to state in the documentation: polygon bodies are one-sided (solid
from the side the triangles face, as they are drawn); a 512 x 512 terrain
is 524288 triangles and takes about 0.5 s to prepare (0.05 s on many
threads); `ModifyTerrain` afterwards means preparing it again.

### Bounce (from the follow-up trials)

Bepu has no bounce number, and with the settings that keep stacks stable
nothing bounces whatever its contact spring is told. Making the spring
bounce needs 8 or more substeps, lets bodies sink 7 to 30% into the
ground, and still gives less than asked. So `EntityBounce` cannot be a
setting passed to Bepu. It can be done by the wrapper, and the third
trial built it (about 100 lines): Bepu reports each contact before it
solves; after the step, a pair the solver has just stopped gets one
impulse along the contact's normal, shared by mass and inertia, so that
it separates at bounce times the speed it closed at. Results:

- Between two moving bodies with no gravity it is exact: speeds,
  momentum and energy match the textbook in 19 cases, masses 1 : 1 to
  1 : 1000, spheres and boxes, sizes 1 and 100.
- Off-centre hits spin the struck body and add no energy. A ball thrown
  at the ground at an angle keeps its speed along the ground.
- Dropped under gravity it reads slightly low (0.47 for an asked 0.5 from
  2 units, 0.50 from 50 units).
- Stacks and heaps of bouncy bodies still come to rest and sleep; no
  measurable cost; contacts stay as stiff as without bounce.

So `EntityBounce` keeps its simple form and can promise the asked value
between bodies, "very nearly" under gravity. A pair takes the larger of
its two bodies' values (my call, as Box2D does). Arrivals slower than
gravity / 9.81 units per second do not bounce, so that things settle.

### Hulls and joints (from the follow-up trial)

- Shape 5 (hull) behaves like a box or sphere of the same form and heaps
  of hulls settle and sleep. Cost follows the number of points on the
  hull: a 20-point rock steps about 6 times slower than a box, a
  200-point one about 15 times. Building is under 2 ms up to 200 points
  but 2.5 s for a round 20000-point mesh. The wrapper should therefore
  reduce a mesh to a modest number of points (my call: 64) before making
  the hull, so `EntityBody rock, 5, 5` stays safe on any mesh.
- `CreateHingeJoint` with `JointLimits` works as proposed: degrees from
  where the joint was made, held within about 1 degree up to four turns a
  second. A joint with `entity2` = 0 is built on a hidden unmoving body,
  because Bepu joins bodies to bodies only; that worked.

### One force command with a mode, or two commands?

Two: `PushEntity` (impulse) and `ForceEntity` (force). Reasons:

- A mode is a number the reader must look up (`ApplyForce e, 0, 5, 0, 2`).
  Blitz itself splits by meaning rather than by mode: `MoveEntity` and
  `TranslateEntity`, not one command with a flag.
- The two differ in *when* you call them, which is the usual beginner's
  mistake: a push is called once, a force every frame. Two names teach
  that; a mode hides it.
- The other two modes of the PhysX wrapper (ignore mass) are already
  covered: "change velocity" is `EntityVelocity`, "acceleration" is
  gravity.

### What the existing commands do to an entity with a body

- **Reading** (`EntityX`, `EntityPitch`, ...) works as always: after each
  `UpdateWorld` the entity is where its body is. No per-frame code.
- **`PositionEntity`, `RotateEntity`, `MoveEntity`, `TurnEntity`,
  `TranslateEntity`, `PointEntity`** on a *dynamic* body are a teleport:
  the body is put there at the next `UpdateWorld`, keeps its velocity and
  is woken, along with whatever was resting on it. This is defined
  behaviour, not a silent upset.
- The same commands on a *static* body (mass 0) move it, and physics takes
  its velocity from the move, so a platform moved every frame carries and
  pushes what stands on it. Bolt already measures that velocity for every
  entity in `UpdateWorld`.
- **`ScaleEntity`** rebuilds the shape at the new size at the next
  `UpdateWorld` (cheap for box, sphere and capsule; a rebuild for polygons
  and hulls).
- **`HideEntity`** takes the body out of the simulation; `ShowEntity` puts
  it back. **`FreeEntity`** removes it and its joints.
- **`EntityParent`**: a body lives in world space. Children of a body
  entity follow it as children always do.

### How physics steps

`UpdateWorld` does, in order: animation and Blitz's own collisions for
every entity, exactly as today; then one physics step; then it moves each
entity with a dynamic body to its body's place and adds the physics
contacts to the collision lists. A program with no bodies skips the last
two parts entirely.

Time: Blitz's `UpdateWorld [elapsed]` counts in frames (1 = one frame), not
seconds. Physics takes one frame as 1/60 s unless `PhysicsRate` says
otherwise, so `UpdateWorld 0.5` advances physics by 1/120 s.

### Blitz's `Collisions` system and physics

They stay two systems that see each other in one direction:

- An entity with a dynamic body is never a *source* in Blitz's
  `Collisions` (Blitz's stop-and-slide response would fight the physics).
- It can be a *destination*: a classic Blitz character (`EntityType` plus
  `Collisions`) is stopped by a physics crate, but does not push it. To
  push things the character needs a body of its own.

### Collision reports

Physics contacts are read with the existing commands, where that is
honest:

| Existing command | For a physics contact |
|---|---|
| `CountCollisions`, `CollisionEntity`, `EntityCollided` | As documented. `EntityCollided` still matches by `EntityType`. |
| `CollisionX/Y/Z`, `CollisionNX/NY/NZ` | Contact point and normal, world space. |
| `CollisionTime` | 0: physics has no such value. |
| `CollisionSurface`, `CollisionTriangle` | 0: not reported. |

One new reader, `CollisionForce`, because "how hard" is what hit sounds and
damage need and Blitz has nothing for it. A resting contact is reported
every frame, as Blitz reports a sliding one.

### Ray cast

No new command. `LinePick`, `CameraPick` and `EntityPick` already cast rays
against entities, and the body is on the entity. The programmer sets
`EntityPickMode` as today. (Open question 6 asks whether a body should
make its entity pickable by itself.)

### 3D example

```blitz
Graphics3D 800,600
cam = CreateCamera() : PositionEntity cam,0,6,-14
light = CreateLight()
WorldGravity 0,-20,0
ground = CreateCube() : ScaleEntity ground,20,0.5,20
EntityBody ground,0
For i = 1 To 5
  crate = CreateCube() : PositionEntity crate,0,i*2.1,0
  EntityBody crate,10
Next
ball = CreateSphere() : PositionEntity ball,-10,2,0
EntityBody ball,5 : PushEntity ball,150,20,0
While Not KeyHit(1)
  UpdateWorld : RenderWorld : Flip
Wend
```

## 2D commands: bodies with their own handles

Blitz 2D has no objects: `DrawImage image, x, y` draws at coordinates each
frame, and an image's handle point (`MidHandle`) is its origin. So a 2D
body is a handle of its own, and one command draws an image where the body
is. Everything is in pixels and degrees, y down, as on the screen.

| Command | Meaning | Use |
|---|---|---|
| `CreateBody( image, mass# [, shape] )` | A body the size of the image. Shape 3 = box (default), 1 = circle. Mass 0 = static. | A |
| `CreateBoxBody( width#, height#, mass# )` | A box body with no image. | C |
| `CreateCircleBody( radius#, mass# )` | A circle body with no image. | C |
| `CreateLineBody( x1#, y1#, x2#, y2# )` | A static line: floors, walls, slopes. | A |
| `FreeBody body` | Removes the body and its joints. | C |
| `PositionBody body, x#, y#` | Puts the body there (a teleport, as in 3D). | A |
| `RotateBody body, angle#` | Sets its angle, degrees. | C |
| `BodyX( body )`, `BodyY( body )`, `BodyAngle( body )` | Where it is. | A |
| `DrawBody body [, frame]` | Draws the body's image at its place and angle. | A |
| `UpdateBodies [elapsed#]` | Steps 2D physics by one frame. | A |
| `BodyGravity x#, y#` | Gravity, pixels per second squared. Default 0, 314 (down). | C |
| `PushBody body, x#, y# [, px#, py#]` | An impulse, once. | A |
| `ForceBody body, x#, y# [, px#, py#]` | A force for this update only. | C |
| `BodyVelocity body, x#, y#` | Sets the velocity, pixels per second. | C |
| `BodyVelocityX( body )`, `BodyVelocityY( body )` | Reads it. | C |
| `SpinBody body, degrees_per_second#` | Sets the turning speed. | N |
| `BodySpin( body )` | Reads it. | N |
| `BodyFriction body, friction#` | As in 3D. | C |
| `BodyBounce body, bounce#` | As in 3D. | C |
| `BodyBullet body, enable` | For a small fast body: never passes through other moving bodies. | N |
| `BodyAsleep( body )`, `WakeBody body` | As in 3D. | N |
| `CountBodyCollisions( body )` | How many bodies it touched in the last update. | C |
| `BodyCollisionBody( body, index )` | The other body. | C |
| `BodyCollisionX( body, index )`, `BodyCollisionY( body, index )` | The contact point. | N |
| `BodyPick( x1#, y1#, x2#, y2# )` | The first body the line from 1 to 2 meets, or 0. | C |
| `BodyPickX( )`, `BodyPickY( )` | Where the last `BodyPick` hit. | N |
| `CreateBodyPin( body1, body2, x#, y# )` | Pins two bodies at a point; they turn about it. | C |
| `CreateBodyWeld( body1, body2 )` | Welds them as they stand. | N |
| `CreateBodySpring( body1, body2, length#, frequency#, damping# )` | As the 3D spring joint. | N |
| `BodyJointLimits joint, min#, max#` | Limits a pin's angle, degrees. | N |
| `FreeBodyJoint joint` | Removes a joint. | N |
| `PixelsPerUnit pixels#` | Pixels per physics unit. Default 32. Only before the first body is made. | N |

Notes:

- `CreateBody( image, ... )` takes the size from `ImageWidth`,
  `ImageHeight` and the image's handle point, so sizes are not entered
  twice. `DrawBody` on a body made without an image is a runtime error.
- `DrawBody` is the 2D form of "attach once": no reading of position and
  angle, no `RotateImage`. It draws through the same sprite batch as
  `DrawImage`.
- 2D steps with its own command, `UpdateBodies`, because a 2D program has
  no `UpdateWorld`. A program may use both systems; they do not interact.
- The 2D commands do not reuse `ImagesCollide` and its relatives: those ask
  a question about two images at given coordinates and keep no list.
- The speed limit is 60 x 2 x `PixelsPerUnit` = 3840 pixels per second by
  default. Asking for more is not an error; the body simply goes no
  faster. The documentation must say so.
- `BodyBullet` exists because the trial showed a fast ball passing through
  a thin *moving* body without it. Against static bodies nothing tunnels.

### 2D example

```blitz
Graphics 800,600
SetBuffer BackBuffer()
crateImg = LoadImage("crate.bmp") : MidHandle crateImg
ground = CreateLineBody(0,580,800,580)
Dim crate(5)
For i = 1 To 5
  crate(i) = CreateBody(crateImg,10) : PositionBody crate(i),400,560-i*40
Next
While Not KeyHit(1)
  If MouseHit(1) Then PushBody crate(5),2000,-3000
  UpdateBodies
  Cls
  For i = 1 To 5 : DrawBody crate(i) : Next
  Flip
Wend
```

## Name clashes checked

All 61 proposed names (3D and 2D, readers included) were compared, ignoring
case, with:

- the 536 names in `src/Bolt.Blitz/Commands/blitz3d-commands.txt` (the
  Blitz3D command set);
- the 488 commands Bolt registers with `[BlitzCommand]`;
- the 347 distinct commands used by the programs in
  `docs/reports/command-inventory.json`.

No clash. No existing name in any of the three contains `body`, `joint`,
`gravity`, `force`, `push`, `veloc`, `spin`, `frict`, `bounce`, `sleep`,
`wake` or `twist`.

Two near misses avoided on purpose: plain `Gravity` (too likely to be a
variable or function in an existing program; hence `WorldGravity` and
`BodyGravity`), and `Floor` as a variable in the 2D example (it is a Blitz
function).

Not checked: names of *variables and user functions* in third-party
programs. See open question 1.

## Left out of the first set, on purpose

Compound bodies (several shapes on one entity); motors on joints; slider
and cone joints; collision filtering between bodies (who may hit whom);
sensors (bodies that report but do not block); 2D polygon bodies; a
character body that stays upright; reading spin back in 3D; per-body
gravity; debug drawing of shapes. Each is a known need with an obvious
later command; none is needed for crates, balls, doors, ropes and rag-tag
vehicles.

## Open questions for the owner

1. **New names against old programs.** A program written before these
   commands existed may have its own function or variable called
   `PushEntity` or `CreateBody`. Should a program's own name always win over
   an add-on command, so that no existing program can break?
2. **The 3D/2D naming split.** Proposed: 3D commands carry `Entity`, 2D
   commands carry `Body`. The cost is that `EntityBody` (3D) sits next to
   `CreateBody` (2D). The alternative is a `2D` suffix on every 2D command
   (`CreateBody2D`). Which reads better to you?
3. **`PushEntity` / `ForceEntity` / `TwistEntity`.** Are these verbs right,
   or do you prefer `ApplyImpulse`-style names despite their length?
4. **Default gravity in 3D.** 0, -9.81, 0 suits scenes built in metres.
   Blitz scenes are often much larger, where it gives slow motion until the
   programmer sets `WorldGravity`. Keep 9.81 and document the rule, or pick
   a larger default?
5. **One `UpdateWorld` = 1/60 s.** Blitz counts update time in frames.
   Is a fixed 1/60 s per frame, changed with `PhysicsRate`, acceptable? The
   alternative is measuring real time, which makes runs unrepeatable.
6. **Picking.** Should `EntityBody` make the entity pickable with its body
   shape when its pick mode is 0, or leave `EntityPickMode` entirely to the
   programmer as proposed?
7. **Blitz characters and bodies.** As proposed, a classic
   `Collisions`-driven character is stopped by bodies but cannot push them.
   Is that enough for a first version, or is a character body needed from
   the start?
8. **Bounce in 3D.** Tested three ways. Bepu's own contact spring cannot
   give a usable bounce; a bounce written in the wrapper from Bepu's
   contact data is exact between moving bodies and 0.47 for an asked 0.5
   when dropped under gravity. Is it acceptable that bounce is wrapper
   code (about 100 lines to own and test) rather than the library's?
9. **Terrain.** Bepu has no height-map shape, so a terrain body is a
   triangle mesh at the terrain's full grid. Fine for 512 x 512; is a
   larger terrain a real case for you?

## Recommendation on the libraries

**Both stand.**

- **BepuPhysics 2.5.0-beta.33**: restored and ran first time on .NET 10;
  behaved at every scale once two wrapper-supplied numbers follow gravity;
  no tunnelling with default settings; 25 to 35 µs per step for the test
  stack on one thread. Use the prerelease: the stable 2.4.0 is from 2022
  and the beta is where the work is. Weak points to accept: no bounce
  of its own (question 8), no height-map shape (question 9), one-sided meshes.
- **Aether.Physics2D 2.2.0**: correct and fast (about 9 µs per step) once
  pixels are converted; its unit-dependent limits are constants, so the
  conversion factor is not optional. No reason found to try another 2D
  library.

The follow-up trial (bounce, hulls, a hinge with limits) is done and
does not change this. Hulls and the hinge keep their simple commands as
proposed. Bounce is Bepu's one real gap: it has to be written in the
wrapper. The third trial did that and it works, between moving bodies
too; what remains untested is several bodies touching at once and
stepping on more than one thread.
