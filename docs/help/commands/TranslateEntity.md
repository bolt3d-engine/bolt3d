Moves an entity by a distance along the axes of its parent or of the world, whichever way the entity itself is turned.

## Parameters

- `entity`: the entity to move.
- `x#`: the distance along the X axis, to the right. A negative number moves it left.
- `y#`: the distance along the Y axis, up.
- `z#`: the distance along the Z axis, forward from a camera that has not been turned.
- `global`: 0 moves along the axes of the entity's parent, or of the world when it has none. Any other value moves along the world's axes, whatever the parents' turns are. Leave it out for 0.

## Things to know

- The entity's own turn makes no difference: a ship that faces left still moves along X when you ask for X. `MoveEntity` uses the entity's own axes instead.
- Under a parent that is turned or scaled, a move with `global` 0 follows the parent's axes and the parent's scale, and a move with `global` set follows the world's.
- The distances are added to the position the entity has: `TranslateEntity entity, 1, 0, 0` run every frame makes it slide along X. `PositionEntity` sets the position instead.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `MoveEntity`
- `PositionEntity`
- `EntityX`
- `TurnEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 4, -12
RotateEntity cam, 15, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

ship = CreateCube()
ScaleEntity ship, 0.4, 0.3, 1
EntityColor ship, 220, 120, 40
PositionEntity ship, -4, 0, 0

speed# = 0.06
While Not KeyHit(1)
	TurnEntity ship, 0, 3, 0
	TranslateEntity ship, speed, 0, 0
	If Abs(EntityX(ship)) > 4 Then speed = -speed
	RenderWorld
	Text 10, 10, "The ship turns on the spot but slides along X"
	Text 10, 30, "EntityX = " + EntityX(ship)
	Flip
Wend
End
```
