Is meant to give counts about collisions and terrain; in Bolt it always gives 0.

## Parameters

- `type`: which count is wanted, from 0 to 9 in Blitz3D. Bolt gives 0 for every number.

## Returns

Always 0, as a floating-point number.

## Things to know

- Blitz3D keeps collision and terrain statistics here. Bolt does not keep them.
- A number outside 0 to 9 also gives 0 and does not stop the program.
- For a count of what was drawn, use `TrisRendered`.

## See also

- `TrisRendered`
- `ActiveTextures`
- `Collisions`
- `UpdateWorld`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
light = CreateLight()
cube = CreateCube()
PositionEntity cube, 0, 0, 4

While Not KeyHit(1)
	UpdateWorld
	RenderWorld
	Text 10, 10, "Stats3D(0): " + Stats3D(0)
	Text 10, 30, "TrisRendered: " + TrisRendered()
	Text 10, 50, "Esc: quit"
	Flip
Wend
End
```
