Sets the distance from the camera that is in focus.

## Parameters

- `dof`: a depth-of-field effect made by `CreateDepthOfField`.
- `distance#`: the distance in world units along the camera's view. It must be more than 0. It starts at 10.

## Things to know

- A value of 0 or less, or NaN, stops the program with `DepthOfFieldFocus: value must be more than 0`. Infinity stops it with `DepthOfFieldFocus: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a depth of field`.

## See also

- `CreateDepthOfField`
- `DepthOfFieldRange`
- `DepthOfFieldRadius`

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
For i = 0 To 11
	lamp = CreateSphere(12)
	ScaleEntity lamp, 0.4, 0.4, 0.4
	PositionEntity lamp, (i Mod 2) * 5 - 2.5, 2.5, (i / 2) * 3
	EntityColor lamp, 255,220,140
	EntityFX lamp, 1
Next
dof = CreateDepthOfField()
DepthOfFieldRange dof, 3
AddCameraEffect cam, dof
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 10 + 7 * Sin(t * 90)
	DepthOfFieldFocus dof, v   ; the sharp spot moves away and back
	RenderWorld
	Text 10, 10, "Focus at " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
