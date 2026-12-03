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

### Not tried

- Bounce. Bepu has no restitution number; bounce comes from the contact spring. How well a 0..1 "bounce" maps onto
  it was not measured.
- Joints, hulls, compounds, more than 10 bodies, more than one thread for stepping.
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

