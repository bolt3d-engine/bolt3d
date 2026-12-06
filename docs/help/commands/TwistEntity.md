Gives a body a single turning kick that changes how fast it spins.

## Parameters

- `entity`: the body to turn. It must have a moving body.
- `x#`: the strength of the turn about the x axis, as a pitch.
- `y#`: the strength of the turn about the y axis, as a yaw.
- `z#`: the strength of the turn about the z axis, as a roll.

## Things to know

- It is an impulse and acts once. The body keeps spinning until friction or contacts slow it.
- The turn is the same way round as `EntitySpin`: `TwistEntity e,0,1,0` raises the yaw.
- A static body (mass 0) stops the program with `TwistEntity: a static body (mass 0) cannot be moved this way`. An entity with no body stops it with `TwistEntity: this entity has no body; call EntityBody first`.

## See also

- `EntitySpin`
- `PushEntity`
- `ForceEntity`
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

While Not KeyHit(1)
	If KeyHit(57) Then TwistEntity crate, 0, 8, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "Space: twist the crate about its up axis.  Esc: quit"
	Flip
Wend
End
```
