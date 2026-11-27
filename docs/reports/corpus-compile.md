# Corpus compile report

"Compiles" means `BlitzProgram.Load` succeeds: every file parses and binds, every statement's expression tree is built, the storage types are emitted and the main program and every function are compiled to delegates. Nothing is run; commands without an implementation compile to a call that fails at run time. Times are indicative only: they are measured during a parallel test run, so they vary from run to run.

Blitz3D commit `6beb288cb5962393684a59a4a44ac11524894939`; 347 `.bb` files.

- Programs compiled: 325 of 328 loaded directly (19 more files compiled as Includes of those programs)
- Failures: 3
- Total compile time (all direct loads, after an untimed warm-up): 2.97 s

## Ten slowest programs

| File | Time (ms) | Size (bytes) |
|---|---:|---:|
| _release/Games/wing_ring/wing_ring.bb | 282 | 48968 |
| _release/Games/TunnelRun/tr.bb | 162 | 20257 |
| _release/samples/RobHutchinson/SkyPlateau/SkyPlateau.bb | 125 | 18681 |
| _release/Games/bb3d_asteroids/EdzUpAsteroids.bb | 69 | 22706 |
| _release/samples/RobHutchinson/WingPilot/WingPilotV0_01.bb | 62 | 18994 |
| _release/samples/mak/insectoids/insectoids.bb | 59 | 12390 |
| _release/samples/RobHutchinson/BloxAndSpheres/blox&spheres.bb | 57 | 12989 |
| _release/samples/mak/castle/castle.bb | 53 | 10044 |
| _release/samples/AGore/BirdDemo/BirdDemo.bb | 47 | 3039 |
| _release/samples/Richard_Betson/orbit_nebula_source/orbit.bb | 45 | 11666 |

## Bodies over 2,000 statements

Statements are counted with the ones nested in blocks; a function's statements do not count for the main program.

None. The five largest bodies:

| File | Body | Statements |
|---|---|---:|
| _release/samples/RobHutchinson/SkyPlateau/SkyPlateau.bb | (main program) | 315 |
| _release/Games/TunnelRun/tr.bb | (main program) | 303 |
| _release/Games/wing_ring/wing_ring.bb | createentities | 278 |
| _release/Games/wing_ring/wing_ring.bb | (main program) | 260 |
| _release/Games/wing_ring/wing_ring.bb | points | 241 |

## Failures

- `_release/help/commands/3d_examples/LoadTerrain.bb: _release/help/commands/3d_examples/LoadTerrain.bb(2,1): Expecting end-of-file`  
  (b) Help-file title, not code: line 1 "LoadTerrain Example" is a call; line 2 starts with "-----". parser.cpp parseStmtSeq stops at the "-" token and Parser::parse then reports exp("end-of-file"), same position (2,1). Confirmed: Blitz3D 1.98 "blitzcc -c" gives "LoadTerrain.bb":2:1: Expecting end-of-file.
- `_release/samples/RobHutchinson/CraftFlare/CraftFlare.bb: _release/samples/RobHutchinson/CraftFlare/CraftFlare.bb(98,25): Expecting identifier`  
  (b) Line 98 "Function CreateNewFlame(object,...)": "Object" is a keyword token (toker.cpp alphaTokes["Object"]=OBJECT) and parseVarDecl calls parseIdent, which requires token IDENT, so Blitz3D reports "Expecting identifier" at the same place. Confirmed: Blitz3D 1.98 "blitzcc -c" gives "CraftFlare.bb":98:25: Expecting identifier.
- `_release/samples/mak/anim/makbot/MAK-sfx.bb: _release/samples/mak/anim/makbot/MAK-sfx.bb(42,1): Function 'animateentity' not found`  
  (b) Line 42 "AnimateEntity mak,1,.25": no such command in any rtSym in bbruntime and no userlib declaration anywhere in the tree (the Blitz3D command is Animate); CallNode::semant gives "Function 'animateentity' not found". Confirmed: Blitz3D 1.98 "blitzcc -c" gives "MAK-sfx.bb":42:1: Function 'animateentity' not found.
