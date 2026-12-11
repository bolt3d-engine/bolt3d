# Milestone 5: command names checked

Date: 2026-12-03 (task F0). Every command name the Milestone 5 design proposes
(`docs/superpowers/specs/2026-12-03-m5-effects-design.md`), checked three ways:

1. **Blitz3D**: is the name in Blitz3D's command table (`src/Bolt.Blitz/Commands/blitz3d-commands.txt`, 536 commands)?
2. **Bundled programs**: is the name used by a program bundled with Blitz3D (commit
   `6beb288cb5962393684a59a4a44ac11524894939`)? Checked in `docs/reports/command-inventory.json` (every command the
   programs call) and by a whole-word, case-insensitive search of every `*.bb` file under `_release` (any use: a
   function, array, type, label, variable, field or a word in a comment).
3. **FastExtension and AShadow**: is it one of their names, as known from the design research
   (`InitExt`, `RenderPostprocess`, `FE_GLOW`, `FE_DOF`, `CreateShadow`, `CreateShadowCaster`, `UpdateShadows`,
   `RenderToCubemap`, `RenderGroup`, `ALoadAnimMesh`, `ALoadMD2`, `ALoadTerrain`)? The design's non-goals forbid copying
   their names. The names of OpenB3D and Xors3D from the same research are listed where they come close.

The checks that can run again are tests: `tests/Bolt.Blitz.Tests/Commands/ExtensionCommandTests.cs` asserts, for every
command implemented as an extension command, that it is not a Blitz3D command, that no bundled program calls a command
of that name (the inventory), and that no bundled program declares a function, array, type or label of that name (a
scan of the cached corpus; skipped with the reason when the corpus is not cached).

## Result

**No name clashes.** Every proposed name stays as the final name. `MoveEntity` and `TextureCoords` are Blitz3D's own
commands, which the design extends on purpose; they are listed for completeness.

| Proposed name | Blitz3D table | Bundled programs | FastExtension / AShadow | Final name |
|---|---|---|---|---|
| `RenderCamera` | no | no | no (FastExtension has `RenderPostprocess`, `RenderToCubemap`, `RenderGroup`) | `RenderCamera` |
| `RenderCubeMap` | no | no | no (FastExtension's is `RenderToCubemap`) | `RenderCubeMap` |
| `MirrorEntity` | no | no | no | `MirrorEntity` |
| `MoveEntity` (optional origin added) | yes, Blitz3D's own (extended, not new) | called as Blitz3D's command | no | `MoveEntity` |
| `CameraClipPlane` | no | no | no | `CameraClipPlane` |
| `TextureRole` | no | no | no | `TextureRole` |
| `TextureDistortion` | no | no | no | `TextureDistortion` |
| `TextureFresnel` | no | no | no | `TextureFresnel` |
| `TextureCoords` (values 2 and 3 added) | yes, Blitz3D's own (extended, not new) | called as Blitz3D's command, see below | no | `TextureCoords` |
| `SceneTexture` | no | no | no | `SceneTexture` |
| `EntitySway` | no | no | no | `EntitySway` |
| `LightShadows` | no | no | no (AShadow: `CreateShadow`, `CreateShadowCaster`, `UpdateShadows`) | `LightShadows` |
| `EntityCastShadows` | no | no | no (Xors3D has `xEntityCastShadows`, with its `x` prefix) | `EntityCastShadows` |
| `EntityReceiveShadows` | no | no | no (Xors3D has `xEntityReceiveShadows`, with its `x` prefix) | `EntityReceiveShadows` |
| `LightShadowSize` | no | no | no | `LightShadowSize` |
| `LightShadowSoftness` | no | no | no | `LightShadowSoftness` |
| `LightShadowDistance` | no | no | no | `LightShadowDistance` |
| `AddCameraEffect` | no | no | no | `AddCameraEffect` |
| `RemoveCameraEffect` | no | no | no | `RemoveCameraEffect` |
| `FreeEffect` | no | no | no | `FreeEffect` |
| `EffectEnable` | no | no | no | `EffectEnable` |
| `CreateGlow` | no | no (TunnelRun has a field `glow`; fields have their own names) | no (FastExtension has the flag `FE_GLOW`) | `CreateGlow` |
| `CreateBlur` | no | no (one comment "Motion Blur") | no | `CreateBlur` |
| `CreateDepthOfField` | no | no | no (FastExtension has the flag `FE_DOF`) | `CreateDepthOfField` |
| `CreateColorFilter` | no (Blitz3D has `TextureFilter`, `ClearTextureFilters`, `TFormFilter`: different names) | no | no | `CreateColorFilter` |
| `CreateWobble` | no | no (one comment "craft wobble"; the variable is `craftWobble`) | no | `CreateWobble` |
| `CreateGodRays` | no | no | no | `CreateGodRays` |
| `CreateEdgeSmoothing` | no | no | no | `CreateEdgeSmoothing` |
| `GlowThreshold` (the design's example of a setting command) | no | no | no | `GlowThreshold` |
| `LoadEffect` | no | no | no (Xors3D has `xLoadPostEffect`, `xLoadFXFile`) | `LoadEffect` |
| `EffectFloat` | no | no | no | `EffectFloat` |
| `EffectVector` | no | no | no | `EffectVector` |
| `EffectColor` | no | no | no | `EffectColor` |
| `EffectTexture` | no | no | no | `EffectTexture` |
| `CopyEntityInstance` | no | no | no | `CopyEntityInstance` |
| `LightingMode` | no | no | no | `LightingMode` |

The design leaves the exact setting commands of each built-in effect to the builder. Every name starting with `Glow`,
`Blur`, `DepthOfField`, `ColorFilter`, `Wobble`, `GodRays` or `EdgeSmoothing` was searched for as well: none is in the
Blitz3D table, and the bundled programs have only the TunnelRun field and the two comments named above. The tracks
that add those commands are checked again by `ExtensionCommandTests` as they are implemented.

## `TextureCoords` with values other than 0 and 1

The design gives `TextureCoords` two new sources, 2 (screen position) and 3 (world position seen from above). A
bundled program that already passed 2 or 3 would change its picture. Every `TextureCoords` call in the bundled `*.bb`
files:

| File | Line | Call |
|---|---:|---|
| `samples/birdie/Brush Tiles/tt.bb` | 128 | `TextureCoords Tile_mask,1` |
| `samples/birdie/Brush Tiles/tt.bb` | 131 | `TextureCoords Lightmap,1` |
| `samples/birdie/Terrain Tiling/tt.bb` | 46 | `TextureCoords tex1,1` |
| `samples/birdie/Terrain Tiling/tt.bb` | 49 | `TextureCoords tex2,1` |
| `samples/halo/Lightmap/lightmap.bb` | 50 | `TextureCoords texture,1` |

(`help/commands/3d_examples/TextureCoords.bb` names the command only in its title comment.) **No bundled program calls
`TextureCoords` with a value other than 0 or 1**, so the two new values change no bundled program.

## Added later: platform commands

`IsWindows()`, `IsLinux()` and `IsMacOS()` (owner's request, 2026-12-04) each give 1 or 0 for the system the program
runs on. None is a Blitz3D command, none is used as a name in the bundled programs (checked by the same tests and a
search of the corpus sources), and none is a FastExtension or AShadow name.

`GetCameraZoom` (decision 2 of [`m5.md`](m5.md), 2026-12-11) reads a camera's zoom. Checked the same three ways: it
is not in Blitz3D's table (which has only `CameraZoom`); no bundled program calls it (the inventory has only
`camerazoom`) and a whole-word, case-insensitive search of every `*.bb` file under `_release` of the cached corpus
finds it nowhere (the only word containing `CameraZoom` there is `CameraZoom` itself); it is not a FastExtension or
AShadow name. It is declared in `CameraCommands`, not in an extension class, so `ExtensionCommandTests` does not scan
for it; `BuiltInSignatureTests` lists it as Bolt's own, as it does `CollisionForce`. The name stays.
