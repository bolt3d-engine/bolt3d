Sets the angles an entity is turned to, in degrees, replacing whatever turn it had.

## Parameters

- `entity`: the entity to turn.
- `pitch#`: the tilt about the X axis in degrees. A positive pitch tips the front of the entity down, a negative one tips it up.
- `yaw#`: the turn about the Y axis in degrees. A positive yaw turns the front to the left, towards negative X, seen from above.
- `roll#`: the roll about the Z axis in degrees, as a ship rolls on its way.
- `global`: 0 sets the angles relative to the entity's parent (or the world when it has none). Any other value sets them in the world, whatever the parents' turns are. Leave it out for 0.

## Things to know

- The angles are the new turn, not an amount to add. `RotateEntity cube, 0, 45, 0` run every frame holds the cube at 45 degrees. `TurnEntity` adds an amount instead.
- Position and scale do not change.
- A child turns with its parent. A local turn of 0, 0, 0 therefore leaves the child facing the way its parent faces.
- Angles beyond 360 are the same turns as the angles minus a whole circle. `EntityPitch`, `EntityYaw` and `EntityRoll` give the angles back reduced to the range -180 to 180, and they may split a turn differently from the way you set it.
- A bad handle, or one that was freed, stops the program with `Entity does not exist`.

## See also

- `TurnEntity`
- `PointEntity`
- `EntityYaw`
- `EntityPitch`
- `EntityRoll`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -10
RotateEntity cam, 10, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

pitchBox = CreateCube()
yawBox = CreateCube()
rollBox = CreateCube()
PositionEntity pitchBox, -3.5, 0, 0
PositionEntity rollBox, 3.5, 0, 0
EntityColor pitchBox, 220, 80, 60
EntityColor yawBox, 80, 200, 90
EntityColor rollBox, 70, 120, 230
ScaleEntity pitchBox, 0.8, 0.4, 0.4
ScaleEntity yawBox, 0.8, 0.4, 0.4
ScaleEntity rollBox, 0.8, 0.4, 0.4

angle = 0
While Not KeyHit(1)
	angle = (angle + 2) Mod 360
	RotateEntity pitchBox, angle, 0, 0
	RotateEntity yawBox, 0, angle, 0
	RotateEntity rollBox, 0, 0, angle
	RenderWorld
	Text 10, 10, "Angle " + angle + ": pitch, yaw and roll from left to right"
	Flip
Wend
End
```
