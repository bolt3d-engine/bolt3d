# Milestone 5: water, normal maps, shadows and post effects in the standard look

Date: 2026-12-03. Builds on Milestone 3 and its follow-ups (merged into `main` at `9ae95bf`).
Overall design: `2026-11-23-blitz-engine-design.md`. Things marked **(decided)** are the owner's;
**(my call)** are mine and open to correction.

## Intent

Blitz3D users were already bolting these things on with add-on libraries (FastExtension, AShadow): reflections and
refraction, bump mapping, shadows, glow and other full-screen effects. This milestone puts them into the engine itself:
into the one standard shader, switched on through new commands that read like the rest of the command set. **(decided)**

The earlier plan for this milestone, a separate "Modern look" with HDR rendering, is set aside; it stays a possible
later step.

## Goals

1. **Parts, not finished features (decided).** The user gets building blocks and assembles water, mirrors, glass,
   heat haze and underwater views from them. There is no ready-made water object.
2. **Normal and specular maps** on any surface.
3. **Shadows** from directional, spot and point lights, as shadow maps with soft edges. **(decided: no old
   techniques such as stencil volumes or projected blobs)**
4. **Post effects** attached to cameras: a built-in set with their own typed commands, and the user's own effects
   loaded from GLSL files with parameters set by name. **(decided)**
5. **The island demo (decided)** runs: one Blitz program that tours a tropical island and shows every part (section 7).
6. Each feature is in the engine's public C# API with documentation; the Blitz commands stay thin.

## Non-goals

HDR rendering, tone mapping and physically based materials; custom shaders on meshes (only post effects take user
GLSL); running programs written for FastExtension or AShadow, or copying their command names **(decided)**; new model
loaders (OBJ, glTF); ambient occlusion; the Linux and macOS passes themselves (but everything stays within what they
need, see Constraints).

## Anti-goals

- A program that uses none of the new commands must not change: same pictures, same numbers read back, same shader
  programs compiled. This is the first thing every task is checked against.
- No names in strings for anything the engine knows in advance: built-in effects, texture roles and shadow settings
  get real commands or numeric values in the style Blitz already uses. Strings appear only for the parameters of a
  user's own effect. **(decided)**
- No single switch that "makes it modern". Each part is switched on where the program wants it.

## Constraints

- OpenGL 3.3 core, kept within what GL ES 3.0 guarantees (16 texture units, no geometry or compute shaders, no
  `gl_ClipDistance`, no polygon mode).
- The display stays 8-bit RGBA and keeps its meaning: programs read it back, copy from it and draw 2D over it. Its
  alpha stays as defined today.
- Layering as before: the Draw layer gains general public features; scene logic lives in `Bolt.Scene`; `Bolt.Blitz`
  only resolves handles and converts units. No Blitz concept in `src/Bolt`.
- Expression trees stay the compiler's back end; new commands are ordinary entries in the command table.
- Nothing a program or a data file can do may crash the host, hang or allocate without bound. A user's GLSL file that
  does not compile is "not loaded", never an exception.
- Speed policy as before (no hard limits, measure and write down), with one exception named in section 6.

## Approaches considered

1. **Extend the one standard shader with switchable pieces (chosen; the owner asked for "into the standard shader").**
   Normal mapping, shadow receiving and the new texture roles are compiled in only for surfaces that use them. The
   scene is rendered aside into its own picture only when a camera has effects or a visible surface shows the scene
   behind it; otherwise drawing goes straight to the display as today.
2. **A second, modern shader beside the classic one.** Rejected: lights, fog, bones, morphing and blends would have to
   be kept in step in two places, and the owner asked for one.
3. **Always render through an intermediate picture.** Rejected: simpler code, but every existing program would move
   to a new path and the 8-bit results checked against real Blitz3D would be at risk.

## Design

Command names below are proposals. The plan's first task checks each against the Blitz3D command set, the identifiers
used in the bundled programs (`docs/reports/command-inventory.json` and a search of the corpus sources) and the
FastExtension and AShadow names, and renames where there is a clash. Shapes and meanings are the design.

### 1. Foundation (Draw and mesh layers)

General public additions, each usable from plain C#:

- **Depth textures**: a render target may have a depth texture instead of a depth renderbuffer, sampled plainly or
  with comparison.
- **Texture formats**: `TextureDesc` gains a format; RGBA8 stays the default. Only what this milestone needs is added
  (depth, and a single-channel or two-channel format if an effect needs one).
- **Render state**: polygon offset (for shadow maps) and a colour mask (depth-only passes).
- **Instanced drawing**: one draw call with per-instance world matrices.
- **A full-screen pass helper** in `Frame` for effects.
- **Shader source prelude**: the `#version` line and precision statements come from one place instead of four
  literals, so the later GL ES pass changes one spot. User effect files never contain a `#version` line.
- **Texture units**: one unit is freed for the shadow atlas. **(my call)** Cube-map layers are limited to 7 per
  surface (8 ordinary + 7 cube + 1 shadow = 16). A surface with 8 cube layers draws the first 7 and warns once in
  debug mode; documented as a difference.

### 2. Rendering a camera into a texture, and placing cameras

- **`RenderCamera camera, texture [, frame]`**: draws what that camera sees into the texture, now. It is independent
  of `RenderWorld` and of the display; the texture keeps its size and gets a depth buffer of its own for the duration.
  Any texture made by `CreateTexture` or loaded can be the target. The camera's viewport is taken relative to the
  texture's size. A surface that shows the target texture is skipped in that render (as cube-map rendering does now).
  **(my calls)** It works on a hidden camera, which is the way to keep a helper camera out of `RenderWorld`
  (`HideEntity`); the camera's own effects run; surfaces using `SceneTexture` are drawn; `CreateMirror` mirrors are
  not (as in cube-map renders). Drawing a program has done into the texture's buffer is uploaded first, and the
  buffer's own copy of the pixels is refreshed from the result when the program next reads or draws into it.
- **`RenderCubeMap entity, texture`** (what looks first, then where it goes, as `RenderCamera`): the command for the existing `World.RenderCubeMap`, six faces seen from the
  entity's position. (Promised for this milestone in the Milestone 3 design.)
- **`MirrorEntity entity, source, surface` (decided)**: places `entity` where the reflection of `source` in the
  plane of `surface` is. The plane is the surface entity's local XZ plane through its origin, as for `CreateMirror`
  and `CreatePlane`. The resulting transform is a true mirror image; a camera with a mirrored transform renders with
  reversed culling, as the existing mirrors do. Angles read back from a mirrored entity are whatever the mirrored
  matrix gives; documented. **(my call)** "Mirrored" is a mark that `MirrorEntity` sets on the entity and that
  `ScaleEntity` on it clears; it is not deduced from the sign of the scale, so a program that already scales a
  camera negatively renders as today.
- **`MoveEntity entity, x#, y#, z# [, origin]` (decided)**: the existing command gains an optional origin entity.
  Blitz3D's `MoveEntity` goes to the point (x, y, z) measured from the entity's own position along its own axes;
  with an origin, the point is measured from the origin entity's position along the origin's axes, in the world.
  As in Blitz3D's `MoveEntity`, scale is ignored (position and rotation only; unlike `TFormPoint`). Origin 0, or
  none, is the entity itself: four-argument calls behave exactly as before. The entity's rotation is left alone;
  `PointEntity` does the looking. No separate placing command exists.
- **`CameraClipPlane camera, surface`** (0 switches it off): the camera draws nothing on the far side of the surface
  entity's plane (below its local XZ plane). **(my call)** Done per pixel in the shader or by an oblique projection,
  whichever the builder finds exact at the water line; it must not need `gl_ClipDistance`.

Engine API: `Camera.RenderTo(texture, frame)`, `Entity.MirrorOf(source, plane)`, `Entity.Move(offset, origin)`,
`Camera.ClipPlane`.

### 3. Texture roles and coordinates

A texture layer can do more than add colour. **`TextureRole texture, role`**:

| Role | Meaning |
|---|---|
| 0 | Colour (default; today's behaviour, with `TextureBlend` as now) |
| 1 | Normal map: bends the surface normal used for lighting and for reflection lookups |
| 2 | Specular map: scales the brush's shininess per pixel |
| 3 | Distortion: a normal or noise texture that shifts where the screen-placed layers of the same surface are looked up |

- **Distortion** layers stack (their shifts add) and are moved with the existing `PositionTexture`, `ScaleTexture`
  and `RotateTexture`. `TextureDistortion texture, amount#` sets the strength.
- **Reflections need no role of their own.** A reflection is a colour layer: a flat texture placed by screen
  position (made with `MirrorEntity` and `RenderCamera`) or a cube map (the existing cube modes).
  **`TextureFresnel texture, facing#, power#`** makes any colour layer's strength follow the viewing angle: `facing`
  is its strength seen face-on, `power` how fast it rises towards grazing angles. Off by default (the layer is
  applied at full strength, as today).
- **Specular map trap**: a specular map has no effect while the surface's shininess is 0, which is the default; one
  debug warning says so.
- **Two kinds of bump mapping**: `TextureBlend` mode 4 (DOT3) stays as it is; the normal-map role is the one that
  responds to the scene's lights. Documented.
- **`TextureCoords`** gains two sources beside the two UV sets: **2 = screen position** (the layer lines up with
  what is on screen; used for reflections and the scene behind) and **3 = world position seen from above** (X and Z,
  scaled and moved by the texture's scale and position; used for caustics and cloud shadows). The texture's scale,
  position and rotation apply to both new sources as they do to UV sets. Today only the values 0 and 1 are
  documented; the name-clash task also searches the bundled programs for calls with other values.
- **`SceneTexture()`** returns a texture that always holds the picture behind the surface being drawn. Surfaces that
  use it are drawn after everything else in their camera pass, far to near, from one copy of the picture taken at
  that point; they do not see each other. Where the display cannot be copied cheaply the builder may use the scene
  picture of section 5. The program does not own this texture: freeing it is ignored, and drawing into it or
  rendering a camera into it is a runtime error.
- **Lighting**: a surface with a normal or specular map is lit per pixel with the same light formula as now; other
  surfaces keep the program's lighting mode. Tangents are computed in the pixel shader from the UV derivatives, so
  vertex data and loaders are unchanged. **(my call)**
- **`EntitySway entity, amount#, speed#` (my call; first to drop if time runs short)**: vertices move sideways with
  time in proportion to their height above the entity's origin, for plants.

Engine API: `TextureData.Role`, `.Distortion`, `.Fresnel`, a coordinate-source value, `World.SceneTexture`,
`Entity.Sway`.

### 4. Shadows

- **Technique**: shadow maps with filtered, soft edges. Directional lights use cascades so near and far both look
  right; spot lights use one map; point lights use six. All maps live in one atlas texture (one texture unit, no
  cube shadow sampler needed).
- **`LightShadows light, on` (decided: led by the light)**: with this on, every mesh casts and receives.
- **`EntityCastShadows entity, on`** and **`EntityReceiveShadows entity, on` (decided: separate opt-outs)**, both on
  by default. Each entity carries its own setting; children do not inherit it (as with `EntityFX`).
- **`LightShadowSize light, pixels`**, **`LightShadowSoftness light, amount#`** and
  **`LightShadowDistance light, distance#`** (how far from the camera a directional light's shadows are drawn; not
  the light's reach, which is `LightRange`). Sensible defaults, each settable alone.
- **What casts (my call)**: meshes, skinned and MD2 models in their current pose, terrain. A masked texture casts
  with its holes. Sprites and surfaces drawn with blending do not cast unless switched on per entity. Mirrors,
  planes and the sky (entities with `EntityOrder`) do not cast.
- **Lighting of receivers**: a light's shadow has to dim that light alone, so a surface that receives shadows is lit
  per pixel while any shadow-casting light reaches it. Turning shadows on therefore also smooths the lighting of the
  receivers; documented.
- **Budget (my call)**: one atlas of fixed size. Lights are served nearest to the camera first; a light that does
  not fit draws without shadows and warns once in debug mode. Shadow maps are made on demand by whatever is
  rendering (`RenderWorld`, `RenderCamera`, `RenderCubeMap`) and fitted to the camera being drawn, so a reflection
  rendered before `RenderWorld` has correct shadows on the first frame and split-screen cameras each get their own
  cascades. Maps that do not depend on the camera (spot and point lights) are reused until the next `RenderWorld`
  begins.
- **What receives (my call)**: meshes, models, terrain and planes. Sprites do not.

Engine API: `Light.CastsShadows`, `.ShadowSize`, `.ShadowSoftness`, `.ShadowDistance`, `Entity.CastsShadows`,
`.ReceivesShadows`.

### 5. Post effects

- An effect is an object. **`AddCameraEffect camera, effect`** attaches it; effects run in the order attached, after
  that camera's part of `RenderWorld`, inside the camera's viewport. **`RemoveCameraEffect`**, **`FreeEffect`**,
  **`EffectEnable effect, on`**. One effect may be attached to several cameras; freeing an effect detaches it
  everywhere. **(my call)**
- A camera with at least one enabled effect renders into a scene picture (8-bit colour plus a depth texture) seeded
  from the display, so cameras that do not clear keep what was there; the result is written back to the display. A
  camera without effects draws straight to the display as today. With `AntiAlias` on, the picture is resolved first.
- Effects keep the alpha of the picture unless an effect says otherwise.
- **Built-in effects (decided: typed commands, part of the engine)**:

| Effect | Create | Settings (one command each) |
|---|---|---|
| Glow / bloom | `CreateGlow()` | threshold, strength, radius |
| Blur | `CreateBlur()` | radius |
| Depth of field | `CreateDepthOfField()` | focus distance, range, radius |
| Colour filter | `CreateColorFilter()` | tint colour, brightness, contrast, saturation |
| Wobble | `CreateWobble()` | distortion texture, strength, speed |
| God rays | `CreateGodRays()` | light entity, strength, length |
| Edge smoothing (FXAA) | `CreateEdgeSmoothing()` | none |

  Setting commands are named after the effect, for example `GlowThreshold glow, 0.8`.
- **The user's own effects (decided: parameters by name)**: `LoadEffect(file$)` reads a GLSL file holding one function,
  `vec4 effect(vec2 uv)`. The engine supplies the version line and these inputs: the picture so far, its depth as a
  distance in world units, the picture's size in pixels, and the time in seconds. Parameters are set with
  `EffectFloat effect, name$, value#`, `EffectVector effect, name$, x#, y# [, z#, w#]`,
  `EffectColor effect, name$, r, g, b` and `EffectTexture effect, name$, texture`. A file that does not compile gives
  0 and, in debug mode, the compiler's message; a parameter name the shader does not have is ignored with one debug
  warning. These four commands are for loaded effects only: on a built-in effect they are a runtime error.
- **Wording**: these are always "camera effects" in commands, errors and documentation, to keep them apart from the
  surface flags of `EntityFX` and `BrushFX`. Edge smoothing is documented beside `AntiAlias` with when to use which
  (`AntiAlias` for geometry edges; edge smoothing for cut-out textures and edges made by effects).
- **Underwater (decided: assembled by the program)** is fog (exists), a colour filter and a wobble that the program
  switches on when its camera is below its water.

Engine API: `Camera.Effects` (an ordered list), `Effect` with one class per built-in effect and typed properties,
`CustomEffect.Load`.

### 6. Many copies of one mesh

The island needs hundreds of palms and weeds. **`CopyEntityInstance(entity [, parent])` (decided)** makes an
instance of an entity: a copy that shares the original's mesh and material and is drawn together with the other
instances of it in one call per camera pass.

- **Its own, per instance**: position, rotation, scale, parent, name, shown or hidden, and everything that is not
  drawing (collision type and radius, pick mode).
- **Shared by the original and all its instances**: the mesh and its surfaces, textures, colour, alpha,
  shininess, blend, effects flags, texture roles, sway, and whether they cast and receive shadows. Changing one of
  these on the original or on any instance changes all of them.
- Children are copied as instances too, as `CopyEntity` copies a hierarchy.
- **(my calls)** Instances drawn with blending still share the material but are drawn one by one, since they must
  be sorted. An animated source (bones or MD2) gives an ordinary `CopyEntity` copy, with one debug warning: each
  copy needs its own pose. Freeing the original keeps the instances alive (the shared parts live as long as any
  of them). `EntityClass` answers as for the original.
- Nothing is instanced unless the program calls this command, so existing programs draw exactly as before.

This is the one piece of speed work in the milestone.

### 7. The island demo (decided)

One Blitz program, `samples/blitz/island`, with a camera tour that can be stopped at any moment to fly freely:

1. **Cave**: dark water, flickering torches casting shadows, a glowing pile of gold with the Bolt logo.
2. **Bottle**: the cave seen through a half-empty rum bottle on a barrel; wet, dripping stones.
3. **Exit**: the bright opening, with glow and a brightness change as the eye adapts. The program animates the
   glow and the colour filter along the tour; nothing in the engine measures brightness.
4. **Palm forest**: flight downhill along the brook from the cave; weeds, trees, sun shadows, god rays.
5. **Shallows**: a broken wooden boat seen through the water.
6. **Dive**: caustics on the sand, weeds, stones, bubbles; fog, tint and wobble.
7. **Surface**: the whole island reflected in the sea.

With ambient sound (drips, brook, surf, wind). **(my call)**

**Assets (decided: from opengameart.org; converted by me with Blender)**:

- CC0 and CC-BY only, each recorded in a credits file with author, licence and source address. Nothing GPL or
  share-alike. **(my call)**
- Models are converted to `.b3d` by our own export script run in Blender without its window (`tools/BlenderExport`);
  Blender is not needed to build or run Bolt, only to re-convert. Each converted model is checked by loading it.
- The list of files to download, with sizes, goes to the owner for a yes before anything is fetched. Textures are
  kept to 1024 pixels or less where the look allows; the demo's assets should stay under about 40 MB. **(my call)**
- The Bolt logo on the gold is a simple emblem I draw as a texture and normal map; the owner can replace the file.
  **(my call)**

Beside the island, one short sample per part (`monitor`, `mirror`, `lake`, `bumps`, `shadows`, `effects`) serves as
the documentation example and as the pictures the tests guard.

### 8. Blitz layer and documentation

- **`LightingMode mode`** (0 per vertex, 1 per pixel): the switch from inside a program that the Milestone 2
  design promised for this milestone; the command-line option stays.
- Thin commands for everything above, with the usual checks (`Entity does not exist`, `Texture does not exist`, a
  new `Camera effect does not exist`) and clear runtime errors for out-of-range values.
- `docs/blitz-differences.md` gains a section "Commands Blitz3D does not have", the differences named above, and
  the rule that programs without these commands are unchanged. The README and `docs/bolt-cli.md` describe the parts
  with the short samples.
- The overall design's roadmap is updated: Milestone 5 is this; the HDR "Modern look" and custom mesh shaders move
  to "later".

### Checking

There is no real Blitz3D to compare with. Instead:

- **Unchanged programs**: every existing test, baseline picture and live comparison passes untouched, and a test
  asserts that a scene without the new features compiles no new shader program.
- **Own pictures**: each part gets small scene baselines (as Milestones 2 and 3 have), compared with a tolerance.
- **Numbers**: `MirrorEntity`, `MoveEntity` with an origin, clip planes, cascade splits and atlas placement are tested as maths.
- **Hostile input**: broken, huge or looping GLSL in `LoadEffect`, absurd map sizes and radii, textures freed while
  attached to an effect or used as a render target, a camera rendering into a texture it is looking at.
- **The owner's eye**: the island and the short samples are the acceptance test; a report `docs/reports/m5.md`
  records draw calls and frame times for each stop of the tour.

### Tracks

1. **Foundation**, alone first: section 1, `RenderCamera`, the scene picture, clip planes.
2. **Four tracks at once**: surfaces (section 3); shadows (section 4); effects (section 5); placement and speed
   (`MirrorEntity`, the origin of `MoveEntity`, `RenderCubeMap`, section 6).
3. **Content**: short samples; assets and conversion; the island with its tour, free flight and sound; report and
   documentation.

## Done when

- The island demo runs from start to finish, shows every shot of section 7, and can be flown freely.
- The six short samples run and their pictures are guarded by tests.
- All earlier tests, baselines and live comparisons pass unchanged; the build has no warnings.
- The commands are documented, and the report with measurements is written.

## Left to the builder

Exact GLSL; cascade count and split rule; filter kernels; atlas size and packing; how the clip plane is cut; how the
scene picture is seeded and copied; the instance buffer layout; the exact list of setting commands per effect; final
command names after the clash check; the tour's timing and camera path.
