Wakes a body that has fallen asleep, so that it is simulated again.

## Parameters

- `entity`: the body to wake.

## Things to know

- A body that rests for a while falls asleep again; `EntityAsleep` tells you whether it has.
- It does nothing to a static body.
- An entity with no body stops the program with `WakeEntity: this entity has no body; call EntityBody first`.

## See also

- `EntityAsleep`
- `EntityBody`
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
PositionEntity crate, 0, 1, 0
EntityColor crate, 220, 150, 50
EntityBody crate, 3

While Not KeyHit(1)
	If KeyHit(57) Then WakeEntity crate
	UpdateWorld
	RenderWorld
	Text 10, 10, "Asleep: " + EntityAsleep(crate) + "   Space: wake   Esc: quit"
	Flip
Wend
End
```
