Returns how far an entity is tilted forwards or backwards, in degrees.

## Parameters

- `entity`: the entity to ask about.
- `global`: 0 gives the pitch relative to the entity's parent, which is what `RotateEntity` and `TurnEntity` set. 1 gives the pitch in the world, taking all the parents' turns into account. Leave it out for 0.

## Returns

The pitch in degrees, from -90 to 90. Pitch counts downwards: an entity facing down at the ground has a positive pitch and one facing up at the sky has a negative pitch.

## Things to know

- The value never passes 90 or -90. An entity tilted past that, say to 120, reads back as a pitch of 60 with `EntityYaw` and `EntityRoll` each 180 away, which is the same orientation written another way. To add to an angle, keep your own number and pass it to `RotateEntity`.
- A bad handle stops the program with `Entity does not exist`.
- In debug mode, a result that is not a number (for example under a parent scaled to 0 on an axis) writes `EntityPitch produced NaN: an entity above it is scaled to 0 on an axis` to the debug log, once.

## See also

- `EntityYaw`
- `EntityRoll`
- `RotateEntity`
- `TurnEntity`
- `DeltaPitch`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6
sun = CreateLight()

block = CreateCube()
ScaleEntity block, 0.8, 0.8, 2
EntityColor block, 90, 160, 230

While Not KeyHit(1)
	TurnEntity block, 0.5, 0, 0
	RenderWorld
	Text 10, 10, "EntityPitch: " + EntityPitch(block)
	Text 10, 30, "EntityYaw:   " + EntityYaw(block)
	Text 10, 50, "EntityRoll:  " + EntityRoll(block)
	Text 10, 70, "The block turns about its own X axis.  Esc: quit"
	Flip
Wend
End
```
