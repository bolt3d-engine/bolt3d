Returns the z part of the normal at the point where the last pick hit: the direction the surface faces, as a vector of length 1.

## Returns

The z part of the normal, from -1 to 1, in world space. After a miss it keeps the value of the last hit, and before any pick it is 0.

## Things to know

- Read it right after `CameraPick`, `LinePick` or `EntityPick`, and only after a hit.
- A cube face that faces a camera looking along +z gives a normal of 0, 0, -1, so this part is -1.
- `PickedNX`, `PickedNY` and `PickedNZ` give the normal. `PickedX`, `PickedY` and `PickedZ` give the point.

## See also

- `PickedX`
- `PickedEntity`
- `CameraPick`
- `LinePick`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 1, -12
RotateEntity cam, 0, 14, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

cube = CreateCube()
PositionEntity cube, -3, 0, 0
EntityColor cube, 200, 80, 60
EntityPickMode cube, 2

ball = CreateSphere(16)
PositionEntity ball, 3, 0, 0
EntityColor ball, 80, 130, 200
EntityPickMode ball, 1

mark = CreateSphere(8)
ScaleEntity mark, 0.15, 0.15, 0.15
EntityColor mark, 255, 230, 0
EntityOrder mark, -1

tip = CreateSphere(8)
ScaleEntity tip, 0.1, 0.1, 0.1
EntityColor tip, 255, 255, 255
EntityOrder tip, -1

While Not KeyHit(1)
	If KeyDown(203) Then TurnEntity cam, 0, 0.5, 0
	If KeyDown(205) Then TurnEntity cam, 0, -0.5, 0

	hit = CameraPick(cam, 320, 240)
	If hit Then
		ShowEntity mark
		ShowEntity tip
		x# = PickedX()
		y# = PickedY()
		z# = PickedZ()
		PositionEntity mark, x, y, z
		PositionEntity tip, x + PickedNX(), y + PickedNY(), z + PickedNZ()
	Else
		HideEntity mark
		HideEntity tip
	EndIf

	RenderWorld
	Line 310, 240, 330, 240
	Line 320, 230, 320, 250
	If hit Then Text 10, 10, "PickedNZ: " + PickedNZ()
	Text 10, 30, "Yellow: the hit.  White: one unit along the normal."
	Text 10, 50, "Left, right: turn the camera.  Esc: quit"
	Flip
Wend
End
```
