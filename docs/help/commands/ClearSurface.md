Removes the vertices, the triangles, or both from a surface, so that you can build it again. The surface itself, and its brush, stay.

## Parameters

- `surface`: the surface to empty.
- `clear_vertices`: 1 removes every vertex. 0 keeps them. Leave it out for 1.
- `clear_triangles`: 1 removes every triangle. 0 keeps them. Leave it out for 1.

## Things to know

- With both left out, the surface is empty, as when `CreateSurface` made it.
- To keep the vertices and build new triangles from them, give `clear_vertices` as 0.
- A triangle that is kept after its vertices are removed is not drawn, and a vertex number it names is read as missing until a vertex with that number is added again.
- Vertex numbers start again from 0 after the vertices are removed.
- The brush stays on the surface. `CountSurfaces` is not changed.
- A `surface` that is not a surface, or whose mesh was freed, stops the program with `Surface does not exist`.

## See also

- `CreateSurface`
- `AddVertex`
- `AddTriangle`
- `CountVertices`
- `CountTriangles`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -5

mesh = CreateMesh()
surf = CreateSurface(mesh)
EntityFX mesh, 1 + 16
EntityColor mesh, 255, 200, 0
size# = 0
frame = 0

While Not KeyHit(1)
	If frame Mod 60 = 0
		size = size + 0.5
		If size > 2 Then size = 0.5
		ClearSurface surf
		a = AddVertex(surf, -size, -size, 0)
		b = AddVertex(surf, -size, size, 0)
		c = AddVertex(surf, size, -size, 0)
		AddTriangle surf, a, b, c
	EndIf
	frame = frame + 1
	RenderWorld
	Text 10, 10, "Vertices: " + CountVertices(surf) + "  Triangles: " + CountTriangles(surf) + "  Esc: quit"
	Flip
Wend
End
```
