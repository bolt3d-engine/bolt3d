Sets how see-through a brush is, from invisible to fully solid.

## Parameters

- `brush`: the brush.
- `alpha#`: the opacity, from 0 (invisible) to 1 (solid). A new brush has 1.

## Things to know

- With `BrushBlend` 0 or 1, a brush with an alpha below 1 is drawn blended with what is behind it. A half-transparent red surface over blue gives a purple mix.
- With `BrushBlend` 2 (multiply) the alpha is ignored. With 3 (add) it is the strength of what is added: at 0.5 half of the colour is added. Neither switches to alpha blending.
- The value is not checked and not cut to 0 to 1.
- What the brush was already painted on keeps its old alpha. Paint again with `PaintEntity`, `PaintMesh` or `PaintSurface` to show a change.
- The alpha of the entity (`EntityAlpha`) is multiplied with the brush's.
- Blended surfaces are drawn after the solid ones, so they show what is behind them.
- A freed or unknown brush stops the program with `Brush does not exist`.

## See also

- `BrushBlend`
- `BrushColor`
- `EntityAlpha`
- `PaintEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6
lamp = CreateLight()

wall = CreateCube()
ScaleEntity wall, 3, 1.5, 0.2
PositionEntity wall, 0, 0, 1
PaintEntity wall, LoadBrush("../media/stones.png")

glass = CreateCube()
PositionEntity glass, 0, 0, -1
clear = CreateBrush(80, 160, 255)
BrushAlpha clear, 0.5
PaintEntity glass, clear

While Not KeyHit(1)
	x# = 2.2 * Sin(MilliSecs() / 20.0)
	PositionEntity glass, x, 0, -1
	RenderWorld
	Text 10, 10, "A half-transparent blue cube in front of a wall.  Esc: quit"
	Flip
Wend
End
```
