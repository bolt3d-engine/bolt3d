Sets the colour of a brush, which tints everything painted with it.

## Parameters

- `brush`: the brush.
- `red#`: how much red, from 0 (none) to 255 (full).
- `green#`: how much green, from 0 to 255.
- `blue#`: how much blue, from 0 to 255.

## Things to know

- A new brush is white (255, 255, 255). A white brush leaves the surface's own colours as they are; any other colour is multiplied with them, so a textured surface is tinted, not covered.
- The colour is not checked: a value below 0 or above 255 is kept and is not an error.
- What the brush was already painted on keeps its old colour. Paint again with `PaintEntity`, `PaintMesh` or `PaintSurface` to show a change.
- A brush that is freed, or a number that is not a brush, stops the program with `Brush does not exist`.

## See also

- `CreateBrush`
- `BrushAlpha`
- `PaintEntity`
- `EntityColor`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()
brush = CreateBrush()

While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	BrushColor brush, 128 + 127 * Sin(t * 90), 128 + 127 * Sin(t * 90 + 120), 128 + 127 * Sin(t * 90 + 240)
	PaintEntity cube, brush           ; paint again to show the new colour
	TurnEntity cube, 0.4, 0.6, 0
	RenderWorld
	Text 10, 10, "The brush colour changes; the cube is painted again each frame.  Esc: quit"
	Flip
Wend
End
```
