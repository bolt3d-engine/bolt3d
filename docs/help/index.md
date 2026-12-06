# Bolt help

Welcome to Bolt. This is the help library of the Bolt editor. Pick a command or a keyword in your program and press F1 to read about it here, or search the library from the help pane.

## Where to start

- [Examples and demos](examples.md): programs to open and run, each with a line about what it shows.

## Tutorials

Six short tutorials for beginners. Each builds a small program in a few steps, and the finished program is in the examples pane.

- [A first window](tutorials/01-first-window.md): `Graphics`, `Print`, `WaitKey`.
- [Drawing](tutorials/02-drawing.md): `Cls`, `Color`, `Rect`, `Oval`, `Line`, `Flip`.
- [Input](tutorials/03-input.md): `KeyDown`, `MouseX`, `MouseY`, `MouseDown`.
- [Images](tutorials/04-images.md): `LoadImage`, `DrawImage`, `ImagesCollide`.
- [A first 3D scene](tutorials/05-first-3d.md): `CreateCamera`, `CreateLight`, `CreateCube`, `TurnEntity`.
- [Shadows](tutorials/06-shadows.md): `LightShadows` and a floor.

## The language

Short pages on how the Blitz language works in Bolt, each with small programs you can run.

- [Variables and constants](language/variables.md): names, types, `Global`, `Local`, `Const`, `True`, `False`, `Pi`, `Int`, `Float`, `Str`.
- [Operators](language/operators.md): arithmetic, comparisons, `And`, `Or`, `Xor`, `Not`, the shifts, `Abs`, `Sgn`.
- [If and Select](language/conditions.md): choosing what to do.
- [Loops](language/loops.md): `For`, `While`, `Repeat` and `Exit`.
- [Functions](language/functions.md): `Function`, `Return` and what a function can see.
- [Type and objects](language/types.md): `Type`, `Field`, `New`, `Delete`, `Each`, `First`, `Last`, `Before`, `After`, `Insert`, `Handle`.
- [Arrays](language/arrays.md): `Dim` and arrays with a fixed size.
- [Data, Read and Restore](language/data.md): values kept inside the program.
- [Include](language/include.md): a program in several files.
- [Goto and Gosub](language/goto.md): jumps and subroutines.

## Bolt's own commands

Bolt adds 53 commands that Blitz3D does not have. A program that uses them does not run on real Blitz3D. Every other command has a page made from its signature and its category: press F1 on it in your program, or search for it.

### Camera effects

Effects that work on the picture a camera has drawn: glow, blur, depth of field, colour filter, wobble, god rays, edge smoothing, and effects you write yourself.

- [AddCameraEffect](command:AddCameraEffect): Attaches a camera effect to a camera, so that the effect works on the picture the camera draws.
- [BlurRadius](command:BlurRadius): Sets how strongly a blur effect blurs the picture.
- [ColorFilterBrightness](command:ColorFilterBrightness): Sets what the picture's colours are multiplied by first, which makes the picture brighter or darker.
- [ColorFilterContrast](command:ColorFilterContrast): Sets how far the picture's colours are pushed away from middle grey.
- [ColorFilterSaturation](command:ColorFilterSaturation): Sets how colourful the picture is.
- [ColorFilterTint](command:ColorFilterTint): Sets the colour that the whole picture is multiplied by, last of all the filter's steps.
- [CreateBlur](command:CreateBlur): Makes a blur effect, which blurs the whole picture.
- [CreateColorFilter](command:CreateColorFilter): Makes a colour filter effect, which changes the colours of the whole picture: brighter or darker, flatter or harsher, paler or more vivid, or tinted.
- [CreateDepthOfField](command:CreateDepthOfField): Makes a depth-of-field effect: what is near the focus distance stays sharp, and what is further in front or behind is blurred, as in a photograph.
- [CreateEdgeSmoothing](command:CreateEdgeSmoothing): Makes an edge-smoothing effect, which smooths jagged edges in the finished picture.
- [CreateGlow](command:CreateGlow): Makes a glow effect: the bright parts of the picture are blurred and added back, so they seem to shine.
- [CreateGodRays](command:CreateGodRays): Makes a god-rays effect: light seems to stream from a light through gaps in what stands in front of it.
- [CreateWobble](command:CreateWobble): Makes a wobble effect: the picture wavers as if you saw it through water or a heat haze, and the waver changes with time.
- [DepthOfFieldFocus](command:DepthOfFieldFocus): Sets the distance from the camera that is in focus.
- [DepthOfFieldRadius](command:DepthOfFieldRadius): Sets how strong the blur is for what is fully out of focus.
- [DepthOfFieldRange](command:DepthOfFieldRange): Sets how far from the focus distance things stay sharp.
- [EffectColor](command:EffectColor): Sets a colour parameter of an effect you loaded with `LoadEffect`: a `vec3` uniform in the file, or a `vec4` one with an alpha of 1.
- [EffectEnable](command:EffectEnable): Switches an effect on or off on every camera it is on.
- [EffectFloat](command:EffectFloat): Sets a number parameter of an effect you loaded with `LoadEffect`.
- [EffectTexture](command:EffectTexture): Gives an effect you loaded with `LoadEffect` a texture for one of its `sampler2D` parameters.
- [EffectVector](command:EffectVector): Sets a vector parameter of an effect you loaded with `LoadEffect`: a `vec2`, `vec3` or `vec4` uniform in the file.
- [FreeEffect](command:FreeEffect): Takes an effect off every camera it is on and frees it.
- [GlowRadius](command:GlowRadius): Sets how far the glow reaches around a bright part.
- [GlowStrength](command:GlowStrength): Sets how much of the glow is added back to the picture.
- [GlowThreshold](command:GlowThreshold): Sets how bright a part of the picture must be to glow.
- [GodRaysLength](command:GodRaysLength): Sets how far the rays reach from the light.
- [GodRaysLight](command:GodRaysLight): Says which light a god-rays effect streams from.
- [GodRaysStrength](command:GodRaysStrength): Sets how much of the sky's light the rays add to the picture.
- [LoadEffect](command:LoadEffect): Loads a camera effect that you wrote yourself, as a GLSL file.
- [RemoveCameraEffect](command:RemoveCameraEffect): Takes an effect off one camera.
- [WobbleSpeed](command:WobbleSpeed): Sets how fast a wobble effect moves.
- [WobbleStrength](command:WobbleStrength): Sets how far a wobble effect shifts the picture at most.
- [WobbleTexture](command:WobbleTexture): Gives a wobble effect a picture of your own to say how each part of the screen shifts, in place of its own waves.

### Shadow

Shadows led by the light, and what casts and receives them.

- [EntityCastShadows](command:EntityCastShadows): Says whether an entity casts shadows from the lights that cast them (see `LightShadows`).
- [EntityReceiveShadows](command:EntityReceiveShadows): Says whether an entity is darkened by the shadows of the lights that cast them (see `LightShadows`).
- [LightShadowDistance](command:LightShadowDistance): Sets how far from the camera a directional light's shadows are drawn.
- [LightShadows](command:LightShadows): Switches shadows on or off for a light.
- [LightShadowSize](command:LightShadowSize): Sets how big a light's shadow maps are.
- [LightShadowSoftness](command:LightShadowSoftness): Sets how soft the edges of a light's shadows are.

### Surface

What a texture does on a surface, and plants that sway.

- [EntitySway](command:EntitySway): Makes a model sway in the wind, for plants, with no animation data.
- [TextureDistortion](command:TextureDistortion): Sets how far a distortion texture moves the layers that are placed by screen position.
- [TextureFresnel](command:TextureFresnel): Makes a texture's strength depend on the viewing angle, as a reflection on water or glass does: weak when you look straight at the surface and strong when you look along it.
- [TextureRole](command:TextureRole): Says what a texture does on the surfaces it is on: it can give colour, as every texture does in Blitz3D, or it can bend the light, shine, or distort.

### Render

Lighting, drawing into textures and clipping for mirrors and water.

- [CameraClipPlane](command:CameraClipPlane): Makes a camera draw nothing below a plane.
- [LightingMode](command:LightingMode): Chooses how the world is lit: per vertex, as Blitz3D does it, or per pixel, which is smoother.
- [RenderCamera](command:RenderCamera): Draws what a camera sees into a texture, now.
- [SceneTexture](command:SceneTexture): Gives you a texture that always shows the picture behind the surface being drawn.

### Placement

Placing entities and seeing from them: mirrors, cube maps and many copies of one mesh.

- [CopyEntityInstance](command:CopyEntityInstance): Makes a copy of an entity that shares the original's mesh, so that hundreds of copies draw as cheaply as one.
- [MirrorEntity](command:MirrorEntity): Places an entity at the mirror image of another entity.
- [RenderCubeMap](command:RenderCubeMap): Draws the world around an entity into the six faces of a cube-map texture, once, now.

### Platform

Which system the program runs on.

- [IsLinux](command:IsLinux): Tells you whether the program is running on Linux.
- [IsMacOS](command:IsMacOS): Tells you whether the program is running on macOS.
- [IsWindows](command:IsWindows): Tells you whether the program is running on Windows.
