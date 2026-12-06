Sets how the surfaces painted with a brush combine with what is already on the screen behind them.

## Parameters

- `brush`: the brush.
- `blend`: 0 is the default: solid, or alpha blended when the brush or its texture is transparent. 1 alpha blends. 2 multiplies the colours behind by the surface's colour, which darkens. 3 adds the surface's colour to the colours behind, which brightens.

## Things to know

- Alpha blending needs something to blend: lower the brush's alpha with `BrushAlpha`, or use a texture with an alpha channel. A blend of 1 on an opaque brush still looks solid.
- A value outside 0 to 3 is kept as given and draws without any blending.
- Multiply ignores the brush's alpha. Add uses it as a strength: at alpha 0.5 only half of the surface's colour is added, so it brightens less.
- What the brush was already painted on keeps its old blend. Paint again with `PaintEntity`, `PaintMesh` or `PaintSurface` to show a change.
- The entity's own blend (`EntityBlend`) replaces the brush's when it is not 0.
- A freed or unknown brush stops the program with `Brush does not exist`.

## See also

- `BrushAlpha`
- `EntityBlend`
- `BrushFX`
- `TextureBlend`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -8
lamp = CreateLight()

wall = CreateCube()
ScaleEntity wall, 4.5, 2, 0.2
PositionEntity wall, 0, 0, 2
PaintEntity wall, LoadBrush("../media/sand.png")

Dim box(2)
For i = 0 To 2
	box(i) = CreateCube()
	PositionEntity box(i), (i - 1) * 2.8, 0, 0
	brush = CreateBrush(255, 150, 60)
	BrushAlpha brush, 0.6
	BrushBlend brush, i + 1            ; alpha, multiply, add
	PaintEntity box(i), brush
	FreeBrush brush
Next

While Not KeyHit(1)
	For i = 0 To 2
		TurnEntity box(i), 0.2, 0.4, 0
	Next
	RenderWorld
	Text 10, 10, "Blend 1 (alpha), 2 (multiply), 3 (add).  Esc: quit"
	Flip
Wend
End
```
