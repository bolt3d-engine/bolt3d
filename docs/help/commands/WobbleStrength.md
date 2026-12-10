Sets how far a wobble effect shifts the picture at most.

## Parameters

- `wobble`: a wobble effect made by `CreateWobble`.
- `value#`: the largest shift, as a fraction of the display's width across and of its height down. It starts at 0.01. 0 means no shift.

## Things to know

- A negative value or NaN stops the program with `WobbleStrength: value must be 0 or more`. Infinity stops it with `WobbleStrength: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a wobble`.

## See also

- `CreateWobble`
- `WobbleSpeed`
- `WobbleTexture`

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
AddCameraEffect cam, wobble
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 0.01 + 0.01 * Sin(t * 90)
	WobbleStrength wobble, v
	RenderWorld
	Text 10, 10, "Strength " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
