Attaches a camera effect to a camera, so that the effect works on the picture the camera draws.

## Parameters

- `camera`: the camera that gets the effect.
- `effect`: the effect to attach. Make it with one of the `Create` commands for effects, or with `LoadEffect`.

## Things to know

- A camera's effects run in the order you attach them, each on the picture the one before left. Attach `CreateEdgeSmoothing` last.
- Attaching an effect to a camera it is already on does nothing.
- One effect may be on several cameras, for a split screen.
- Effects run after the camera's part of `RenderWorld`, and in `RenderCamera`. They do not run in `RenderCubeMap` or in the reflections of `CreateMirror`.
- A bad handle stops the program with `Entity does not exist`, `Entity is not a camera` or `Camera effect does not exist`.

## See also

- `RemoveCameraEffect`
- `EffectEnable`
- `FreeEffect`
- `CreateGlow`

## Example

```bb
cam = CreateCamera()
glow = CreateGlow()
AddCameraEffect cam, glow
```

The sample [effects.bb](example:effects.bb) attaches all seven built-in effects.
