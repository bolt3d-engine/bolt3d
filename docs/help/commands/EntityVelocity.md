Sets how fast a body moves and in which direction.

## Parameters

- `entity`: the body to move. It must have a moving body.
- `x#`: the speed along the x axis, in units per second.
- `y#`: the speed along the y axis, in units per second.
- `z#`: the speed along the z axis, in units per second.

## Things to know

- It replaces the velocity the body had. `EntityVelocity e,0,0,0` stops it. To add to the velocity, use `PushEntity`.
- Gravity and contacts go on changing the velocity at every update.
- Read the velocity back with `EntityVelocityX`, `EntityVelocityY` and `EntityVelocityZ`.
- A static body (mass 0) stops the program with `EntityVelocity: a static body (mass 0) cannot be moved this way`. An entity with no body stops it with `EntityVelocity: this entity has no body; call EntityBody first`.

## See also

- `EntityVelocityX`
- `EntityVelocityY`
- `EntityVelocityZ`
- `PushEntity`
- `EntitySpin`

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
	If KeyHit(57) Then PositionEntity ball, -6, 1, 0 : EntityVelocity ball, 6, 8, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "Space: launch the ball.  Esc: quit"
	Flip
Wend
End
```
