Sets how much a body grips the surfaces it touches.

## Parameters

- `entity`: the body to change. It may be static or moving.
- `friction#`: 0 is ice and 1 is rubber. A larger value is allowed. It cannot be negative. A new body has 0.5.

## Things to know

- Set it on the ground as well as on the moving body: both bodies of a contact count.
- Calling `EntityBody` again on the entity keeps the friction.
- A negative value stops the program with `EntityFriction: friction must be 0 or more`. An entity with no body stops it with `EntityFriction: this entity has no body; call EntityBody first`.

## See also

- `EntityBounce`
- `EntityBody`
- `EntityVelocity`
- `ForceEntity`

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

icy = CreateCube()
PositionEntity icy, -8, 1, -2
EntityColor icy, 120, 200, 240
EntityBody icy, 2
EntityFriction icy, 0

grippy = CreateCube()
PositionEntity grippy, -8, 1, 2
EntityColor grippy, 220, 120, 60
EntityBody grippy, 2
EntityFriction grippy, 1

n = 0
While Not KeyHit(1)
	n = n + 1
	If n = 60
		EntityVelocity icy, 4, 0, 0
		EntityVelocity grippy, 4, 0, 0
	EndIf
	UpdateWorld
	RenderWorld
	Text 10, 10, "Blue is ice, orange is rubber.  Esc: quit"
	Flip
Wend
End
```
