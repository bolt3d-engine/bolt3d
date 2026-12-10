Sets how far from the focus distance things stay sharp.

## Parameters

- `dof`: a depth-of-field effect made by `CreateDepthOfField`.
- `range#`: the half-width of the sharp band, in world units. It starts at 5.

## Things to know

- Things are sharp within the range of the focus distance, and fully blurred at twice the range from it.
- A negative value or NaN stops the program with `DepthOfFieldRange: value must be 0 or more`. Infinity stops it with `DepthOfFieldRange: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a depth of field`.

## See also

- `CreateDepthOfField`
- `DepthOfFieldFocus`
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
DepthOfFieldFocus dof, 9
AddCameraEffect cam, dof
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 3 + 2.5 * Sin(t * 90)
	DepthOfFieldRange dof, v   ; a narrow band, then a wide one
	RenderWorld
	Text 10, 10, "Sharp band " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
