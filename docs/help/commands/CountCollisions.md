Returns how many collisions an entity took part in during the last `UpdateWorld`, as the one that moved or as the one that was hit.

## Parameters

- `entity`: the entity.

## Returns

The number of collision records the entity holds. 0 means it touched nothing. Read the details of record 1 to this number with `CollisionX` and the other `Collision` commands.

## Things to know

- Call it after `UpdateWorld`. The records are kept until the entity's next turn in the next `UpdateWorld`, and `ResetEntity` clears them.
- The entity that was hit gets a record too, pointing back at the one that moved. An entity that comes later in the entity tree than the mover empties its list at its own turn in the same update, and so loses that record.
- A moving entity gets at most 9 records from the `Collisions` rules in one update. On the tenth hit it is put back where it started.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `CollisionEntity`
- `EntityCollided`
- `CollisionX`
- `UpdateWorld`
- `ResetEntity`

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
	Text 10, 10, "Collisions of the ball: " + CountCollisions(ball)
	Text 10, 30, "Left, right: move.  Esc: quit"
	Flip
Wend
End
```
