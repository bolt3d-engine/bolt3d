Sets the gravity that pulls on every physics body.

## Parameters

- `x#`: the pull along the x axis, in units per second for each second. Positive pulls right.
- `y#`: the pull along the y axis. Negative pulls down, so `-10` is a usual value.
- `z#`: the pull along the z axis. Positive pulls away from a camera that looks along z.

## Things to know

- There is no gravity until you call this: bodies made before it float.
- It acts on all bodies at once; there is no gravity for one body.
- A value that is not a finite number stops the program with `WorldGravity: every number must be finite`.
- A game feels right with a pull of about 5 times the height of the player, downwards. For a player 2 units tall, use `WorldGravity 0,-10,0`.

## See also

- `EntityBody`
- `PhysicsRate`
- `UpdateWorld`
- `ForceEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -14
light = CreateLight()
RotateEntity light, 50, 20, 0

ball = CreateSphere(16)
PositionEntity ball, -6, 5, 0
EntityColor ball, 220, 60, 60
EntityBody ball, 1
EntityVelocity ball, 4, 0, 0

WorldGravity 0, -10, 0
n = 0
While Not KeyHit(1)
	n = n + 1
	If KeyHit(57) Or n Mod 150 = 0
		PositionEntity ball, -6, 5, 0
		EntityVelocity ball, 4, 0, 0
	EndIf
	If KeyDown(30) Then WorldGravity 0, 0, 0 Else WorldGravity 0, -10, 0
	UpdateWorld
	RenderWorld
	Text 10, 10, "Hold A: no gravity.  Space: restart.  Esc: quit"
	Flip
Wend
End
```
