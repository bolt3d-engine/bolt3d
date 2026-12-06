Returns the other entity of one collision record: the one the entity ran into, or the one that ran into it.

## Parameters

- `entity`: the entity.
- `collision_index`: which record, from 1 to `CountCollisions(entity)`.

## Returns

The handle of the other entity. It is 0 when that entity has been freed since the update.

## Things to know

- Call it after `UpdateWorld`. An index below 1 or above `CountCollisions` stops the program with `Collision index out of range`. A bad handle stops it with `Entity does not exist`.
- In Blitz3D a freed entity's old handle comes back instead of 0.

## See also

- `CountCollisions`
- `EntityCollided`
- `CollisionX`
- `CollisionSurface`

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

block = CreateCube()
ScaleEntity block, 0.5, 2, 2
PositionEntity block, 3, 1, 0
EntityColor block, 80, 100, 200
EntityType block, 3

ball = CreateSphere(16)
EntityColor ball, 230, 80, 60
PositionEntity ball, 0, 4, 0
EntityType ball, 1

Collisions 1, 2, 2, 2
Collisions 1, 3, 2, 2

While Not KeyHit(1)
	If KeyDown(203) Then TranslateEntity ball, -0.1, 0, 0
	If KeyDown(205) Then TranslateEntity ball, 0.1, 0, 0
	TranslateEntity ball, 0, -0.1, 0
	UpdateWorld
	RenderWorld
	For i = 1 To CountCollisions(ball)
		other = CollisionEntity(ball, i)
		If other = floor Then Text 10, 10 + i * 20, "Hit " + i + ": the floor"
		If other = block Then Text 10, 10 + i * 20, "Hit " + i + ": the block"
	Next
	Text 10, 90, "Left, right: move.  Esc: quit"
	Flip
Wend
End
