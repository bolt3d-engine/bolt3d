Gives how far an entity is turned about its vertical axis, in degrees: its left-right heading.

## Parameters

- `entity`: the entity to read.
- `global`: 0 gives the yaw relative to the entity's parent (or the world when it has none). Any other value gives the yaw in the world, which adds up the turns of all the parents. Leave it out for 0.

## Returns

The yaw in degrees, from -180 to 180. 0 faces along the positive Z axis, and a positive yaw turns the entity towards negative X, so an entity that faces along positive X has a yaw of -90.

## Things to know

- The three angles come from one orientation, so they can differ from the ones you set. Pitching an entity by 100 degrees gives a pitch of 80, a yaw of 180 and a roll of -180, which is the same orientation.
- `EntityPitch` and `EntityRoll` read the other two angles. `RotateEntity` sets the angles and `TurnEntity` adds to them.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `EntityPitch`
- `EntityRoll`
- `RotateEntity`
- `TurnEntity`
- `VectorYaw`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -8
RotateEntity cam, 10, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

ship = CreateCube()
ScaleEntity ship, 0.6, 0.3, 1.2
EntityColor ship, 220, 120, 40

While Not KeyHit(1)
	TurnEntity ship, 0, 1.5, 0
	RenderWorld
	Text 10, 10, "EntityYaw = " + EntityYaw(ship)
	Text 10, 30, "Esc: quit"
	Flip
Wend
End
```
