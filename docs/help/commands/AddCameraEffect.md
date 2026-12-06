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

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 1.5, -6
CameraClsColor cam, 20,25,50
ground = CreatePlane()
floorTex = LoadTexture("../media/checker.png")
ScaleTexture floorTex, 8, 8
EntityTexture ground, floorTex
For i = 0 To 9
	lamp = CreateSphere(12)
	ScaleEntity lamp, 0.4, 0.4, 0.4
	PositionEntity lamp, (i Mod 2) * 5 - 2.5, 2.5, (i / 2) * 3
	EntityColor lamp, 255,220,140
	EntityFX lamp, 1
Next
glow = CreateGlow()
edge = CreateEdgeSmoothing()
AddCameraEffect cam, glow
AddCameraEffect cam, edge   ; last, so it smooths what the glow made
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	RenderWorld
	Text 10, 10, "Glow, then edge smoothing.  Esc: quit"
	Flip
Wend
End
```
