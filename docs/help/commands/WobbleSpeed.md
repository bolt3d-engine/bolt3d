Sets how fast a wobble effect moves.

## Parameters

- `wobble`: a wobble effect made by `CreateWobble`.
- `value#`: the speed. It starts at 1. 0 makes the wobble stand still. A negative speed moves it the other way.

## Things to know

- The wobble takes its time from `MilliSecs` at each `RenderWorld`. A program that wants it still, for a screenshot, sets the speed to 0.
- NaN or infinity stops the program with `WobbleSpeed: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a wobble`.

## See also

- `CreateWobble`
- `WobbleStrength`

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
still = 0
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	If KeyHit(57) Then still = 1 - still : WobbleSpeed wobble, 1 - still
	RenderWorld
	Text 10, 10, "Space: stand still or move (still = " + still + ").  Esc: quit"
	Flip
Wend
End
```
