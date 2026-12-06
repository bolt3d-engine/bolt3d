Gives a new brush that is a copy of a surface's brush, with its colour, textures and effects. Use it to paint something else the same way.

## Parameters

- `surface`: the surface to take the brush from.

## Returns

A new brush, as a handle. Changing it does not change the surface. Use `PaintSurface`, `PaintMesh` or `PaintEntity` to apply it.

## Things to know

- The brush is yours: free it with `FreeBrush` when you have used it.
- A surface made with no brush gives a plain white brush.
- A `surface` that is not a surface, or whose mesh was freed, stops the program with `Surface does not exist`.

## See also

- `PaintEntity`
- `PaintSurface`
- `FreeBrush`
- `CreateBrush`
- `GetSurface`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -8
light = CreateLight()
RotateEntity light, 40, 30, 0

paint = CreateBrush(230, 90, 60)
left = CreateCube()
PaintMesh left, paint
FreeBrush paint
PositionEntity left, -2.5, 0, 0

right = CreateCube()
PositionEntity right, 2.5, 0, 0
copy = GetSurfaceBrush(GetSurface(left, 1))
PaintEntity right, copy
FreeBrush copy

While Not KeyHit(1)
	TurnEntity left, 0.5, 1, 0
	TurnEntity right, 0.5, 1, 0
	RenderWorld
	Text 10, 10, "The right cube is painted with a copy of the left one's brush.  Esc: quit"
	Flip
Wend
End
```
