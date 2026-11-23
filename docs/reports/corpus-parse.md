# Corpus parse report

Blitz3D commit `6beb288cb5962393684a59a4a44ac11524894939`; 347 `.bb` files.

- Files loaded directly: 328
- Files covered through the includes of a bound program (not loaded on their own): 19
- Files included by some other corpus file: 20
- Included files that no bound program reached, so loaded on their own: 1 (_release/samples/RobHutchinson/CraftFlare/start.bb)
- Failures: 3
- Total time (load + bind of all direct loads): 2.94 s

## Five slowest files

| File | Time (ms) | Size (bytes) |
|---|---:|---:|
| _release/Games/wing_ring/wing_ring.bb | 582 | 48968 |
| _release/Games/TunnelRun/tr.bb | 248 | 20257 |
| _release/Games/bb3d_asteroids/EdzUpAsteroids.bb | 172 | 22706 |
| _release/samples/si/matrix/example.bb | 68 | 1424 |
| _release/samples/Hi-Toro/Death Island/deathisland.bb | 61 | 10244 |

## Remaining failures

### File Blitz3D itself would reject

- `_release/help/commands/3d_examples/LoadTerrain.bb: _release/help/commands/3d_examples/LoadTerrain.bb(2,1): Expecting end-of-file`  
  Help-file title, not code: line 1 "LoadTerrain Example" is a call; line 2 starts with "-----". parser.cpp parseStmtSeq stops at the "-" token and Parser::parse then reports exp("end-of-file"), same position (2,1).
- `_release/samples/RobHutchinson/CraftFlare/CraftFlare.bb: _release/samples/RobHutchinson/CraftFlare/CraftFlare.bb(98,25): Expecting ')'`  
  Line 98 "Function CreateNewFlame(object,...)": "Object" is a keyword token (toker.cpp alphaTokes["Object"]=OBJECT) and parseVarDecl calls parseIdent, which requires token IDENT, so Blitz3D reports "Expecting identifier".
- `_release/samples/mak/anim/makbot/MAK-sfx.bb: _release/samples/mak/anim/makbot/MAK-sfx.bb(42,1): Function 'animateentity' not found`  
  Line 42 "AnimateEntity mak,1,.25": no such command in any rtSym in bbruntime and no userlib declaration anywhere in the tree (the Blitz3D command is Animate); CallNode::semant gives "Function 'animateentity' not found".

