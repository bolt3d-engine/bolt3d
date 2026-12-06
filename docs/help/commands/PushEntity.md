Gives a body a single kick that changes its velocity once.

## Parameters

- `entity`: the body to push. It must have a moving body.
- `x#`: the strength of the kick along the x axis.
- `y#`: the strength of the kick along the y axis.
- `z#`: the strength of the kick along the z axis.
- `px#`: the x of a point in the world where the kick lands. Give all of `px#`, `py#` and `pz#`, or none.
- `py#`: the y of that point.
- `pz#`: the z of that point.

## Things to know

- The kick is an impulse: the change in velocity is the strength divided by the body's mass. The same push moves a body of mass 1 ten times faster than one of mass 10.
- Without a point the kick goes through the middle of the body and does not turn it. With a point away from the middle, the body also starts to spin.
- It acts once. To push over time, call `ForceEntity` every frame.
- A static body (mass 0) stops the program with `PushEntity: a static body (mass 0) cannot be moved this way`. An entity with no body stops it with `PushEntity: this entity has no body; call EntityBody first`.
- A point given in part stops the program with `PushEntity: give all of px, py, pz or none`.

## See also

- `ForceEntity`
- `TwistEntity`
- `EntityVelocity`
- `EntityBody`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 3, -12
light = CreateLight()
RotateEntity light, 50, 20, 0
WorldGravity 0, -10, 0

ground = CreateCube()
ScaleEntity ground, 10, 0.5, 10
PositionEntity ground, 0, -0.5, 0
EntityBody ground, 0

ball = CreateSphere(16)
PositionEntity ball, -6, 1, 0
EntityColor ball, 220, 60, 60
EntityBody ball, 2

While Not KeyHit(1)
	If KeyHit(57) Then PushEntity ball, 12, 10, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "Space: kick the ball.  Esc: quit"
	Flip
Wend
End
```
