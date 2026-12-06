Returns the x coordinate of the point where a collision touched, in world space.

## Parameters

- `entity`: the entity.
- `collision_index`: which record, from 1 to `CountCollisions(entity)`.

## Returns

The x coordinate of the contact point, in world units. It is where the surface of the moving sphere touched the other entity.

## Things to know

- Call it after `UpdateWorld`. An index below 1 or above `CountCollisions` stops the program with `Collision index out of range`. A bad handle stops it with `Entity does not exist`.
- Landing straight down on a flat floor, the point has the same x as the entity. On a slope or a wall the x moves toward the surface, by up to the entity's radius.
- The three commands `CollisionX`, `CollisionY` and `CollisionZ` read one point. The normal of the surface there is in `CollisionNX`, `CollisionNY` and `CollisionNZ`.
- In Blitz3D the last digits can differ where the sphere only just touches something: a contact coordinate of 0 there is a tiny number such as -1.49e-8 here.

## See also

- `CountCollisions`
- `CollisionNX`
- `CollisionEntity`
- `CollisionTime`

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

ball = CreateSphere(16)
EntityColor ball, 230, 80, 60
PositionEntity ball, 0, 4, 0
EntityType ball, 1

Collisions 1, 2, 2, 2

mark = CreateSphere(8)
ScaleEntity mark, 0.25, 0.25, 0.25
EntityColor mark, 255, 230, 0
EntityOrder mark, -1

While Not KeyHit(1)
	If KeyDown(203) Then TranslateEntity ball, -0.1, 0, 0
	If KeyDown(205) Then TranslateEntity ball, 0.1, 0, 0
	TranslateEntity ball, 0, -0.1, 0
	UpdateWorld
	If CountCollisions(ball) > 0 Then PositionEntity mark, CollisionX(ball, 1), CollisionY(ball, 1), CollisionZ(ball, 1)
	RenderWorld
	If CountCollisions(ball) > 0 Then Text 10, 10, "CollisionX: " + CollisionX(ball, 1)
	Text 10, 30, "The yellow dot is where the ball touches."
	Text 10, 50, "Left, right: move.  Esc: quit"
	Flip
Wend
End
```
