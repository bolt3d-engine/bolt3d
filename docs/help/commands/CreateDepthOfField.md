Makes a depth-of-field effect: what is near the focus distance stays sharp, and what is further in front or behind is blurred, as in a photograph.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Choose the sharp distance with `DepthOfFieldFocus`, how wide the sharp band is with `DepthOfFieldRange` and how strong the blur gets with `DepthOfFieldRadius`.
- Things are sharp within the range of the focus distance and fully blurred at twice the range from it, in front and behind.
- Where nothing was drawn, such as the sky, counts as far away.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.

## See also

- `DepthOfFieldFocus`
- `DepthOfFieldRange`
- `DepthOfFieldRadius`
- `CreateBlur`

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
DepthOfFieldRange dof, 3
AddCameraEffect cam, dof
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	RenderWorld
	Text 10, 10, "Sharp near 9 units, blurred nearer and further.  Esc: quit"
	Flip
Wend
End
```
