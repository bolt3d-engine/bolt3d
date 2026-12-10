Pushes a body with a steady force during the next update only.

## Parameters

- `entity`: the body to push. It must have a moving body.
- `x#`: the force along the x axis.
- `y#`: the force along the y axis.
- `z#`: the force along the z axis.
- `px#`: the x of a point in the world where the force acts. Give all of `px#`, `py#` and `pz#`, or none.
- `py#`: the y of that point.
- `pz#`: the z of that point.

## Things to know

- The force lasts for the next `UpdateWorld` only. Call it again before each `UpdateWorld` for as long as the force should act, as a wind or an engine does.
- It acts for the time that is simulated, as gravity does, so a longer `UpdateWorld` step adds more speed.
- Without a point the force goes through the middle of the body. With a point away from the middle, the body also turns.
- A static body (mass 0) stops the program with `ForceEntity: a static body (mass 0) cannot be moved this way`. An entity with no body stops it with `ForceEntity: this entity has no body; call EntityBody first`.
- A point given in part stops the program with `ForceEntity: give all of px, py, pz or none`.

## See also

- `PushEntity`
- `TwistEntity`
- `WorldGravity`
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
PositionEntity ball, -8, 1, 0
EntityColor ball, 60, 160, 220
EntityBody ball, 2
EntityFriction ball, 0.1

While Not KeyHit(1)
	If KeyDown(57) Then ForceEntity ball, 40, 0, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "Hold Space: blow the ball along.  Esc: quit"
	Flip
Wend
End
```
