Makes a wobble effect: the picture wavers as if you saw it through water or a heat haze, and the waver changes with time.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Set how far the picture shifts with `WobbleStrength`, how fast the waves move with `WobbleSpeed`, and, if you want your own pattern, the pattern with `WobbleTexture`.
- The waves follow the program's clock, the `MilliSecs` value at each `RenderWorld`. Set `WobbleSpeed` to 0 for a still picture.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.
- An underwater view is a wobble, a colour filter and fog, switched on with `EffectEnable` while the camera is below the water.

## See also

- `WobbleStrength`
- `WobbleSpeed`
- `WobbleTexture`
- `EffectEnable`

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
wobble = CreateWobble()
WobbleStrength wobble, 0.004
AddCameraEffect cam, wobble
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	RenderWorld
	Text 10, 10, "The picture wavers.  Esc: quit"
	Flip
Wend
End
```
