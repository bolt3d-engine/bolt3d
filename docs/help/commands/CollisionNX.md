Returns the x part of the normal at a collision: the direction the surface that was hit faces, as a vector of length 1.

## Parameters

- `entity`: the entity.
- `collision_index`: which record, from 1 to `CountCollisions(entity)`.

## Returns

The x part of the normal, from -1 to 1. A flat floor facing up has a normal of 0, 1, 0.

## Things to know

- Call it after `UpdateWorld`. An index below 1 or above `CountCollisions` stops the program with `Collision index out of range`. A bad handle stops it with `Entity does not exist`.
- It is 0 for a floor or a ceiling and for a wall that faces along z. A wall that faces along x gives 1 or -1, and a slope that falls toward +x or -x gives a positive or negative value. On the 25 degree ramp of the example it is about 0.42.
- For an entity with a different y radius (an ellipsoid, see `EntityRadius`) the normal is not scaled back, so it can be a little off from the surface's.
- `CollisionNX`, `CollisionNY` and `CollisionNZ` read one normal. The point is in `CollisionX`, `CollisionY` and `CollisionZ`.

## See also

- `CollisionX`
- `CountCollisions`
- `CollisionEntity`
- `CollisionTriangle`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 5, -10
RotateEntity cam, 25, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

floor = CreateCube()
ScaleEntity floor, 6, 0.5, 6
PositionEntity floor, 0, -0.5, 0
EntityColor floor, 80, 130, 80
EntityType floor, 2

ramp = CreateCube()
ScaleEntity ramp, 2, 0.2, 2
RotateEntity ramp, 0, 0, -25
PositionEntity ramp, 0, 1, 0
EntityColor ramp, 80, 100, 200
EntityType ramp, 2

ball = CreateSphere(16)
EntityColor ball, 230, 80, 60
PositionEntity ball, -0.5, 5, 0
EntityType ball, 1

Collisions 1, 2, 2, 1

mark = CreateSphere(8)
ScaleEntity mark, 0.2, 0.2, 0.2
EntityColor mark, 255, 230, 0
EntityOrder mark, -1
tip = CreateSphere(8)
ScaleEntity tip, 0.1, 0.1, 0.1
EntityColor tip, 255, 255, 255
EntityOrder tip, -1

While Not KeyHit(1)
	If KeyDown(203) Then TranslateEntity ball, -0.1, 0, 0
	If KeyDown(205) Then TranslateEntity ball, 0.1, 0, 0
	TranslateEntity ball, 0, -0.1, 0
	UpdateWorld
	If CountCollisions(ball) > 0 Then
		x# = CollisionX(ball, 1)
		y# = CollisionY(ball, 1)
		z# = CollisionZ(ball, 1)
		PositionEntity mark, x, y, z
		PositionEntity tip, x + CollisionNX(ball, 1) * 1.5, y + CollisionNY(ball, 1) * 1.5, z + CollisionNZ(ball, 1) * 1.5
		Text 10, 10, "CollisionNX: " + CollisionNX(ball, 1)
	EndIf
	RenderWorld
	Text 10, 30, "Yellow: where the ball touches.  White: a step along the normal."
	Text 10, 50, "Left, right: move.  Esc: quit"
	Flip
Wend
End
```
