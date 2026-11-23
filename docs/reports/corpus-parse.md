# Corpus parse report

"Loads and binds" means every statement parses and every name resolves, except field names after `\`, which are not checked yet (that needs typed builders).

Blitz3D commit `6beb288cb5962393684a59a4a44ac11524894939`; 347 `.bb` files.

- Files loaded directly: 328
- Files covered through the includes of a bound program (not loaded on their own): 19
- Files included by some other corpus file: 20
- Included files that no bound program reached, so loaded on their own: 1 (_release/samples/RobHutchinson/CraftFlare/start.bb)
- Failures: 3
- Total time (load + bind of all direct loads, after an untimed warm-up): 2.20 s

## Five slowest files

| File | Time (ms) | Size (bytes) |
|---|---:|---:|
| _release/Games/wing_ring/wing_ring.bb | 194 | 48968 |
| _release/Games/TunnelRun/tr.bb | 105 | 20257 |
| _release/Games/bb3d_asteroids/EdzUpAsteroids.bb | 87 | 22706 |
| _release/samples/RobHutchinson/SkyPlateau/SkyPlateau.bb | 75 | 18681 |
| _release/samples/RobHutchinson/BloxAndSpheres/blox&spheres.bb | 61 | 12989 |

## Remaining failures

### File Blitz3D itself would reject

- `_release/help/commands/3d_examples/LoadTerrain.bb: _release/help/commands/3d_examples/LoadTerrain.bb(2,1): Expecting end-of-file`  
  Help-file title, not code: line 1 "LoadTerrain Example" is a call; line 2 starts with "-----". parser.cpp parseStmtSeq stops at the "-" token and Parser::parse then reports exp("end-of-file"), same position (2,1).
- `_release/samples/RobHutchinson/CraftFlare/CraftFlare.bb: _release/samples/RobHutchinson/CraftFlare/CraftFlare.bb(98,25): Expecting identifier`  
  Line 98 "Function CreateNewFlame(object,...)": "Object" is a keyword token (toker.cpp alphaTokes["Object"]=OBJECT) and parseVarDecl calls parseIdent, which requires token IDENT, so Blitz3D reports "Expecting identifier" at the same place.
- `_release/samples/mak/anim/makbot/MAK-sfx.bb: _release/samples/mak/anim/makbot/MAK-sfx.bb(42,1): Function 'animateentity' not found`  
  Line 42 "AnimateEntity mak,1,.25": no such command in any rtSym in bbruntime and no userlib declaration anywhere in the tree (the Blitz3D command is Animate); CallNode::semant gives "Function 'animateentity' not found".

## Known limits

What this front end does not check yet, so a program that "loads and binds" may still be one Blitz3D rejects:

- Field names (`p\nosuch`) are not checked against the type's fields; that needs typed builders.
- A `Dim` whose name collides with a variable, constant or function of the same name is not detected (Blitz3D: "Duplicate identifier").
- An untagged `Const` takes its type from a literal value only; any other value (`Const B = A * 2`) is taken as an int until builders are typed.
- "Array not found in main program" is not enforced: a `Dim` inside a function declares the array even when the main program never dimensioned it.
- Nesting is limited by the stack and reported as a compile error ("Expression too complex", "Statements nested too deeply") instead of crashing. Measured in a Debug build: about 400 nested parentheses or 1,150 nested blocks on the test runner's thread; 350 and 750 on a thread with a 1 MB stack.
