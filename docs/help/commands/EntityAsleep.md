Returns 1 when a body is at rest and is no longer being simulated, and 0 when it is awake.

## Parameters

- `entity`: the body to ask about.

## Returns

1 if the body is asleep, otherwise 0. It is always 0 for a static body.

## Things to know

- A body that stays at rest for a while falls asleep to save work. A hit from another body, a push, a new `EntityVelocity` or `EntitySpin`, a change of `WorldGravity` or `WakeEntity` wakes it.
- A sleeping body reports no collisions.
- An entity with no body stops the program with `EntityAsleep: this entity has no body; call EntityBody first`.

## See also

- `WakeEntity`
- `EntityBody`
- `EntityVelocity`
- `PushEntity`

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
PositionEntity crate, 0, 4, 0
EntityColor crate, 220, 150, 50
EntityBody crate, 3

While Not KeyHit(1)
	If KeyHit(57) Then PushEntity crate, 0, 12, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "Asleep: " + EntityAsleep(crate) + "   Space: push   Esc: quit"
	Flip
Wend
End
```
