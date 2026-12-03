# Physics trial: which unit scale do the two libraries expect?

Throwaway trial for the physics command proposal (`docs/superpowers/specs/2026-12-03-physics-commands-proposal.md`).
Run it with `dotnet run -c Release` in this folder (`bepu` or `aether` as an argument runs one half). It opens no
window, makes no sound and takes about a minute. Everything below the line "Raw output" is what it printed on
2026-12-03.

Libraries: **BepuPhysics 2.5.0-beta.33** (the newest prerelease restored and worked first time; no fall-back to 2.4.0
was needed) and **Aether.Physics2D 2.2.0**. All steps are 1/60 s on one thread. Bodies have 3% per second damping,
as in Bepu's own demos.

## What was found

### Bepu (3D)

1. **Bepu itself has no built-in unit.** The same scene at 1, 10 and 100 units with gravity scaled to match gives
   the same result in proportion (penetration 0.5% of the box side, asleep after 1.3 s, sphere travels 6.6 diameters).
2. **Two numbers that the wrapper supplies must follow gravity, not object size:**
   - *Maximum recovery velocity* (how fast two overlapping bodies are pushed apart; Bepu's demos use 2). With boxes
     of 100 and gravity 981 the stack of 10 collapses at 2 and stands at 200 or with no limit. Substeps do not help.
   - *Sleep threshold* (0.01, a speed squared). Left at 0.01 under gravity 981 the stack stands but never sleeps;
     at 100 it sleeps after 1.3 s. Scaling it by object size instead is wrong: a box of 100 dropped under gravity 9.81
     with threshold 100 **falls asleep in mid-air** after 0.5 s, 498 units above the ground.
   Rule that worked in every case: with k = gravity / 9.81, recovery velocity = 2 k and sleep threshold = 0.01 k².
3. **Gravity left at 9.81 with large objects is stable but slow.** Boxes of 100 under 9.81 stack, sleep (after
   2.9 s) and barely penetrate; nothing has to be changed. But a fall of ten box heights takes 14 s instead of 1.4 s,
   so the programmer sees slow motion and must raise gravity. That is a matter of look, not of the library.
4. **Strong gravity on small objects needs substeps.** When gravity divided by the box side is about 100 or more
   (box 1 under 98.1, box 10 under 981) the stack of 10 collapses with one substep whatever the two numbers are. It
   stands with 4 substeps and a contact spring of 120 Hz (box 1 under 981 needs 8 substeps and 240 Hz). Cost: about
   2 to 3 times the step time.
5. **Triangle-mesh terrain works at every scale.** The rolling sphere never fell through; penetration stayed under
   0.33% of its diameter. It never slept in 20 s only because it was still rolling in a valley.
6. **Tunnelling:** a sphere of radius 0.1 moving 50 radii per step goes through the terrain only when its collidable
   is made "discrete" with a small margin. With Bepu's default ("passive", unlimited speculative margin) and with
   "continuous" it never tunnelled, at any scale. The speculative margin did not have to be changed.
7. **Meshes are one-sided:** the same shot from underneath passes through. The triangle winding decides which side
   is solid, so a wrapper must wind the triangles to match what the entity shows.
8. **Mesh build time:** 64x64 cells (8192 triangles) about 10 ms; 512x512 (524288 triangles) about 470 ms on one
   thread, about 55 ms with Bepu's thread dispatcher on this 24-thread machine.
9. **Far from the origin:** at x, z = 100000 the stack behaves as at the origin at all three sizes. At
   x, y, z = 100000 boxes of 1 unit still stand but jitter (17% of a side per second) and never sleep, because a
   float there has steps of 0.008; boxes of 10 and 100 are fine.
10. **Speed:** 25 to 35 µs per step for the stack of 10 boxes, 12 to 15 µs for the sphere on the terrain, one thread.

### Aether (2D)

1. **Aether expects metres and the limits are compiled in.** `Settings` has 7 values that can be changed at run
   time (iteration counts, `AllowSleep`, `ContinuousPhysics`, `MaxPolygonVertices`, `UseConvexHullPolygons`).
   Everything that depends on the unit is `const`: `MaxTranslation` 2 units per step, `LinearSlop` 0.005,
   `PolygonRadius` 0.01, `LinearSleepTolerance` 0.01, `VelocityThreshold` 1, `MaxLinearCorrection` 0.2,
   `TimeToSleep` 0.5 (table below).
2. **Nothing can move faster than 120 units per second** at 60 steps per second (2 units per step). In pixels that
   is 120 pixels per second: a ball falling for 3 s under 313.9 px/s² reaches 120 instead of 942 (13%); a ball asked
   to move at 9600 px/s moves at 120.
3. **Working in pixels directly does not behave.** Boxes of 32 with gravity 313.9: the stack stays up but never
   sleeps and jitters at 14 px/s. Boxes of 128 with gravity 1255.7: the stack falls over (it drifts 41 px sideways).
   With gravity left at 9.81 the stacks are stable but everything is in slow motion.
4. **With 32 pixels per unit everything behaves as in metres:** stacks sleep in 0.6 to 3.9 s with no measurable
   penetration or jitter, and the speed limit becomes 3840 pixels per second. So a pixels-per-unit factor is needed,
   and because the limits are constants it cannot be replaced by changing settings.
5. **Tunnelling:** against a static wall the fast ball never tunnelled, bullet flag on or off. Against a thin
   *dynamic* wall it tunnels unless the ball is a bullet (`IsBullet`). (In the raw-pixel rows it does not tunnel
   only because the speed limit slowed it to 120.)
6. **Chain-shape hill:** the ball never fell through; penetration about 1% of its diameter in every case.
7. **Speed:** about 9 µs per step for the stack of 10, about 1.3 µs for the ball on the hill.

### Follow-up trial (Bepu): bounce, hulls, hinge with limits

Run with `dotnet run -c Release -- followup`; raw tables at the end of this file.

**Bounce**

1. **With the settings that make stacks stable, nothing bounces at all.** Bepu has no bounce number; the only handle
   is the contact spring's damping ratio. At 30 Hz and 1 substep a sphere dropped 2 units keeps 0% of its speed at
   every damping ratio from 1 down to 0, with recovery velocity limited or not. The solver stops an arriving body
   before it sinks in, so the spring has nothing to push back.
2. **The spring can be made to bounce, but only softly and never by the amount asked.** It needs substeps and a
   slower spring. Asked 0.9: 10 Hz with 8 substeps gives 0.71, 30 Hz with 16 substeps gives 0.64, 30 Hz with
   4 substeps gives 0.27. Asked 0.5 at 10 Hz and 8 substeps gives 0.34 to 0.46 depending on the drop, and the ball
   sinks 7% of its diameter into the ground from a 2 unit drop, 31% from a 50 unit drop.
3. **A bounce done by the wrapper works better and costs nothing.** A crude version (after the step, a body that was
   falling fast and has just been stopped gets back the asked fraction of its speed) gave 0.18, 0.39, 0.60, 0.72 on
   the first bounce for asked 0.25, 0.5, 0.75, 0.9, and 0.43 to 0.53 on the second bounce for asked 0.5, with the
   contact as stiff as without bounce (0.5% penetration) and bodies still coming to rest. It reads low because the
   crude version takes the speed one step before the hit; a real one would use the contact's normal and the speed at
   the hit. Small drops lose more (asked 0.5 gave 0.30 from a drop of half a diameter).
4. Bouncy spring settings do not disturb a resting stack: it stays up and sleeps after 1.5 s at every ratio.

**Hulls**

1. **A hull behaves like the primitive it replaces.** The stack of 10 with each box made as a hull of its 8 corners
   gives the same penetration and sleep time as real boxes at sizes 1 and 100, at up to twice the step time.
2. **Heaps of irregular hulls settle and sleep.** 60 rocks (hulls of 20 points) and 60 balls made as hulls of 200
   points, dropped between four walls: none escaped or sank, all asleep after 4 to 7 s, at both sizes.
3. **Cost grows with the number of points on the hull.** Step time for the heap, against boxes: about 6 times for
   20-point rocks, about 15 times for 200-point balls. (The µs/step column averages over the whole 20 s, most of it
   asleep; compare rows.)
4. **Build time is small for sensible meshes and large for round, dense ones.** 8 to 200 points: under 1.5 ms.
   2000 points all on a sphere: 83 ms. 20000 points on a sphere: 2.5 s, and the hull keeps 18000 of them, which
   would then be slow in every step. Points inside the hull are dropped cheaply (20000 in a ball: 58 ms, 632 kept).
   A wrapper should reduce a dense mesh before making a hull of it, or refuse.

**Hinge with limits**

1. **It works, and the limit angle is what a Blitz programmer expects**: `Hinge` plus `TwistLimit`, angles measured
   about the hinge axis from where the joint was made, positive the same way round as asked. Bepu takes radians.
2. **The limits hold within about 1 degree up to 1440 degrees per second** (four turns a second), with the hinge
   point coming apart by at most 1.3% of the bar's length. At 7200 degrees per second it overshoots by 4 to 6 degrees
   and the hinge point comes apart by 6 to 11% for a moment. Substeps did not reduce the overshoot.
3. A bar made outside its limits (limits 20..60, made at 0) is pushed inside (swinging once as far as 61),
   and rests on the limit, asleep after 1.6 s.
4. Mass (1 or 1000) and scale (1, or 100 with gravity 981) make no difference in proportion. With 100-unit bars and
   gravity left at 9.81 it is as correct, only slow.
5. **Bepu joins bodies to bodies only.** A joint "to the world" needs an unmoving kinematic body with no shape as
   the other end; that worked here.
6. Cost: about 5 µs per step for the hinged bar, about 9 µs with the limit added.
7. The swinging bar never slept in 20 s: with 3% damping per second a pendulum swings for minutes. That is physics,
   not a fault, but it means jointed things keep costing step time.

### Third trial (Bepu): bounce from real contact data, between moving bodies

Run with `dotnet run -c Release -- bounce`; the code is `BepuBounce.cs`, raw tables at the end of this file.

How it works (about 100 lines of wrapper code, class `BounceWorld`): Bepu calls the wrapper for every pair of
bodies with contacts, before it solves. For a pair with a bounce that is closing, the wrapper notes the contact's
normal, the contact point (as an offset from each body) and the closing speed there, keeping the highest speed seen
while the pair closes. After the step, a pair that was about to touch and that the solver has stopped gets one
impulse along the normal at the contact point, shared between the two bodies by mass and inertia, sized so that they
separate at bounce x that closing speed. The bounce of a pair is the larger of the two bodies' values. Contacts
stay as stiff as without bounce; no substeps, no change to the contact spring.

1. **Between two moving bodies it is exact.** 19 head-on cases with no gravity (equal and unequal masses up to
   1 : 1000, one body at rest, both moving the same way, closing speeds from 2 to 1000, spheres, boxes, sphere against
   box, size 1 and 100, bounce 0.25 to 1): the speeds afterwards equal the textbook values to two decimals, the
   measured bounce equals the asked one, momentum kept is 100.0%, energy kept equals the expected fraction.
   Boxes meeting face to face pick up at most 2 degrees per second of spin.
   (The table has two more rows: bounce 0, where Bepu itself leaves the pair parting at 3% of the closing speed, and
   the slow pair of point 5.)
2. **Off-centre hits turn the struck body and add no energy.** A sphere striking a free box above its middle:
   separating speed at the struck point is 0.51, 0.91 and 1.01 of the closing speed for asked 0.5, 0.9 and 1; the
   box spins; total energy afterwards is at most 100.6% of the start (at bounce 1; less than 100% otherwise).
3. **A throw at an angle keeps its speed along the ground.** A sphere at 45 degrees onto static ground: speed up
   afterwards is exactly bounce x speed down; with no friction the speed along the ground is unchanged and there is
   no spin; with friction it picks up spin and slows to 5/7, as a real ball does.
4. **Under gravity it reads a little low.** Dropped on static ground from 2 units: 0.22, 0.47, 0.71, 0.85 for asked
   0.25, 0.5, 0.75, 0.9, and 0.95 for asked 1. The loss is the last step's gravity and shrinks with the drop:
   0.50 from 50 units, 0.43 from half a unit. Better than the crude version (0.39 for asked 0.5) and the same at
   size 100. On a loose heavy slab instead of static ground: 0.44 and 0.81 for asked 0.5 and 0.9.
5. **Slow arrivals do not bounce, on purpose.** Below a closing speed of gravity / 9.81 units per second nothing is
   added, so things come to rest. Two spheres meeting at 0.4 each simply stop.
6. **Bouncy things still rest.** A stack of 10 boxes with bounce 0.9 stands and sleeps after 1.3 s, exactly as with
   bounce 0. A heap of 60 balls with bounce 0.5, 0.9 or 1 stays between its walls, never rises above where it
   started, never has more energy than at the start, and all balls are asleep after 7 to 18 s.
7. **Cost is not measurable** in these scenes: the stack steps in 21 to 22 µs with and without it.

Limits of what was built: one thread only (the notes go into one shared list; a real one needs a list per worker
thread); the bounce is given one step after the touch; several bodies touching at once (a row of balls struck at one
end) was not tried.

### Not tried

- Bounce with several bodies touching at once, and on more than one thread.
- Ball, fixed and spring joints; chains of joints; compounds; more than 60 bodies; more than one thread for stepping.
- BepuPhysics 2.4.0 (not needed).

### How the measures are taken

- *Stays up*: after 10 s the top box is within half a side of its ideal height and no box has drifted more than a
  quarter of a side sideways.
- *Asleep after*: the first step at which no body in the scene is awake (a run with sleeping allowed).
- *Max penetration*: the largest overlap between neighbours in the stack at the end, from the poses (a second run
  with sleeping off). For the rolling sphere: the largest depth below the ideal surface during the run, so it
  includes the error of flat triangles against the smooth formula.
- *Jitter*: the highest speed of any box during the last 2 s of the run with sleeping off.
- *µs/step*: wall time of the run divided by its steps, after warm-up; includes reading the poses.

---

## Raw output

BepuPhysics 2.5.0.0, Aether.Physics2D 2.2.0.0, .NET 10.0.14, 24 logical processors

### Bepu: stack of 10 boxes on a static box (10 s at 60 Hz, 8 iterations, 1 substep)

| box side | gravity | settings | stays up | asleep after | max penetration (% of side) | jitter, units/s (% of side per s) | sideways drift | µs/step |
|---|---|---|---|---|---|---|---|---|
| 1 | 9.81 | default (sleep 0.01, recovery 2) | yes | 1.3 s | 0.005 (0.50%) | 0.0042 (0.42%) | 0.0015 (0.15%) | 22.7 |
| 10 | 98.100006 | default (sleep 0.01, recovery 2) | yes | 1.6 s | 0.0497 (0.50%) | 0.0189 (0.19%) | 0.0049 (0.05%) | 23.7 |
| 10 | 98.100006 | scaled (sleep 1, recovery 20) | yes | 1.3 s | 0.0497 (0.50%) | 0.024 (0.24%) | 0.0068 (0.07%) | 23.0 |
| 10 | 9.81 | default (sleep 0.01, recovery 2) | yes | 1.8 s | 0.005 (0.05%) | 0.0084 (0.08%) | 0.0093 (0.09%) | 23.8 |
| 10 | 9.81 | scaled (sleep 1, recovery 20) | yes | 1.1 s | 0.005 (0.05%) | 0.0084 (0.08%) | 0.0093 (0.09%) | 23.0 |
| 100 | 981.00006 | default (sleep 0.01, recovery 2) | NO | never | 270.4153 (270.42%) | 591.2569 (591.26%) | 467.8264 (467.83%) | 33.6 |
| 100 | 981.00006 | scaled (sleep 100, recovery 200) | yes | 1.3 s | 0.4966 (0.50%) | 0.313 (0.31%) | 0.0591 (0.06%) | 23.4 |
| 100 | 9.81 | default (sleep 0.01, recovery 2) | yes | 2.9 s | 0.005 (0.00%) | 0.0545 (0.05%) | 0.0507 (0.05%) | 28.9 |
| 100 | 9.81 | scaled (sleep 100, recovery 200) | yes | 0.7 s | 0.005 (0.00%) | 0.0545 (0.05%) | 0.0507 (0.05%) | 28.1 |

### Bepu: unscaled gravity at side 100 given more time (60 s)

| box side | gravity | settings | stays up | asleep after | max penetration (% of side) | jitter, units/s (% of side per s) |
|---|---|---|---|---|---|---|
| 100 | 9.81 | default | yes | 2.9 s | 0.005 (0.00%) | 0.0028 (0.00%) |
| 100 | 9.81 | scaled | yes | 0.7 s | 0.005 (0.00%) | 0.0028 (0.00%) |

### Bepu: which setting has to follow what (stack of 10; k = gravity / 9.81)

| box side | gravity | sleep threshold | max recovery velocity | substeps | contact spring, Hz | stays up | asleep after | max penetration (% of side) | jitter, units/s (% of side per s) | µs/step |
|---|---|---|---|---|---|---|---|---|---|---|
| 100 | 981 | 0.01 | 2 | 1 | 30 | NO | never | 271.9305 (271.93%) | 645.4058 (645.41%) | 30.3 |
| 100 | 981 | 100 | 2 | 1 | 30 | NO | 8.8 s | 271.9305 (271.93%) | 645.4058 (645.41%) | 30.4 |
| 100 | 981 | 0.01 | 200 | 1 | 30 | yes | never | 0.4966 (0.50%) | 0.3206 (0.32%) | 22.4 |
| 100 | 981 | 100 | 200 | 1 | 30 | yes | 1.3 s | 0.4966 (0.50%) | 0.3206 (0.32%) | 21.6 |
| 100 | 981 | 0.01 | unlimited | 1 | 30 | yes | never | 0.4966 (0.50%) | 0.3206 (0.32%) | 22.5 |
| 100 | 981 | 0.01 | 2 | 4 | 30 | NO | never | 79.2108 (79.21%) | 71.2272 (71.23%) | 113.2 |
| 100 | 981 | 0.01 | 2 | 8 | 30 | NO | never | 86.2772 (86.28%) | 47.1059 (47.11%) | 158.9 |
| 100 | 981 | 100 | 200 | 4 | 120 | yes | 0.8 s | 0.0311 (0.03%) | 0.1652 (0.17%) | 53.8 |
| 100 | 981 | 100 | 200 | 8 | 240 | yes | 0.7 s | 0.0078 (0.01%) | 0.0695 (0.07%) | 87.1 |
| 10 | 981 | 0.01 | 2 | 1 | 30 | NO | 4.3 s | 16.2491 (162.49%) | 0.0823 (0.82%) | 42.2 |
| 10 | 981 | 100 | 2 | 1 | 30 | NO | 2.0 s | 16.2491 (162.49%) | 0.0823 (0.82%) | 42.6 |
| 10 | 981 | 0.01 | 200 | 1 | 30 | NO | 4.4 s | 29.7743 (297.74%) | 0 (0.00%) | 27.2 |
| 10 | 981 | 100 | 200 | 1 | 30 | NO | 1.1 s | 29.7743 (297.74%) | 0 (0.00%) | 26.9 |
| 10 | 981 | 0.01 | unlimited | 1 | 30 | NO | 4.4 s | 29.7743 (297.74%) | 0 (0.00%) | 27.3 |
| 10 | 981 | 0.01 | 2 | 4 | 30 | NO | never | 31195.68 (311956.80%) | 7194.922 (71949.23%) | 131.5 |
| 10 | 981 | 0.01 | 2 | 8 | 30 | NO | never | 33272.98 (332729.80%) | 7410.454 (74104.54%) | 290.7 |
| 10 | 981 | 100 | 200 | 4 | 120 | yes | 0.7 s | 0.0311 (0.31%) | 0.0564 (0.56%) | 36.8 |
| 10 | 981 | 100 | 200 | 8 | 240 | yes | 0.6 s | 0.0078 (0.08%) | 0.0143 (0.14%) | 65.3 |
| 1 | 98.1 | 0.01 | 2 | 1 | 30 | NO | never | 2827.7 (282770.00%) | 687.9811 (68798.12%) | 10.0 |
| 1 | 98.1 | 1 | 2 | 1 | 30 | NO | 0.9 s | 2827.7 (282770.00%) | 687.9811 (68798.12%) | 10.1 |
| 1 | 98.1 | 0.01 | 20 | 1 | 30 | NO | 3.9 s | 2.4001 (240.01%) | 0 (0.00%) | 23.1 |
| 1 | 98.1 | 1 | 20 | 1 | 30 | NO | 1.1 s | 2.4001 (240.01%) | 0 (0.00%) | 23.5 |
| 1 | 98.1 | 0.01 | unlimited | 1 | 30 | NO | 3.9 s | 2.4001 (240.01%) | 0 (0.00%) | 23.8 |
| 1 | 98.1 | 0.01 | 2 | 4 | 30 | NO | 4.2 s | 1.005 (100.50%) | 0 (0.00%) | 41.3 |
| 1 | 98.1 | 0.01 | 2 | 8 | 30 | NO | 3.0 s | 1.2023 (120.23%) | 0 (0.00%) | 224.7 |
| 1 | 98.1 | 1 | 20 | 4 | 120 | yes | 0.7 s | 0.0031 (0.31%) | 0.0075 (0.75%) | 36.2 |
| 1 | 98.1 | 1 | 20 | 8 | 240 | yes | 0.6 s | 0.0008 (0.08%) | 0.0017 (0.17%) | 69.2 |
| 1 | 981 | 0.01 | 2 | 1 | 30 | NO | never | 38347 (3834700.00%) | 7906.006 (790600.60%) | 26.9 |
| 1 | 981 | 100 | 2 | 1 | 30 | NO | never | 38347 (3834700.00%) | 7906.006 (790600.60%) | 26.9 |
| 1 | 981 | 0.01 | 200 | 1 | 30 | NO | 1.1 s | 1.0239 (102.39%) | 0 (0.00%) | 32.1 |
| 1 | 981 | 100 | 200 | 1 | 30 | NO | 1.1 s | 1.0239 (102.39%) | 0 (0.00%) | 32.6 |
| 1 | 981 | 0.01 | unlimited | 1 | 30 | NO | 1.1 s | 1.0239 (102.39%) | 0 (0.00%) | 36.2 |
| 1 | 981 | 0.01 | 2 | 4 | 30 | NO | never | 42830.65 (4283065.00%) | 8311.416 (831141.60%) | 26.2 |
| 1 | 981 | 0.01 | 2 | 8 | 30 | NO | never | 43127.36 (4312736.00%) | 8337.323 (833732.30%) | 79.6 |
| 1 | 981 | 100 | 200 | 4 | 120 | NO | 0.6 s | 2.9862 (298.62%) | 0 (0.00%) | 59.0 |
| 1 | 981 | 100 | 200 | 8 | 240 | yes | 0.6 s | 0.0078 (0.78%) | 0.0001 (0.01%) | 61.4 |

### Bepu: one box of side 100 dropped from 500 up, gravity left at 9.81 (60 s)

| sleep threshold | asleep after | height above the ground at the end |
|---|---|---|
| 0.01 | 11.6 s | -0 |
| 1 | 11.5 s | -0 |
| 100 | 0.5 s | 498.57 |

### Bepu: sphere (diameter = scale) rolling on a 64x64 triangle-mesh terrain (20 s)

| scale | gravity | settings | fell through | max penetration (% of diameter) | asleep after | travelled (diameters) | final speed | µs/step |
|---|---|---|---|---|---|---|---|---|
| 1 | 9.81 | default | no | 0.0028 (0.28%) | never | 6.6 | 2.732 | 5.9 |
| 10 | 98.100006 | default | no | 0.0279 (0.28%) | never | 6.6 | 27.315 | 6.1 |
| 10 | 98.100006 | scaled | no | 0.0279 (0.28%) | never | 6.6 | 27.315 | 6.0 |
| 10 | 9.81 | default | no | 0.0097 (0.10%) | never | 10.4 | 3.287 | 5.7 |
| 10 | 9.81 | scaled | no | 0.0097 (0.10%) | never | 10.4 | 3.287 | 5.4 |
| 100 | 981.00006 | default | no | 0.3233 (0.32%) | never | 6.6 | 272.975 | 6.4 |
| 100 | 981.00006 | scaled | no | 0.2792 (0.28%) | never | 6.6 | 273.139 | 6.1 |
| 100 | 9.81 | default | no | 0.0315 (0.03%) | never | 2.2 | 19.323 | 5.1 |
| 100 | 9.81 | scaled | no | 0 (0.00%) | 0.5 s | 0.0 | 0 | 1.0 |

### Bepu: fast small sphere (radius 0.1 x scale, 300 x scale units/s = 50 radii per step) fired at the terrain

| scale | gravity | settings | collision mode | tunnelled | deepest below surface (radii) | bounced |
|---|---|---|---|---|---|---|
| 1 | 9.81 | default | discrete, margin 0.1 s | YES | 269.40 | no |
| 1 | 9.81 | default | passive (default) | no | 0.00 | yes |
| 1 | 9.81 | default | continuous | no | 0.00 | yes |
| 10 | 98.100006 | scaled | discrete, margin 0.1 s | YES | 269.40 | no |
| 10 | 98.100006 | scaled | passive (default) | no | 0.00 | yes |
| 10 | 98.100006 | scaled | continuous | no | 0.00 | yes |
| 10 | 9.81 | default | discrete, margin 0.1 s | YES | 267.78 | no |
| 10 | 9.81 | default | passive (default) | no | 0.00 | yes |
| 10 | 9.81 | default | continuous | no | 0.00 | yes |
| 100 | 981.00006 | scaled | discrete, margin 0.1 s | YES | 269.40 | no |
| 100 | 981.00006 | scaled | passive (default) | no | 0.00 | yes |
| 100 | 981.00006 | scaled | continuous | no | 0.00 | yes |
| 100 | 9.81 | default | discrete, margin 0.1 s | YES | 267.62 | no |
| 100 | 9.81 | default | passive (default) | no | 0.00 | yes |
| 100 | 9.81 | default | continuous | no | 0.00 | yes |

One-sided check: the same shot fired from underneath, continuous mode: passed through = YES

### Bepu: time to build the terrain mesh

| grid | triangles | one thread, ms | 24 threads, ms |
|---|---|---|---|
| 64x64 | 8192 | 10.2 | 13.2 |
| 512x512 | 524288 | 466.0 | 54.0 |

### Bepu: the stack 100000 units from the origin (x and z), matched gravity and settings

| box side | where | stays up | asleep after | max penetration (% of side) | jitter, units/s (% of side per s) | sideways drift |
|---|---|---|---|---|---|---|
| 1 | origin | yes | 1.3 s | 0.005 (0.50%) | 0.0042 (0.42%) | 0.0015 (0.15%) |
| 1 | x,z = 100000 | yes | 1.3 s | 0.005 (0.50%) | 0.006 (0.60%) | 0 (0.00%) |
| 1 | x,y,z = 100000 | yes | never | 0.0078 (0.78%) | 0.1668 (16.68%) | 0 (0.00%) |
| 10 | origin | yes | 1.3 s | 0.0497 (0.50%) | 0.024 (0.24%) | 0.0068 (0.07%) |
| 10 | x,z = 100000 | yes | 1.3 s | 0.0496 (0.50%) | 0.0099 (0.10%) | 0.0078 (0.08%) |
| 10 | x,y,z = 100000 | yes | 1.3 s | 0.0469 (0.47%) | 0.1764 (1.76%) | 0.0391 (0.39%) |
| 100 | origin | yes | 1.3 s | 0.4966 (0.50%) | 0.313 (0.31%) | 0.0591 (0.06%) |
| 100 | x,z = 100000 | yes | 1.3 s | 0.4966 (0.50%) | 0.3102 (0.31%) | 0.2161 (0.22%) |
| 100 | x,y,z = 100000 | yes | 1.3 s | 0.5 (0.50%) | 0.36 (0.36%) | 0.1852 (0.19%) |

### Aether: the Settings class (which numbers can be changed at run time)

| setting | value | kind |
|---|---|---|
| AABBExtension | 0.1 | const (compiled in) |
| AABBMultiplier | 2 | const (compiled in) |
| AllowSleep | True | static, changeable |
| AngularSleepTolerance | 0.03490659 | const (compiled in) |
| AngularSlop | 0.03490659 | const (compiled in) |
| AutoClearForces | True | const (compiled in) |
| Baumgarte | 0.2 | const (compiled in) |
| ContinuousPhysics | True | static, changeable |
| EnableDiagnostics | True | const (compiled in) |
| Epsilon | 1.1920929E-07 | const (compiled in) |
| LinearSleepTolerance | 0.01 | const (compiled in) |
| LinearSlop | 0.005 | const (compiled in) |
| MaxAngularCorrection | 0.13962635 | const (compiled in) |
| MaxFloat | 3.4028235E+38 | const (compiled in) |
| MaxGJKIterations | 20 | const (compiled in) |
| MaxLinearCorrection | 0.2 | const (compiled in) |
| MaxManifoldPoints | 2 | const (compiled in) |
| MaxPolygonVertices | 8 | static, changeable |
| MaxRotation | 1.5707964 | const (compiled in) |
| MaxRotationSquared | 2.4674013 | const (compiled in) |
| MaxSubSteps | 8 | const (compiled in) |
| MaxTOIContacts | 32 | const (compiled in) |
| MaxTranslation | 2 | const (compiled in) |
| MaxTranslationSquared | 4 | const (compiled in) |
| PolygonRadius | 0.01 | const (compiled in) |
| PositionIterations | 3 | static, changeable |
| TimeToSleep | 0.5 | const (compiled in) |
| TOIPositionIterations | 20 | static, changeable |
| TOIVelocityIterations | 8 | static, changeable |
| UseConvexHullPolygons | True | static, changeable |
| VelocityIterations | 8 | static, changeable |
| VelocityThreshold | 1 | const (compiled in) |

### Aether: stack of 10 boxes on a static edge (10 s at 60 Hz, library defaults)

| case | stays up | asleep after | max penetration, world units (% of side) | jitter, units/s (% of side per s) | sideways drift | µs/step |
|---|---|---|---|---|---|---|
| metres: box 1, gravity 9.81 | yes | 1.1 s | 0 (0.00%) | 0 (0.00%) | 0.0001 (0.01%) | 9.0 |
| pixels: box 32, gravity 9.81 x 32 = 313.9 | yes | never | 0.1364 (0.43%) | 14.4347 (45.11%) | 2.3044 (7.20%) | 12.9 |
| pixels: box 32, gravity 9.81 | yes | 2.5 s | 0 (0.00%) | 0 (0.00%) | 0 (0.00%) | 8.9 |
| pixels: box 128, gravity 9.81 x 128 = 1255.7 | NO | never | 0.1044 (0.08%) | 5.9167 (4.62%) | 40.6288 (31.74%) | 13.5 |
| pixels: box 128, gravity 9.81 | yes | 3.8 s | 0 (0.00%) | 0 (0.00%) | 0 (0.00%) | 9.2 |
| 32 px per unit: box 32 px, gravity 313.9 px (world 1, 9.81) | yes | 1.1 s | 0 (0.00%) | 0 (0.00%) | 0.0001 (0.01%) | 9.3 |
| 32 px per unit: box 128 px, gravity 313.9 px (world 4, 9.81) | yes | 1.4 s | 0 (0.00%) | 0 (0.00%) | 0 (0.00%) | 8.9 |
| 32 px per unit: box 128 px, gravity 1255.7 px (world 4, 39.24) | yes | 3.9 s | 0 (0.00%) | 0.0003 (0.01%) | 0.0006 (0.02%) | 9.7 |
| 32 px per unit: box 32 px, gravity 9.81 px (world 1, 0.307) | yes | 0.6 s | 0 (0.00%) | 0 (0.00%) | 0.0001 (0.01%) | 9.0 |

### Aether: free fall for 3 s (the speed limit per step)

| case | speed reached, world units/s | speed expected | reached / expected |
|---|---|---|---|
| metres: box 1, gravity 9.81 | 29.4 | 29.4 | 100% |
| pixels: box 32, gravity 9.81 x 32 = 313.9 | 120.0 | 941.8 | 13% |
| pixels: box 32, gravity 9.81 | 29.4 | 29.4 | 100% |
| pixels: box 128, gravity 9.81 x 128 = 1255.7 | 120.0 | 3767.0 | 3% |
| pixels: box 128, gravity 9.81 | 29.4 | 29.4 | 100% |
| 32 px per unit: box 32 px, gravity 313.9 px (world 1, 9.81) | 29.4 | 29.4 | 100% |
| 32 px per unit: box 128 px, gravity 313.9 px (world 4, 9.81) | 29.4 | 29.4 | 100% |
| 32 px per unit: box 128 px, gravity 1255.7 px (world 4, 39.24) | 117.7 | 117.7 | 100% |
| 32 px per unit: box 32 px, gravity 9.81 px (world 1, 0.307) | 0.9 | 0.9 | 100% |

### Aether: ball (diameter = box side) on a chain-shape hill (20 s)

| case | fell through | max penetration (% of diameter) | asleep after | travelled (diameters) | final speed | µs/step |
|---|---|---|---|---|---|---|
| metres: box 1, gravity 9.81 | no | 0.0056 (0.56%) | never | 8.9 | 1.561 | 2.3 |
| pixels: box 32, gravity 9.81 x 32 = 313.9 | no | 0.3499 (1.09%) | never | 8.1 | 57.559 | 2.2 |
| pixels: box 32, gravity 9.81 | no | 0.3466 (1.08%) | never | 8.5 | 14.925 | 1.8 |
| pixels: box 128, gravity 9.81 x 128 = 1255.7 | no | 1.415 (1.11%) | never | 5.8 | 11.832 | 2.0 |
| pixels: box 128, gravity 9.81 | no | 1.4109 (1.10%) | never | 2.4 | 29.284 | 1.6 |
| 32 px per unit: box 32 px, gravity 313.9 px (world 1, 9.81) | no | 0.0056 (0.56%) | never | 8.9 | 1.561 | 2.1 |
| 32 px per unit: box 128 px, gravity 313.9 px (world 4, 9.81) | no | 0.0382 (0.95%) | never | 4.0 | 5.312 | 1.9 |
| 32 px per unit: box 128 px, gravity 1255.7 px (world 4, 39.24) | no | 0.037 (0.93%) | never | 8.9 | 6.834 | 2.1 |
| 32 px per unit: box 32 px, gravity 9.81 px (world 1, 0.307) | no | 0.0059 (0.59%) | never | 8.5 | 0.467 | 1.9 |

### Aether: fast small ball (radius 0.1 box, asked speed 300 boxes/s) against a wall 0.1 box thick

| case | wall | bullet | tunnelled | asked speed | actual speed in first step | actual / asked |
|---|---|---|---|---|---|---|
| metres: box 1, gravity 9.81 | static | off | no | 300 | 120 | 40% |
| metres: box 1, gravity 9.81 | static | on | no | 300 | 120 | 40% |
| metres: box 1, gravity 9.81 | dynamic | off | YES | 300 | 120 | 40% |
| metres: box 1, gravity 9.81 | dynamic | on | no | 300 | 120 | 40% |
| pixels: box 32, gravity 9.81 x 32 = 313.9 | static | off | no | 9600 | 120 | 1% |
| pixels: box 32, gravity 9.81 x 32 = 313.9 | static | on | no | 9600 | 120 | 1% |
| pixels: box 32, gravity 9.81 x 32 = 313.9 | dynamic | off | no | 9600 | 120 | 1% |
| pixels: box 32, gravity 9.81 x 32 = 313.9 | dynamic | on | no | 9600 | 120 | 1% |
| pixels: box 128, gravity 9.81 x 128 = 1255.7 | static | off | no | 38400 | 120 | 0% |
| pixels: box 128, gravity 9.81 x 128 = 1255.7 | static | on | no | 38400 | 120 | 0% |
| pixels: box 128, gravity 9.81 x 128 = 1255.7 | dynamic | off | no | 38400 | 120 | 0% |
| pixels: box 128, gravity 9.81 x 128 = 1255.7 | dynamic | on | no | 38400 | 120 | 0% |
| 32 px per unit: box 128 px, gravity 313.9 px (world 4, 9.81) | static | off | no | 1200 | 120 | 10% |
| 32 px per unit: box 128 px, gravity 313.9 px (world 4, 9.81) | static | on | no | 1200 | 120 | 10% |
| 32 px per unit: box 128 px, gravity 313.9 px (world 4, 9.81) | dynamic | off | YES | 1200 | 120 | 10% |
| 32 px per unit: box 128 px, gravity 313.9 px (world 4, 9.81) | dynamic | on | no | 1200 | 120 | 10% |

### Follow-up trial: bounce, hulls, hinge with limits (Bepu)

### Bounce: what the contact spring's damping ratio does (sphere of 1 dropped 2, gravity 9.81, no air damping)

| damping ratio | max recovery velocity | spring Hz | substeps | speed kept, 1st bounce | speed kept, 2nd bounce | bounces | deepest in the ground | asleep after |
|---|---|---|---|---|---|---|---|---|
| 1 | 2 | 30 | 1 | 0.00 | 0.00 | 0 | 0.006 | 1.2 s |
| 0.5 | 2 | 30 | 1 | 0.00 | 0.00 | 0 | 0.007 | 1.2 s |
| 0.2 | 2 | 30 | 1 | 0.00 | 0.00 | 0 | 0.008 | 1.2 s |
| 0.1 | 2 | 30 | 1 | 0.00 | 0.00 | 0 | 0.008 | 1.3 s |
| 0 | 2 | 30 | 1 | 0.03 | 0.00 | 1 | 0.008 | 1.3 s |
| 1 | unlimited | 30 | 1 | 0.00 | 0.00 | 0 | 0.006 | 1.2 s |
| 0.5 | unlimited | 30 | 1 | 0.00 | 0.00 | 0 | 0.007 | 1.2 s |
| 0.2 | unlimited | 30 | 1 | 0.00 | 0.00 | 0 | 0.008 | 1.2 s |
| 0.1 | unlimited | 30 | 1 | 0.00 | 0.00 | 0 | 0.008 | 1.3 s |
| 0 | unlimited | 30 | 1 | 0.03 | 0.00 | 1 | 0.008 | 1.3 s |

### Bounce: asking for a bounce of b (damping ratio from the spring formula, recovery unlimited)

| asked bounce | damping ratio | spring Hz | substeps | speed kept, 1st bounce | speed kept, 2nd bounce | bounces | deepest in the ground | asleep after |
|---|---|---|---|---|---|---|---|---|
| 0.5 | 0.215 | 5 | 1 | 0.21 | 0.00 | 1 | 0.110 | 1.7 s |
| 0.9 | 0.034 | 5 | 1 | 0.38 | 0.27 | 2 | 0.135 | 2.2 s |
| 0.5 | 0.215 | 10 | 1 | 0.11 | 0.00 | 1 | 0.041 | 1.4 s |
| 0.9 | 0.034 | 10 | 1 | 0.18 | 0.00 | 1 | 0.049 | 1.6 s |
| 0.5 | 0.215 | 20 | 1 | 0.00 | 0.00 | 0 | 0.015 | 1.3 s |
| 0.9 | 0.034 | 20 | 1 | 0.07 | 0.00 | 1 | 0.017 | 1.3 s |
| 0.5 | 0.215 | 30 | 1 | 0.00 | 0.00 | 0 | 0.008 | 1.2 s |
| 0.9 | 0.034 | 30 | 1 | 0.00 | 0.00 | 0 | 0.008 | 1.3 s |
| 0.5 | 0.215 | 5 | 4 | 0.40 | 0.30 | 2 | 0.137 | 2.3 s |
| 0.9 | 0.034 | 5 | 4 | 0.70 | 0.69 | 5 | 0.177 | 4.6 s |
| 0.5 | 0.215 | 10 | 4 | 0.35 | 0.26 | 2 | 0.062 | 1.9 s |
| 0.9 | 0.034 | 10 | 4 | 0.58 | 0.56 | 4 | 0.076 | 3.0 s |
| 0.5 | 0.215 | 20 | 4 | 0.25 | 0.16 | 2 | 0.018 | 1.6 s |
| 0.9 | 0.034 | 20 | 4 | 0.39 | 0.36 | 2 | 0.021 | 2.0 s |
| 0.5 | 0.215 | 30 | 4 | 0.18 | 0.00 | 1 | 0.009 | 1.5 s |
| 0.9 | 0.034 | 30 | 4 | 0.27 | 0.21 | 2 | 0.011 | 1.7 s |
| 0.5 | 0.215 | 60 | 4 | 0.08 | 0.00 | 1 | 0.004 | 1.3 s |
| 0.9 | 0.034 | 60 | 4 | 0.12 | 0.00 | 1 | 0.005 | 1.4 s |
| 0.5 | 0.215 | 10 | 8 | 0.42 | 0.36 | 2 | 0.068 | 2.2 s |
| 0.9 | 0.034 | 10 | 8 | 0.71 | 0.70 | 6 | 0.083 | 4.2 s |
| 0.5 | 0.215 | 20 | 8 | 0.36 | 0.30 | 2 | 0.019 | 1.9 s |
| 0.9 | 0.034 | 20 | 8 | 0.58 | 0.56 | 4 | 0.024 | 2.9 s |
| 0.5 | 0.215 | 30 | 8 | 0.30 | 0.24 | 2 | 0.012 | 1.7 s |
| 0.9 | 0.034 | 30 | 8 | 0.47 | 0.46 | 3 | 0.014 | 2.3 s |
| 0.5 | 0.215 | 60 | 8 | 0.19 | 0.00 | 1 | 0.007 | 1.5 s |
| 0.9 | 0.034 | 60 | 8 | 0.28 | 0.23 | 2 | 0.008 | 1.7 s |
| 0.5 | 0.215 | 120 | 8 | 0.08 | 0.00 | 1 | 0.003 | 1.3 s |
| 0.9 | 0.034 | 120 | 8 | 0.11 | 0.00 | 1 | 0.003 | 1.3 s |
| 0.5 | 0.215 | 30 | 16 | 0.40 | 0.36 | 2 | 0.014 | 1.9 s |
| 0.9 | 0.034 | 30 | 16 | 0.64 | 0.63 | 5 | 0.016 | 3.3 s |

### Bounce: done by the wrapper instead (after the step, a body the solver has just stopped gets back the asked fraction of its speed; contact spring left at 30 Hz, ratio 1, 1 substep)

| body | size | gravity | drop height | asked bounce | speed kept, 1st bounce | speed kept, 2nd bounce | bounces | deepest in the ground (% of size) | asleep after |
|---|---|---|---|---|---|---|---|---|---|
| sphere | 1 | 9.81 | 2 | 0.25 | 0.18 | 0.00 | 1 | 0.0056 (0.56%) | 1.5 s |
| sphere | 1 | 9.81 | 2 | 0.5 | 0.39 | 0.43 | 2 | 0.0056 (0.56%) | 2.0 s |
| sphere | 1 | 9.81 | 2 | 0.75 | 0.60 | 0.67 | 4 | 0.0056 (0.56%) | 3.0 s |
| sphere | 1 | 9.81 | 2 | 0.9 | 0.72 | 0.85 | 7 | 0.0056 (0.56%) | 5.2 s |
| sphere | 1 | 9.81 | 0.5 | 0.5 | 0.30 | 0.00 | 1 | 0.0026 (0.26%) | 1.1 s |
| sphere | 1 | 9.81 | 10 | 0.5 | 0.49 | 0.43 | 3 | 0.0113 (1.13%) | 4.2 s |
| sphere | 1 | 9.81 | 50 | 0.5 | 0.50 | 0.44 | 4 | 0.0285 (2.85%) | 8.9 s |
| sphere | 100 | 981 | 200 | 0.5 | 0.39 | 0.43 | 2 | 0.5616 (0.56%) | 2.0 s |
| sphere | 100 | 9.81 | 200 | 0.5 | 0.32 | 0.49 | 4 | 0.0494 (0.05%) | 14.8 s |
| sphere | 1 | 98.1 | 2 | 0.5 | 0.25 | 0.00 | 1 | 0.0169 (1.69%) | 0.9 s |
| box | 1 | 9.81 | 2 | 0.5 | 0.39 | 0.53 | 3 | 0.0051 (0.51%) | 2.3 s |
| box | 100 | 981 | 200 | 0.5 | 0.39 | 0.53 | 3 | 0.5083 (0.51%) | 2.3 s |

### Bounce: does the same spring setting hold for other drops, sizes and shapes? (asked 0.5, 10 Hz, 8 substeps, recovery unlimited)

| body | size | gravity | drop height | speed kept, 1st bounce | speed kept, 2nd bounce | deepest in the ground (% of size) | asleep after |
|---|---|---|---|---|---|---|---|
| sphere | 1 | 9.81 | 0.5 | 0.38 | 0.24 | 0.0346 (3.46%) | 1.3 s |
| sphere | 1 | 9.81 | 2 | 0.42 | 0.36 | 0.0675 (6.75%) | 2.2 s |
| sphere | 1 | 9.81 | 10 | 0.44 | 0.42 | 0.1337 (13.37%) | 4.3 s |
| sphere | 1 | 9.81 | 50 | 0.45 | 0.44 | 0.3119 (31.19%) | 9.0 s |
| sphere | 100 | 981 | 200 | 0.42 | 0.36 | 6.7547 (6.75%) | 2.2 s |
| sphere | 100 | 9.81 | 200 | 0.46 | 0.45 | 0.6767 (0.68%) | 17.6 s |
| sphere | 1 | 98.1 | 2 | 0.34 | 0.00 | 0.2228 (22.28%) | 1.0 s |
| box | 1 | 9.81 | 2 | 0.42 | 0.36 | 0.0675 (6.75%) | 2.2 s |
| box | 100 | 981 | 200 | 0.42 | 0.36 | 6.7547 (6.75%) | 2.2 s |

### Bounce: do bouncy things still rest? (stack of 10 boxes, every contact with the bouncy spring, recovery unlimited)

| asked bounce | damping ratio | stays up | asleep after | max penetration (% of side) | jitter, units/s |
|---|---|---|---|---|---|
| 0 | 1.000 | yes | 1.3 s | 0.005 (0.50%) | 0.0042 |
| 0.25 | 0.404 | yes | 1.5 s | 0.005 (0.50%) | 0.0016 |
| 0.5 | 0.215 | yes | 1.5 s | 0.005 (0.50%) | 0.004 |
| 0.75 | 0.091 | yes | 1.5 s | 0.005 (0.50%) | 0.0032 |
| 0.9 | 0.034 | yes | 1.5 s | 0.005 (0.50%) | 0.0061 |

### Hulls: time to build one

| points given | kind | build, ms | points kept | faces |
|---|---|---|---|---|
| 8 | box corners | 0.04 | up to 8 | 6 |
| 20 | cloud in a ball | 0.07 | up to 16 | 22 |
| 200 | cloud in a ball | 0.32 | up to 64 | 112 |
| 200 | on a sphere | 1.38 | up to 200 | 393 |
| 2000 | cloud in a ball | 4.74 | up to 176 | 332 |
| 2000 | on a sphere | 82.56 | up to 2000 | 3820 |
| 20000 | cloud in a ball | 57.79 | up to 632 | 1234 |
| 20000 | on a sphere | 2510.70 | up to 18024 | 27682 |

### Hulls: the stack of 10, boxes made as hulls of their 8 corners

| box side | gravity | made as | stays up | asleep after | max penetration (% of side) | jitter, units/s (% of side per s) | µs/step |
|---|---|---|---|---|---|---|---|
| 1 | 9.81 | box | yes | 1.3 s | 0.005 (0.50%) | 0.0042 (0.42%) | 26.2 |
| 1 | 9.81 | hull | yes | 1.3 s | 0.005 (0.50%) | 0.0042 (0.42%) | 30.3 |
| 100 | 981 | box | yes | 1.3 s | 0.4966 (0.50%) | 0.3206 (0.32%) | 15.2 |
| 100 | 981 | hull | yes | 1.3 s | 0.4966 (0.50%) | 0.4445 (0.44%) | 29.4 |
| 100 | 9.81 | box | yes | 2.9 s | 0.005 (0.00%) | 0.0545 (0.05%) | 16.0 |
| 100 | 9.81 | hull | yes | 2.9 s | 0.005 (0.00%) | 0.0134 (0.01%) | 27.8 |

### Hulls: 60 bodies dropped in a heap between four walls (20 s)

| size | gravity | bodies | all still inside and above ground | asleep after | lowest centre (sizes) | top speed at the end | µs/step | building 6 shapes, ms |
|---|---|---|---|---|---|---|---|---|
| 1 | 9.81 | boxes | yes | 4.6 s | 0.40 | 0 | 18.1 | 0.03 |
| 1 | 9.81 | rocks (hull, 20 points) | yes | 5.5 s | 0.17 | 0 | 106.8 | 0.43 |
| 1 | 9.81 | balls (hull, 200 points) | yes | 7.1 s | 0.47 | 0 | 313.8 | 16.10 |
| 100 | 981 | boxes | yes | 4.6 s | 0.40 | 0 | 8.5 | 0.00 |
| 100 | 981 | rocks (hull, 20 points) | yes | 4.0 s | 0.17 | 0 | 53.6 | 0.18 |
| 100 | 981 | balls (hull, 200 points) | yes | 5.7 s | 0.47 | 0 | 122.2 | 5.65 |

### Hinge with limits: a hanging bar (1 x 4 x 1 times the scale), hinge about z, spun at the start (20 s)

| scale | gravity | limits asked, degrees | start spin, deg/s | bar mass | substeps | angle range reached | beyond the limit by | rest angle | hinge point came apart by (% of bar length) | tilt off the hinge axis, degrees | asleep after | µs/step |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 9.81 | none | 90 | 1 | 1 | -11.9..12.2 | - | 2.2 | 0.0031 (0.08%) | 0.03 | never | 5.2 |
| 1 | 9.81 | -30..45 | 90 | 1 | 1 | -11.9..12.2 | 0.0 | 2.2 | 0.0031 (0.08%) | 0.03 | never | 9.1 |
| 1 | 9.81 | -30..45 | -90 | 1 | 1 | -12.2..11.9 | 0.0 | -2.2 | 0.0031 (0.08%) | 0.03 | never | 9.0 |
| 1 | 9.81 | -30..45 | 360 | 1 | 1 | -30.1..45.1 | 0.1 | 20.3 | 0.0122 (0.31%) | 0.03 | never | 9.0 |
| 1 | 9.81 | -30..45 | 1440 | 1 | 1 | -30.2..45.9 | 0.9 | 14.5 | 0.0508 (1.27%) | 0.03 | never | 9.0 |
| 1 | 9.81 | -30..45 | 1440 | 1 | 4 | -30.4..46.3 | 1.3 | -13.0 | 0.0462 (1.16%) | 0.03 | never | 30.5 |
| 1 | 9.81 | -30..45 | 7200 | 1 | 1 | -30.4..48.8 | 3.8 | -14.4 | 0.4242 (10.61%) | 0.03 | never | 9.0 |
| 1 | 9.81 | -30..45 | 7200 | 1 | 4 | -31.5..50.7 | 5.7 | 13.1 | 0.2334 (5.83%) | 0.03 | never | 32.1 |
| 1 | 9.81 | 20..60 | 0 | 1 | 1 | 0.0..61.2 | 20.0 | 20.0 | 0.0891 (2.23%) | 0.03 | 1.6 s | 3.8 |
| 1 | 9.81 | -170..170 | 1440 | 1 | 1 | -155.9..170.8 | 0.8 | 89.4 | 0.0508 (1.27%) | 0.04 | never | 15.1 |
| 1 | 9.81 | -30..45 | 360 | 1000 | 1 | -30.1..45.1 | 0.1 | 20.3 | 0.0122 (0.31%) | 0.03 | never | 8.7 |
| 100 | 981 | -30..45 | 90 | 1 | 1 | -11.9..12.2 | 0.0 | 2.2 | 0.3059 (0.08%) | 0.03 | never | 8.9 |
| 100 | 981 | -30..45 | 1440 | 1 | 1 | -30.2..45.9 | 0.9 | 14.5 | 5.0843 (1.27%) | 0.03 | never | 9.1 |
| 100 | 9.81 | -30..45 | 90 | 1 | 1 | -30.0..45.1 | 0.1 | -13.8 | 0.3052 (0.08%) | 0.03 | never | 9.0 |

### Third trial: bounce from real contact data, between moving bodies (Bepu, wrapper code)

### Drop on static ground, as in the follow-up trial (gravity 9.81 unless the size is 100)

| body | size | gravity | drop height | asked bounce | speed kept, 1st bounce | speed kept, 2nd bounce | bounces | deepest in the ground (% of size) | asleep after |
|---|---|---|---|---|---|---|---|---|---|
| sphere | 1 | 9.81 | 2 | 0.25 | 0.22 | 0.00 | 1 | 0.56% | 1.5 s |
| sphere | 1 | 9.81 | 2 | 0.5 | 0.47 | 0.42 | 3 | 0.56% | 2.2 s |
| sphere | 1 | 9.81 | 2 | 0.75 | 0.71 | 0.70 | 5 | 0.56% | 3.8 s |
| sphere | 1 | 9.81 | 2 | 0.9 | 0.85 | 0.85 | 9 | 0.56% | 6.8 s |
| sphere | 1 | 9.81 | 2 | 1 | 0.95 | 0.95 | 20 | 0.57% | 15.9 s |
| sphere | 1 | 9.81 | 0.5 | 0.5 | 0.43 | 0.34 | 2 | 0.26% | 1.3 s |
| sphere | 1 | 9.81 | 10 | 0.5 | 0.49 | 0.47 | 4 | 1.13% | 4.6 s |
| sphere | 1 | 9.81 | 50 | 0.5 | 0.50 | 0.49 | 5 | 2.85% | 9.8 s |
| sphere | 100 | 981 | 200 | 0.5 | 0.47 | 0.42 | 3 | 0.56% | 2.2 s |
| sphere | 100 | 9.81 | 200 | 0.5 | 0.50 | 0.49 | 4 | 0.05% | 19.3 s |
| sphere | 1 | 98.1 | 2 | 0.5 | 0.39 | 0.00 | 1 | 1.69% | 0.9 s |
| box | 1 | 9.81 | 2 | 0.5 | 0.47 | 0.43 | 3 | 0.51% | 2.2 s |
| box | 100 | 981 | 200 | 0.5 | 0.47 | 0.43 | 3 | 0.51% | 2.2 s |

### Two moving bodies meeting head-on, no gravity (expected: separating speed = bounce x closing speed, momentum and no more than the starting energy kept)

| bodies | size | mass 1, speed 1 | mass 2, speed 2 | bounce 1, 2 | speeds after | speeds expected | bounce measured | momentum kept | energy kept (expected) | spin picked up, deg/s |
|---|---|---|---|---|---|---|---|---|---|---|
| spheres | 1 | 1, 5 | 1, -5 | 0, 0 | -0.15, 0.15 | 0.00, 0.00 | 0.03 | 100.0% | 0.1% (0.0%) | 0.0 |
| spheres | 1 | 1, 5 | 1, -5 | 0.25, 0.25 | -1.25, 1.25 | -1.25, 1.25 | 0.25 | 100.0% | 6.3% (6.3%) | 0.0 |
| spheres | 1 | 1, 5 | 1, -5 | 0.5, 0.5 | -2.50, 2.50 | -2.50, 2.50 | 0.50 | 100.0% | 25.0% (25.0%) | 0.0 |
| spheres | 1 | 1, 5 | 1, -5 | 0.75, 0.75 | -3.75, 3.75 | -3.75, 3.75 | 0.75 | 100.0% | 56.3% (56.3%) | 0.0 |
| spheres | 1 | 1, 5 | 1, -5 | 0.9, 0.9 | -4.50, 4.50 | -4.50, 4.50 | 0.90 | 100.0% | 81.0% (81.0%) | 0.0 |
| spheres | 1 | 1, 5 | 1, -5 | 1, 1 | -5.00, 5.00 | -5.00, 5.00 | 1.00 | 100.0% | 100.0% (100.0%) | 0.0 |
| spheres | 1 | 1, 5 | 1, 0 | 0.5, 0.5 | 1.25, 3.75 | 1.25, 3.75 | 0.50 | 100.0% | 62.5% (62.5%) | 0.0 |
| spheres | 1 | 1, 5 | 10, 0 | 0.5, 0.5 | -1.82, 0.68 | -1.82, 0.68 | 0.50 | 100.0% | 31.8% (31.8%) | 0.0 |
| spheres | 1 | 10, 5 | 1, 0 | 0.5, 0.5 | 4.32, 6.82 | 4.32, 6.82 | 0.50 | 100.0% | 93.2% (93.2%) | 0.0 |
| spheres | 1 | 1, 5 | 1000, -1 | 0.9, 0.9 | -6.39, -0.99 | -6.39, -0.99 | 0.90 | 100.0% | 99.3% (99.3%) | 0.0 |
| spheres | 1 | 1, 8 | 1, 3 | 0.5, 0.5 | 4.25, 6.75 | 4.25, 6.75 | 0.50 | 100.0% | 87.2% (87.2%) | 0.0 |
| spheres | 1 | 1, 5 | 1, -5 | 0.8, 0 | -4.00, 4.00 | -4.00, 4.00 | 0.80 | 100.0% | 64.0% (64.0%) | 0.0 |
| spheres | 1 | 1, 1 | 1, -1 | 0.5, 0.5 | -0.50, 0.50 | -0.50, 0.50 | 0.50 | 100.0% | 25.0% (25.0%) | 0.0 |
| spheres | 1 | 1, 0.4 | 1, -0.4 | 0.5, 0.5 | -0.01, 0.01 | -0.20, 0.20 | 0.03 | 100.0% | 0.1% (25.0%) | 0.0 |
| spheres | 1 | 1, 50 | 1, -50 | 0.5, 0.5 | -25.00, 25.00 | -25.00, 25.00 | 0.50 | 100.0% | 25.0% (25.0%) | 0.0 |
| spheres | 1 | 1, 300 | 1, -300 | 0.5, 0.5 | -150.00, 150.00 | -150.00, 150.00 | 0.50 | 100.0% | 25.0% (25.0%) | 0.0 |
| spheres | 100 | 1, 500 | 1, -500 | 0.5, 0.5 | -250.00, 250.00 | -250.00, 250.00 | 0.50 | 100.0% | 25.0% (25.0%) | 0.0 |
| boxes | 1 | 1, 5 | 1, -5 | 0.5, 0.5 | -2.50, 2.50 | -2.50, 2.50 | 0.50 | 100.0% | 25.0% (25.0%) | 2.0 |
| boxes | 1 | 1, 5 | 10, 0 | 0.9, 0.9 | -3.64, 0.86 | -3.64, 0.86 | 0.90 | 100.0% | 82.7% (82.7%) | 1.5 |
| boxes | 100 | 1, 500 | 1, -500 | 0.5, 0.5 | -250.00, 250.00 | -250.00, 250.00 | 0.50 | 100.0% | 25.0% (25.0%) | 1.5 |
| sphere and box | 1 | 1, 5 | 4, -2 | 0.5, 0.5 | -3.40, 0.10 | -3.40, 0.10 | 0.50 | 100.0% | 28.3% (28.3%) | 0.0 |

### A sphere strikes a free box off its centre (box 1 x 3 x 1, struck 1.2 above its middle), no gravity

| size | speed | bounce | friction | energy kept | box spin after, deg/s | ball spin after, deg/s | separating / closing speed at the struck point, right after the hit |
|---|---|---|---|---|---|---|---|
| 1 | 5 | 0 | 0 | 57.7% | 93.7 | 0.0 | 0.04 |
| 1 | 5 | 0.5 | 0 | 60.7% | 71.6 | 0.0 | 0.51 |
| 1 | 5 | 0.9 | 0 | 83.8% | 142.0 | 0.0 | 0.91 |
| 1 | 5 | 1 | 0 | 100.6% | 174.6 | 0.0 | 1.01 |
| 1 | 5 | 0.5 | 1 | 59.4% | 56.2 | 70.6 | 0.51 |
| 1 | 5 | 1 | 1 | 99.9% | 172.5 | 51.8 | 1.02 |
| 1 | 50 | 0.9 | 1 | 74.1% | 1242.5 | 1861.8 | 0.97 |
| 100 | 500 | 0.9 | 1 | 91.8% | 163.8 | 50.1 | 0.91 |

### A sphere thrown at static ground at 45 degrees (5 along, 5 down), no gravity

| bounce | friction | speed along the ground after | speed up after | expected up | spin after, deg/s |
|---|---|---|---|---|---|
| 0 | 0 | 5.00 | 0.15 | 0.00 | 0.0 |
| 0.5 | 0 | 5.00 | 2.50 | 2.50 | 0.0 |
| 0.9 | 0 | 5.00 | 4.50 | 4.50 | 0.0 |
| 0.5 | 0.3 | 3.57 | 2.50 | 2.50 | 410.7 |
| 0.5 | 1 | 3.57 | 2.50 | 2.50 | 410.7 |
| 0.9 | 1 | 3.57 | 4.50 | 4.50 | 410.7 |

### A ball dropped 2 on a loose heavy slab (mass 20, bounce 0) lying on the ground, gravity 9.81

| asked bounce (ball) | speed kept, 1st bounce | speed kept, 2nd bounce | bounces | deepest in the slab | asleep after |
|---|---|---|---|---|---|
| 0.5 | 0.44 | 0.39 | 2 | 0.68% | 2.0 s |
| 0.9 | 0.81 | 0.80 | 7 | 0.68% | 5.4 s |

### Do bouncy things still rest, and what does it cost? (stack of 10 boxes; heap of 60 balls, 30 s)

| scene | size | gravity | bounce | wrapper bounce | stays up / all inside | asleep after | highest point reached / start | peak energy / start | bounces applied | µs/step |
|---|---|---|---|---|---|---|---|---|---|---|
| stack of 10 boxes | 1 | 9.81 | 0 | off | yes | 1.3 s | - | - | 0 | 33.0 |
| stack of 10 boxes | 1 | 9.81 | 0.5 | on | yes | 1.3 s | - | - | 0 | 21.8 |
| stack of 10 boxes | 1 | 9.81 | 0.9 | on | yes | 1.3 s | - | - | 0 | 21.7 |
| stack of 10 boxes | 100 | 981 | 0 | off | yes | 1.3 s | - | - | 0 | 20.9 |
| stack of 10 boxes | 100 | 981 | 0.5 | on | yes | 1.3 s | - | - | 0 | 21.3 |
| stack of 10 boxes | 100 | 981 | 0.9 | on | yes | 1.3 s | - | - | 0 | 21.2 |
| heap of 60 balls | 1 | 9.81 | 0 | off | yes | 13.7 s | 1.00 | 1.000 | 0 | 104.4 |
| heap of 60 balls | 1 | 9.81 | 0.5 | on | yes | 12.5 s | 1.00 | 1.000 | 411 | 110.1 |
| heap of 60 balls | 1 | 9.81 | 0.9 | on | yes | 15.9 s | 1.00 | 1.000 | 798 | 81.6 |
| heap of 60 balls | 1 | 9.81 | 1 | on | yes | 17.5 s | 1.00 | 1.000 | 1170 | 51.1 |
| heap of 60 balls | 100 | 981 | 0 | off | yes | 6.2 s | 1.00 | 1.000 | 0 | 25.9 |
| heap of 60 balls | 100 | 981 | 0.5 | on | yes | 7.3 s | 1.00 | 1.000 | 418 | 33.8 |
| heap of 60 balls | 100 | 981 | 0.9 | on | yes | 8.0 s | 1.00 | 1.000 | 754 | 28.8 |
| heap of 60 balls | 100 | 981 | 1 | on | yes | 9.0 s | 1.00 | 1.000 | 1133 | 23.2 |

