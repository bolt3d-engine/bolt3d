Returns an entity that this entity collided with in the last `UpdateWorld`, picked by the other entity's collision type.

## Parameters

- `entity`: the entity that moved.
- `type`: the collision type to look for, as `EntityType` set it on the other entity.

## Returns

The handle of the first collision record whose other entity has that type, or 0 when there is none.

## Things to know

- Call it after `UpdateWorld`. It looks at the entity's collision records, the ones `CountCollisions` counts.
- Of several hits against entities of the same type it gives the first in the records. Use `CollisionEntity` to walk through all of them.
- An entity that has been freed since is skipped. In Blitz3D its old handle may come back.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `CollisionEntity`
- `CountCollisions`
- `EntityType`
- `Collisions`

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
	If EntityCollided(ball, 2) = floor Then Text 10, 10, "Touching the floor (type 2)" Else Text 10, 10, "Not touching the floor"
	If EntityCollided(ball, 3) = block Then Text 10, 30, "Touching the block (type 3)" Else Text 10, 30, "Not touching the block"
	Text 10, 50, "Left, right: move.  Esc: quit"
	Flip
Wend
End
