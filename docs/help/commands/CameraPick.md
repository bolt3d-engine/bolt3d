Finds the first pickable entity along a line from a camera through a point of its view, such as the point under the mouse or the centre of the screen.

## Parameters

- `camera`: the camera.
- `viewport_x#`: the point's distance from the left edge of the camera's viewport, in pixels.
- `viewport_y#`: the point's distance from the top edge of the camera's viewport, in pixels.

## Returns

The handle of the nearest entity the line hits, or 0 when it hits nothing. `PickedX`, `PickedEntity` and the other `Picked` commands then say where.

## Things to know

- Only entities with a pick mode above 0 (see `EntityPickMode`) can be hit, and hidden ones never are.
- The line starts at the camera and runs to its far distance (`CameraRange`). For an orthographic camera it runs from the point on the camera's plane straight ahead.
- A point outside the viewport still gives a line, beyond the edge of the view.
- In Blitz3D, and here, the point is not shifted by the viewport's position. With a camera whose viewport starts at 40,30, the viewport's top left corner is 0,0 and not 40,30, so subtract the position from the mouse coordinates yourself.
- A bad handle stops the program with `Entity does not exist`, and an entity that is not a camera stops it with `Entity is not a camera`.
- A pick never needs the mouse: any point works, such as the centre of the screen.

## See also

- `PickedEntity`
- `EntityPickMode`
- `LinePick`
- `EntityPick`
- `CameraViewport`
- `CameraRange`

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
	If hit = cube Then Text 10, 10, "Picked the cube"
	If hit = ball Then Text 10, 10, "Picked the ball"
	If hit = 0 Then Text 10, 10, "Picked nothing"
	Text 10, 30, "Left, right: turn the camera.  Esc: quit"
	Flip
Wend
End
```
