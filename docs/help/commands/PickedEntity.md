Returns the entity that the last pick hit, or 0 when it hit nothing.

## Returns

The handle of the entity. It is 0 after a miss, and 0 for an entity that has been freed since or when the 3D display has been closed.

## Things to know

- `CameraPick`, `LinePick` and `EntityPick` return the same handle, so `PickedEntity` is useful when you look at the pick later.
- A pick that hits sets the entity and a pick that misses sets 0. Every later pick replaces it.
- In Blitz3D a freed entity's old handle comes back; here it is 0.

## See also

- `CameraPick`
- `LinePick`
- `EntityPick`
- `PickedX`
- `EntityPickMode`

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

	CameraPick cam, 320, 240
	hit = PickedEntity()
	If hit Then
		ShowEntity mark
		PositionEntity mark, PickedX(), PickedY(), PickedZ()
	Else
		HideEntity mark
	EndIf

	RenderWorld
	Line 310, 240, 330, 240
	Line 320, 230, 320, 250
	If hit = cube Then Text 10, 10, "PickedEntity is the cube"
	If hit = ball Then Text 10, 10, "PickedEntity is the ball"
	If hit = 0 Then Text 10, 10, "PickedEntity is 0"
	Text 10, 30, "Left, right: turn the camera.  Esc: quit"
	Flip
Wend
End
```
