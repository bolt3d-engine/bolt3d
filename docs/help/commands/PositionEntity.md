Puts an entity at a place in the world, replacing where it was.

## Parameters

- `entity`: the entity to move: a camera, light, mesh, pivot or any other.
- `x#`: the sideways position. Larger numbers are further to the right, as the camera looks along z.
- `y#`: the height. Larger numbers are higher up.
- `z#`: the depth. Larger numbers are further ahead into the screen.
- `global`: 0 measures the position from the entity's parent, or from the middle of the world when it has none. 1 measures it from the middle of the world. Leave it out for 0.

## Things to know

- A bad handle, or one that was freed, stops the program with `Entity does not exist`.
- The units are the parent's own units, so a parent that is scaled makes the entity's numbers larger or smaller in the world.
- With `global` set, the entity is put at that world place wherever its parent is. Without it, the entity travels with its parent.
- The command sets the place. To move by a distance, use `MoveEntity` (along the entity's own axes) or `TranslateEntity` (along the parent's axes).
- `EntityX`, `EntityY` and `EntityZ` read the place back.

## See also

- `MoveEntity`
- `TranslateEntity`
- `EntityX`
- `RotateEntity`
- `ScaleEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -10
light = CreateLight()

Dim cube(4)
For i = 0 To 4
	cube(i) = CreateCube()
	ScaleEntity cube(i), 0.4, 0.4, 0.4
	PositionEntity cube(i), (i - 2) * 2, 0, 0
	EntityColor cube(i), 60 + i * 45, 120, 255 - i * 45
Next

a# = 0
While Not KeyHit(1)
	a = a + 3
	For i = 0 To 4
		PositionEntity cube(i), (i - 2) * 2, Sin(a + i * 50) * 2, 0
	Next
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
