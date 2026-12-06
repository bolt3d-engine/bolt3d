Gives one of a mesh's surfaces, counting from 1. Use it to reach the vertices and triangles of a mesh you did not build yourself, such as a cube or a sphere.

## Parameters

- `mesh`: the mesh to take the surface from.
- `surface_index`: which surface, from 1 to `CountSurfaces(mesh)`. The first surface is 1, not 0.

## Returns

The surface, as a handle. The same surface gives the same handle each time you ask. Pass it to `CountVertices`, `VertexCoords`, `PaintSurface` and the other surface commands.

## Things to know

- A `surface_index` below 1 or above `CountSurfaces(mesh)` stops the program with `Surface Index out of range`. A mesh with no surface stops it for every index.
- The shapes from `CreateCube`, `CreateSphere` and the like have one surface, so `GetSurface(mesh, 1)` is the one to use.
- You do not free a surface. It goes when its mesh is freed, and a handle kept after that stops the program with `Surface does not exist`.
- The order of a loaded model's surfaces can differ from Blitz3D's when it uses several textures. Look a surface up by its brush with `FindSurface` rather than by its number.
- A `mesh` that is not a mesh stops the program with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.

## See also

- `CountSurfaces`
- `CreateSurface`
- `FindSurface`
- `CountVertices`
- `GetSurfaceBrush`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -6

mesh = CreateMesh()
red = CreateBrush(255, 60, 60)
green = CreateBrush(60, 255, 60)
For i = 0 To 2
	If i = 0 Then brush = red Else brush = green
	surf = FindSurface(mesh, brush)
	If surf = 0 Then surf = CreateSurface(mesh, brush)
	x# = i * 1.6 - 2.4
	a = AddVertex(surf, x, -1, 0)
	b = AddVertex(surf, x, 1, 0)
	c = AddVertex(surf, x + 1.4, -1, 0)
	AddTriangle surf, a, b, c
Next
EntityFX mesh, 1 + 16

While Not KeyHit(1)
	RenderWorld
	For i = 1 To CountSurfaces(mesh)
		s = GetSurface(mesh, i)
		Text 10, i * 20 - 10, "Surface " + i + ": " + CountVertices(s) + " vertices, " + CountTriangles(s) + " triangles"
	Next
	Text 10, 50, "Esc: quit"
	Flip
Wend
End
```
