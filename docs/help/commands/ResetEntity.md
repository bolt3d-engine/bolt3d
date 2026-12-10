Forgets an entity's recent collisions and speed, and makes the next `UpdateWorld` start its collision tests from where the entity is now.

## Parameters

- `entity`: the entity.

## Things to know

- `UpdateWorld` sweeps a colliding entity from where it was at the last update to where the program has put it. If you move the entity a long way with `PositionEntity`, that sweep can run into things on the way. Call `ResetEntity` after the move and the entity arrives without testing the path.
- It empties the entity's collision records, so `CountCollisions` gives 0 until the next `UpdateWorld`, and sets its velocity to 0.
- `EntityType` resets the entity as well.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `PositionEntity`
- `EntityType`
- `UpdateWorld`
- `Collisions`
- `CountCollisions`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 2, -12
light = CreateLight()
RotateEntity light, 40, 30, 0

wall = CreateCube()
ScaleEntity wall, 0.25, 2, 3
PositionEntity wall, 0, 2, 0
EntityColor wall, 80, 130, 80
EntityType wall, 2

ball = CreateSphere(16)
EntityColor ball, 230, 80, 60
PositionEntity ball, -4, 1, 0
EntityType ball, 1

Collisions 1, 2, 2, 2

While Not KeyHit(1)
	If KeyHit(20) Then PositionEntity ball, 4, 1, 0
	If KeyHit(21) Then
		PositionEntity ball, 4, 1, 0
		ResetEntity ball
	EndIf
	If KeyHit(48) Then
		PositionEntity ball, -4, 1, 0
		ResetEntity ball
	EndIf
	UpdateWorld
	RenderWorld
	Text 10, 10, "x of the ball: " + EntityX(ball)
	Text 10, 30, "T: jump to the right without a reset (the wall stops it)"
	Text 10, 50, "Y: jump to the right with ResetEntity.  B: back to the left."
	Text 10, 70, "Esc: quit"
	Flip
Wend
End
```
