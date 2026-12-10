Makes a new brush, a bundle of surface settings (colour, transparency, shininess, blend, effects and texture layers), and gives back its handle.

## Parameters

- `red#`: how much red, from 0 (none) to 255 (full). Leave it out for 255.
- `green#`: how much green, from 0 to 255. Leave it out for 255.
- `blue#`: how much blue, from 0 to 255. Leave it out for 255.

## Returns

The brush's handle. The brush starts with the colour you gave, fully opaque, with shininess 0, blend 0, no effects and no textures, so `CreateBrush` with no arguments is plain white.

## Things to know

- Open a window with `Graphics3D` first. After `Graphics`, or with no window call at all, the program stops with `3D Graphics mode not set`.
- A brush changes nothing by itself. Put it on something with `PaintEntity`, `PaintMesh` or `PaintSurface`.
- What a brush is painted on keeps its own copy. Changing the brush afterwards, or freeing it, does not change the entity.
- Set the other properties with `BrushColor`, `BrushAlpha`, `BrushShininess`, `BrushBlend`, `BrushFX` and `BrushTexture`.
- Free a brush you no longer need with `FreeBrush`.

## See also

- `BrushColor`
- `PaintEntity`
- `FreeBrush`
- `BrushTexture`
- `LoadBrush`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
CameraClsColor cam, 30, 40, 60
lamp = CreateLight()
cube = CreateCube()

orange = CreateBrush(255, 140, 0)
PaintEntity cube, orange
FreeBrush orange                  ; the cube keeps its own copy

While Not KeyHit(1)
	TurnEntity cube, 0.4, 0.6, 0
	RenderWorld
	Text 10, 10, "An orange brush on a cube.  Esc: quit"
	Flip
Wend
End
```
