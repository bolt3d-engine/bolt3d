Returns how many degrees an entity must tilt, up or down, to face another entity.

## Parameters

- `src_entity`: the entity that would tilt. Its Z axis is the way it faces.
- `dest_entity`: the entity to face.

## Returns

An angle in degrees, from -180 up to but not including 180. It is 0 when `dest_entity` already lies along the way `src_entity` is tilted. Pitch counts downwards, so the angle is positive when the target lies below and negative when it lies above.

## Things to know

- Both positions are taken in the world, and the facing of `src_entity` is its world facing, so parents are taken into account.
- The result is an angle to turn by. Give it to `TurnEntity` as the pitch, all of it or a part each frame. `DeltaYaw` gives the angle to the left or right.
- It measures the slope of the line to the target, not the distance: a target 5 units ahead and 5 units higher gives -45, and so does one 50 ahead and 50 higher.
- A bad handle stops the program with `Entity does not exist`.
- In debug mode, a result that is not a number (for example under a parent scaled to 0 on an axis) writes `DeltaPitch produced NaN: an entity above it is scaled to 0 on an axis` to the debug log, once.

## See also

- `DeltaYaw`
- `PointEntity`
- `TurnEntity`
- `EntityPitch`
- `VectorPitch`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, -12, 0, 0
RotateEntity cam, 0, -90, 0
sun = CreateLight()
RotateEntity sun, 0, -90, 0

turret = CreateCube()
ScaleEntity turret, 0.4, 0.4, 1.6
EntityColor turret, 90, 160, 230
ball = CreateSphere(12)
ScaleEntity ball, 0.4, 0.4, 0.4
EntityColor ball, 240, 120, 60

While Not KeyHit(1)
	a# = MilliSecs() * 0.05
	PositionEntity ball, 0, Sin(a) * 4, 5 + Cos(a) * 2
	; tilt a tenth of the way to face the ball
	TurnEntity turret, DeltaPitch(turret, ball) * 0.1, 0, 0
	RenderWorld
	Text 10, 10, "The block tilts to face the ball.  Esc: quit"
	Text 10, 30, "DeltaPitch = " + DeltaPitch(turret, ball)
	Flip
Wend
End
```
