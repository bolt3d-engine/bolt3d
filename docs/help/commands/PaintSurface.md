Gives one surface of a mesh a brush, so that part of the mesh takes the brush's colour, texture and other looks.

## Parameters

- `surface`: the surface to paint, as `CreateSurface` or `GetSurface` gave it.
- `brush`: the brush to copy onto the surface, as `CreateBrush` or `LoadBrush` gave it.

## Things to know

- The surface keeps its own copy of the brush. You can change the brush with `BrushColor` or free it with `FreeBrush` afterwards, and the surface stays as painted.
- The new brush replaces the old one completely. A colour or texture the surface had before is gone unless the new brush holds it too.
- Only this surface changes. The other surfaces of the mesh keep their brushes, which is how one mesh gets parts in different colours. `PaintMesh` paints all surfaces at once.
- An entity made with `CopyEntity` shares the mesh, so it shows the new paint too. A mesh made with `CopyMesh` has surfaces of its own and does not change.
- A `surface` that is not a surface, or whose mesh was freed, stops the program with `Surface does not exist`. A `brush` that is not a brush stops it with `Brush does not exist`.

## See also

- `PaintMesh`
- `PaintEntity`
- `CreateBrush`
- `GetSurfaceBrush`
- `FreeBrush`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -5

mesh = CreateMesh()
left = CreateSurface(mesh)
a = AddVertex(left, -2, -1, 0)
b = AddVertex(left, -2, 1, 0)
c = AddVertex(left, 0, 1, 0)
d = AddVertex(left, 0, -1, 0)
AddTriangle left, a, b, c
AddTriangle left, a, c, d
right = CreateSurface(mesh)
a = AddVertex(right, 0, -1, 0)
b = AddVertex(right, 0, 1, 0)
c = AddVertex(right, 2, 1, 0)
d = AddVertex(right, 2, -1, 0)
AddTriangle right, a, b, c
AddTriangle right, a, c, d
EntityFX mesh, 1 + 16

brush = CreateBrush(255, 80, 0)
PaintSurface left, brush
BrushColor brush, 0, 160, 255
PaintSurface right, brush
FreeBrush brush

While Not KeyHit(1)
	TurnEntity mesh, 0, 0.5, 0
	RenderWorld
	Text 10, 10, "Two surfaces, two brushes.  Esc: quit"
	Flip
Wend
End
```
