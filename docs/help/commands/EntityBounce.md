Sets how much a body springs back when it hits something.

## Parameters

- `entity`: the body to change. It may be static or moving.
- `bounce#`: 0 for no bounce up to 1 for a body that keeps bouncing. It must be between 0 and 1. A new body has 0.

## Things to know

- A bounce of b sends the body off at about b times the speed it arrived with, a little less under gravity.
- A slow arrival does not bounce, so that bodies come to rest. The limit is 1 unit per second, or gravity divided by 9.81 when gravity is stronger than 9.81.
- Where two bodies touch, the larger of their two bounce values is used. A ground with a bounce of 0 does not stop a ball with a bounce of 0.8 from bouncing.
- Calling `EntityBody` again on the entity keeps the bounce.
- A value outside 0 to 1 stops the program with `EntityBounce: bounce must be between 0 and 1`. An entity with no body stops it with `EntityBounce: this entity has no body; call EntityBody first`.

## See also

- `EntityFriction`
- `EntityBody`
- `EntityVelocityY`
- `WorldGravity`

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
PositionEntity ball, 0, 6, 0
EntityColor ball, 220, 60, 60
EntityBody ball, 1
EntityBounce ball, 0.8

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "A bounce of 0.8.  Esc: quit"
	Flip
Wend
End
```
