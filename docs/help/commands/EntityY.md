Returns where an entity is along the Y axis, which runs upwards.

## Parameters

- `entity`: the entity to ask about.
- `global`: 0 gives the position measured from the entity's parent, which is what `PositionEntity` sets. 1 gives the position in the world, taking the parents' positions, turns and scales into account. Leave it out for 0. An entity with no parent gives the same either way.

## Returns

The y position as a number of world units. It is a float, so it has a fraction. Larger numbers are higher up.

## Things to know

- A child of a parent that moves, turns or scales has a local `EntityY` that stays the same while its world one changes. Use 1 for where it is in the world, and 0 for where the program put it.
- A bad handle stops the program with `Entity does not exist`.
- In debug mode, a result that is not a number (for example under a parent scaled to 0 on an axis) writes `EntityY produced NaN: an entity above it is scaled to 0 on an axis` to the debug log, once.

## See also

- `EntityX`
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

lift = CreatePivot()
box = CreateCube(lift)
ScaleEntity box, 0.5, 0.5, 0.5
PositionEntity box, 0, 1, 0
EntityColor box, 90, 190, 140

While Not KeyHit(1)
	PositionEntity lift, 0, Sin(MilliSecs() * 0.1) * 3, 0
	RenderWorld
	Text 10, 10, "Local EntityY:  " + EntityY(box)
	Text 10, 30, "Global EntityY: " + EntityY(box, 1)
	Text 10, 50, "The cube rides on a pivot that moves up and down.  Esc: quit"
	Flip
Wend
End
```
