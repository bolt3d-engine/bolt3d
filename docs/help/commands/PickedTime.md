Returns how far along the pick line the last pick hit, as a fraction from 0 to 1.

## Returns

0 is the start of the line and 1 its end. Every pick sets it to 1 first, so a miss leaves 1. For `CameraPick` the line runs from the camera to its far distance, so a hit close to the camera is a small number.

## Things to know

- Read it right after `CameraPick`, `LinePick` or `EntityPick`.
- Multiply it by the length of the line to get the distance. For `LinePick` with a direction of 16,0,0, a hit 4 units from the start gives 0.25.

## See also

- `LinePick`
- `CameraPick`
- `EntityPick`
- `PickedX`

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
	Text 10, 10, "PickedTime: " + PickedTime()
	Text 10, 30, "Left, right: turn the camera.  Esc: quit"
	Flip
Wend
End
```
