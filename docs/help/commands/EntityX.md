Returns where an entity is along the X axis, which runs from left to right.

## Parameters

- `entity`: the entity to ask about.
- `global`: 0 gives the position measured from the entity's parent, which is what `PositionEntity` sets. 1 gives the position in the world, taking the parents' positions, turns and scales into account. Leave it out for 0. An entity with no parent gives the same either way.

## Returns

The x position as a number of world units. It is a float, so it has a fraction.

## Things to know

- A child of a parent that moves, turns or scales has a local `EntityX` that stays the same while its world one changes. Use 1 for where it is in the world, and 0 for where the program put it.
- A bad handle stops the program with `Entity does not exist`.
- In debug mode, a result that is not a number (for example under a parent scaled to 0 on an axis) writes `EntityX produced NaN: an entity above it is scaled to 0 on an axis` to the debug log, once.

## See also

- `EntityY`
- `EntityZ`
- `PositionEntity`
- `MoveEntity`
- `TranslateEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -10
sun = CreateLight()

arm = CreatePivot()
PositionEntity arm, 1, 0, 0
ball = CreateSphere(12, arm)
ScaleEntity ball, 0.4, 0.4, 0.4
PositionEntity ball, 3, 0, 0
EntityColor ball, 240, 150, 60

While Not KeyHit(1)
	TurnEntity arm, 0, 0, 1
	RenderWorld
	Text 10, 10, "Local EntityX:  " + EntityX(ball)
	Text 10, 30, "Global EntityX: " + EntityX(ball, 1)
	Text 10, 50, "The ball sits 3 units out on an arm that turns.  Esc: quit"
	Flip
Wend
End
```
