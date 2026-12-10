Returns how many degrees an entity must turn about the vertical axis to face another entity.

## Parameters

- `src_entity`: the entity that would turn. Its Z axis is the way it faces.
- `dest_entity`: the entity to face.

## Returns

An angle in degrees, from -180 up to but not including 180. It is 0 when `dest_entity` is straight ahead of `src_entity`, positive when it lies to the left and negative when it lies to the right. A target behind comes back as -180.

## Things to know

- Both positions are taken in the world, and the facing of `src_entity` is its world facing, so parents are taken into account.
- Only the direction along the ground counts: height is ignored. `DeltaPitch` gives the up-and-down angle.
- The result is an angle to turn by, not the facing the entity should have. Give it to `TurnEntity` as the yaw. Turning by the whole angle faces the target at once; a part of it, such as a tenth each frame, turns smoothly.
- A bad handle stops the program with `Entity does not exist`.
- In debug mode, a result that is not a number (for example under a parent scaled to 0 on an axis) writes `DeltaYaw produced NaN: an entity above it is scaled to 0 on an axis` to the debug log, once.

## See also

- `DeltaPitch`
- `PointEntity`
- `TurnEntity`
- `EntityYaw`
- `VectorYaw`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 12, 0
RotateEntity cam, 90, 0, 0
sun = CreateLight()
RotateEntity sun, 90, 0, 0

turret = CreateCube()
ScaleEntity turret, 0.4, 0.4, 1.6
EntityColor turret, 90, 160, 230
ball = CreateSphere(12)
ScaleEntity ball, 0.4, 0.4, 0.4
EntityColor ball, 240, 120, 60

While Not KeyHit(1)
	a# = MilliSecs() * 0.05
	PositionEntity ball, Cos(a) * 5, 0, Sin(a * 0.7) * 5
	; turn a tenth of the way to face the ball
	TurnEntity turret, 0, DeltaYaw(turret, ball) * 0.1, 0
	RenderWorld
	Text 10, 10, "The block turns to face the ball.  Esc: quit"
	Text 10, 30, "DeltaYaw = " + DeltaYaw(turret, ball)
	Flip
Wend
End
```
