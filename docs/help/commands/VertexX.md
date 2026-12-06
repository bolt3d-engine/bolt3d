Gives where a vertex is along X, in the mesh's own units. Negative is left of the mesh's origin and positive is right.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.

## Returns

The X position of the vertex.

## Things to know

- The position is in the mesh's own space, as `AddVertex` and `VertexCoords` set it. Moving or turning the entity does not change it; `PositionMesh`, `RotateMesh`, `ScaleMesh` and `FitMesh` do.
- A loop over `CountVertices` with `VertexX` finds the mesh's left edge. It is the same number `MeshWidth` measures from.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexCoords`
- `VertexY`
- `VertexZ`
- `MeshWidth`
- `CountVertices`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -5
light = CreateLight()
RotateEntity light, 40, 30, 0

mesh = CreateSphere(8)
EntityColor mesh, 255, 200, 0
PositionMesh mesh, 2, 0, 0
surf = GetSurface(mesh, 1)
left# = 100000
For i = 0 To CountVertices(surf) - 1
	If VertexX(surf, i) < left Then left = VertexX(surf, i)
Next

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "Left-most VertexX after PositionMesh 2, 0, 0: " + left
	Text 10, 58, "Esc: quit"
	Flip
Wend
End
```
