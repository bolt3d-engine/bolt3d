Sets how fast a body turns, as degrees a second about each axis.

## Parameters

- `entity`: the body to turn. It must have a moving body.
- `pitch#`: the turning speed about the x axis, in degrees per second.
- `yaw#`: the turning speed about the y axis, in degrees per second.
- `roll#`: the turning speed about the z axis, in degrees per second.

## Things to know

- It replaces the spin the body had. `EntitySpin e,0,0,0` stops the turning. For a single kick that adds to the spin, use `TwistEntity`.
- Contacts and friction slow a spinning body down.
- A static body (mass 0) stops the program with `EntitySpin: a static body (mass 0) cannot be moved this way`. An entity with no body stops it with `EntitySpin: this entity has no body; call EntityBody first`.

## See also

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

crate = CreateCube()
PositionEntity crate, 0, 3, 0
EntityColor crate, 220, 150, 50
EntityBody crate, 3
EntityVelocity crate, 0, 6, 0
EntitySpin crate, 0, 90, 0

While Not KeyHit(1)
	If KeyHit(57) Then EntityVelocity crate, 0, 6, 0 : EntitySpin crate, 0, 90, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "Space: jump with a spin.  Esc: quit"
	Flip
Wend
End
```
