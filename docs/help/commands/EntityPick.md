Finds the first pickable entity in front of an entity, along the direction it faces.

## Parameters

- `entity`: the entity the line starts from. It runs along the entity's own z axis, the way `MoveEntity` moves it forward.
- `range#`: how long the line is. It is counted in lengths of the entity's z axis, so a scaled entity picks farther.

## Returns

The handle of the nearest entity hit, or 0 when nothing was hit. `PickedX`, `PickedEntity` and the other `Picked` commands then give the details.

## Things to know

- Only entities with a pick mode above 0 (see `EntityPickMode`) can be hit, and hidden ones never are.
- The entity itself is tested like any other, but a line that starts inside it does not hit it.
- A bad handle stops the program with `Entity does not exist`.
- Turn the entity with `TurnEntity` or `PointEntity` to aim the line.

## See also

- `LinePick`
- `CameraPick`
- `EntityPickMode`
- `PickedEntity`
- `EntityVisible`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 14, 0
RotateEntity cam, 90, 0, 0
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

turret = CreateCube()
ScaleEntity turret, 0.2, 0.2, 1
PositionEntity turret, 0, 0, -5
RotateEntity turret, 0, 31, 0

mark = CreateSphere(8)
ScaleEntity mark, 0.2, 0.2, 0.2
EntityColor mark, 255, 230, 0

While Not KeyHit(1)
	If KeyDown(203) Then TurnEntity turret, 0, 0.5, 0
	If KeyDown(205) Then TurnEntity turret, 0, -0.5, 0

	hit = EntityPick(turret, 20)
	If hit Then
		ShowEntity mark
		PositionEntity mark, PickedX(), PickedY(), PickedZ()
	Else
		HideEntity mark
	EndIf

	RenderWorld
	If hit = cube Then Text 10, 10, "The turret points at the cube"
	If hit = ball Then Text 10, 10, "The turret points at the ball"
	If hit = 0 Then Text 10, 10, "The turret points at nothing"
	Text 10, 30, "Left, right: turn the turret.  Esc: quit"
	Flip
Wend
End
```
