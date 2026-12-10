Returns how far an entity is rolled about its own forward axis, in degrees.

## Parameters

- `entity`: the entity to ask about.
- `global`: 0 gives the roll relative to the entity's parent, which is what `RotateEntity` and `TurnEntity` set. 1 gives the roll in the world, taking all the parents' turns into account. Leave it out for 0.

## Returns

The roll in degrees, from -180 to 180. A roll is a lean to one side, as a plane does in a banking turn.

## Things to know

- A roll of 200 reads back as -160, since angles wrap round at 180.
- When the pitch is past 90, the entity reads back with its roll and yaw 180 away from what was set. See `EntityPitch`.
- A bad handle stops the program with `Entity does not exist`.
- In debug mode, a result that is not a number (for example under a parent scaled to 0 on an axis) writes `EntityRoll produced NaN: an entity above it is scaled to 0 on an axis` to the debug log, once.

## See also

- `EntityPitch`
- `EntityYaw`
- `RotateEntity`
- `TurnEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6
sun = CreateLight()

plane = CreatePivot()
wing = CreateCube(plane)
ScaleEntity wing, 2, 0.15, 0.6
EntityColor wing, 230, 190, 70
fin = CreateCube(plane)
ScaleEntity fin, 0.1, 0.6, 0.4
PositionEntity fin, 0, 0.6, 0
EntityColor fin, 220, 80, 60

While Not KeyHit(1)
	TurnEntity plane, 0, 0, 1
	RenderWorld
	Text 10, 10, "EntityRoll: " + EntityRoll(plane)
	Text 10, 30, "The roll wraps from 180 to -180.  Esc: quit"
	Flip
Wend
End
```
