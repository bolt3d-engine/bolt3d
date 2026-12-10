Returns how far along its move an entity was when a collision touched it, as a fraction from 0 to 1.

## Parameters

- `entity`: the entity.
- `collision_index`: which record, from 1 to `CountCollisions(entity)`.

## Returns

The fraction of the part of the move being tested when the contact was found: 0 is where that part started and 1 is where it would have ended. The value can be slightly negative.

## Things to know

- Call it after `UpdateWorld`. An index below 1 or above `CountCollisions` stops the program with `Collision index out of range`. A bad handle stops it with `Entity does not exist`.
- An entity that slides along a surface makes several tests in one update. A later hit measures its fraction along the part of the move left after the earlier ones.
- An entity that rests on a floor touches it at a time very close to 0, because gravity moves it into the floor each frame.
- A physics contact (see `EntityBody`) gives 0.
- In Blitz3D the last digits can differ where the sphere only just touches something, such as a time of 0.00568379 against 0.00568284 here.

## See also

- `CountCollisions`
- `CollisionX`
- `CollisionEntity`
- `UpdateWorld`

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

While Not KeyHit(1)
	If KeyDown(203) Then TranslateEntity ball, -0.1, 0, 0
	If KeyDown(205) Then TranslateEntity ball, 0.1, 0, 0
	TranslateEntity ball, 0, -0.1, 0
	UpdateWorld
	RenderWorld
	If CountCollisions(ball) > 0 Then Text 10, 10, "CollisionTime: " + CollisionTime(ball, 1)
	Text 10, 30, "Left, right: move.  Esc: quit"
	Flip
Wend
End
```
