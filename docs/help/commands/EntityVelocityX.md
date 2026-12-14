Returns how fast a body moves along the x axis, in units per second.

## Parameters

- `entity`: the body to read. It must have a body.

## Returns

The x part of the body's velocity, in units per second. Positive is towards positive x. It is 0 for a static body.

## Things to know

- The value is the velocity now: as the last `UpdateWorld` left it, changed by any `EntityVelocity` or `PushEntity` since.
- An entity with no body stops the program with `EntityVelocityX: this entity has no body; call EntityBody first`.
- `EntityVelocity` sets all three parts at once.

## See also

- `EntityVelocity`
- `EntitySpin`
- `PushEntity`
- `EntityAsleep`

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
EntityBounce ball, 0.7
EntityVelocity ball, 5, 10, 0

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "Velocity X: " + Int(EntityVelocityX(ball) * 10) / 10.0 + "   Esc: quit"
	Flip
Wend
End
```
