Turns an entity so that one of its own axes points along a direction given in the world, either all at once or a fraction of the way.

## Parameters

- `entity`: the entity to turn.
- `vector_x#`: the x part of the direction, in world coordinates.
- `vector_y#`: the y part of the direction, in world coordinates.
- `vector_z#`: the z part of the direction, in world coordinates.
- `axis`: which axis of the entity to aim: 1 for X, 2 for Y, any other value for Z.
- `rate#`: how much of the turn to make in this call, from 0 (none) to 1 (all of it). Leave it out to turn all the way.

## Things to know

- The direction is a line from the world origin, not a position, and only its direction counts: `0,5,0` and `0,1,0` both mean straight up. Subtract the two positions yourself to aim at an entity.
- Only the chosen axis is aimed. The entity may still spin about that axis, and it takes the shortest turn from where it is now.
- A `rate` below 1 makes a part of the turn each time the command runs. Call it every frame with a small value, such as 0.1, for a smooth turn that slows down as it arrives. How fast it arrives then depends on the frame rate.
- A direction shorter than 0.000001 changes nothing, and so does an axis that already points that way.
- To face an entity along Z with a roll, `PointEntity` is simpler.
- In debug mode, a result that is not a number (for example under a parent scaled to 0 on an axis) writes `AlignToVector produced NaN: an entity above it is scaled to 0 on an axis` to the debug log, once.
- In Blitz3D, under a parent that is both turned and scaled, the result can differ from Bolt's in the last printed digits.
- A bad handle stops the program with `Entity does not exist`.

## See also

- `PointEntity`
- `RotateEntity`
- `TurnEntity`
- `VectorYaw`
- `VectorPitch`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -9
sun = CreateLight()

arrow = CreateCone(16)
ScaleEntity arrow, 0.4, 1.2, 0.4
EntityColor arrow, 230, 120, 40
ball = CreateSphere(12)
ScaleEntity ball, 0.25, 0.25, 0.25

While Not KeyHit(1)
	a# = MilliSecs() * 0.1
	x# = Cos(a) * 3
	y# = Sin(a * 1.5) * 2
	PositionEntity ball, x, y, 0

	; the cone's Y axis (its tip) follows the direction of the ball
	AlignToVector arrow, x, y, 0, 2, 0.1

	RenderWorld
	Text 10, 10, "The tip of the cone follows the ball.  Esc: quit"
	Flip
Wend
End
```
