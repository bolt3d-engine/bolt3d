Returns the x coordinate of the point where the last pick hit, in world space.

## Returns

The x coordinate in world units. After a miss it keeps the value of the last hit, and before any pick it is 0.

## Things to know

- Read it right after `CameraPick`, `LinePick` or `EntityPick`. The next pick replaces the values it finds.
- A miss changes only `PickedEntity` (to 0) and `PickedTime` (to 1). The position stays, so check the pick's result first and read the position only after a hit.
- Along a line parallel to the z axis the x does not change, so the value is the line's own x. Along a line that runs mainly in x it tells how far along that axis the line reached the surface.
- For a pick with a radius (`LinePick`) it is where the sphere touched, not where its centre was.
- `PickedX`, `PickedY` and `PickedZ` give the point. `PickedNX`, `PickedNY` and `PickedNZ` give the surface's normal there.

## See also

- `CameraPick`
- `LinePick`
- `EntityPick`
- `PickedEntity`
- `PickedNX`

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

While Not KeyHit(1)
	If KeyDown(203) Then TurnEntity cam, 0, 0.5, 0
	If KeyDown(205) Then TurnEntity cam, 0, -0.5, 0

	hit = CameraPick(cam, 320, 240)
	If hit Then
		ShowEntity mark
		PositionEntity mark, PickedX(), PickedY(), PickedZ()
	Else
		HideEntity mark
	EndIf

	RenderWorld
	Line 310, 240, 330, 240
	Line 320, 230, 320, 250
	If hit Then Text 10, 10, "PickedX: " + PickedX()
	Text 10, 30, "Left, right: turn the camera.  Esc: quit"
	Flip
Wend
End
```
