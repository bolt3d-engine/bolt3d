# Corpus parse report

"Loads and binds" means every statement parses and every name resolves. Field names after `\` and the cast of an untagged `Const` are checked when the expression trees are built, which `corpus-compile.md` covers. Times are indicative only: they are measured during a parallel test run, so they vary from run to run.

Blitz3D commit `6beb288cb5962393684a59a4a44ac11524894939`; 347 `.bb` files.

- Files loaded directly: 328
- Files covered through the includes of a bound program (not loaded on their own): 19
- Files included by some other corpus file: 20
- Included files that no bound program reached, so loaded on their own: 1 (_release/samples/RobHutchinson/CraftFlare/start.bb)
- Failures: 3
- Total time (load + bind of all direct loads, after an untimed warm-up): 3.31 s

## Five slowest files

| File | Time (ms) | Size (bytes) |
|---|---:|---:|
| _release/Games/wing_ring/wing_ring.bb | 348 | 48968 |
| _release/Games/TunnelRun/tr.bb | 242 | 20257 |
| _release/samples/Richard_Betson/Power_fountain_b/power_fountian_b.bb | 179 | 5238 |
| _release/samples/mak/driver/driver.bb | 133 | 3067 |
| _release/samples/RobHutchinson/WingPilot/WingPilotV0_01.bb | 132 | 18994 |

## Remaining failures

### File Blitz3D itself would reject

- `_release/help/commands/3d_examples/LoadTerrain.bb: _release/help/commands/3d_examples/LoadTerrain.bb(2,1): Expecting end-of-file`  
  Help-file title, not code: line 1 "LoadTerrain Example" is a call; line 2 starts with "-----". parser.cpp parseStmtSeq stops at the "-" token and Parser::parse then reports exp("end-of-file"), same position (2,1). Confirmed: Blitz3D 1.98 "blitzcc -c" gives "LoadTerrain.bb":2:1: Expecting end-of-file.
- `_release/samples/RobHutchinson/CraftFlare/CraftFlare.bb: _release/samples/RobHutchinson/CraftFlare/CraftFlare.bb(98,25): Expecting identifier`  
  Line 98 "Function CreateNewFlame(object,...)": "Object" is a keyword token (toker.cpp alphaTokes["Object"]=OBJECT) and parseVarDecl calls parseIdent, which requires token IDENT, so Blitz3D reports "Expecting identifier" at the same place. Confirmed: Blitz3D 1.98 "blitzcc -c" gives "CraftFlare.bb":98:25: Expecting identifier.
- `_release/samples/mak/anim/makbot/MAK-sfx.bb: _release/samples/mak/anim/makbot/MAK-sfx.bb(42,1): Function 'animateentity' not found`  
  Line 42 "AnimateEntity mak,1,.25": no such command in any rtSym in bbruntime and no userlib declaration anywhere in the tree (the Blitz3D command is Animate); CallNode::semant gives "Function 'animateentity' not found". Confirmed: Blitz3D 1.98 "blitzcc -c" gives "MAK-sfx.bb":42:1: Function 'animateentity' not found.

## Known limits

What loading and binding alone does not check, so a program that "loads and binds" may still be one Blitz3D rejects:

- Field names (`p\nosuch`) and the value of an untagged `Const` (an int whatever its value, as in Blitz3D: `Const ratio = 3.5` is 4) are checked only when the trees are built (the compile test).
- Nesting is limited by the stack and reported as a compile error ("Expression too complex", "Statements nested too deeply") instead of crashing. Measured in a Debug build: about 400 nested parentheses or 1,150 nested blocks on the test runner's thread; 350 and 750 on a thread with a 1 MB stack.
