Gives where a vertex is along Y, in the mesh's own units. Positive is above the mesh's origin and negative is below.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.

## Returns

The Y position of the vertex.

## Things to know

- The position is in the mesh's own space, as `AddVertex` and `VertexCoords` set it. Moving or turning the entity does not change it; `PositionMesh`, `RotateMesh`, `ScaleMesh` and `FitMesh` do.
- A cube made with `CreateCube` has 24 vertices, four on each face, so each corner is a separate vertex on three faces and a loop over them meets each height several times.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexCoords`
- `VertexX`
- `VertexZ`
- `MeshHeight`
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

mesh = CreateCube()
EntityColor mesh, 255, 200, 0
ScaleMesh mesh, 1, 1.5, 1
surf = GetSurface(mesh, 1)
top# = -100000
For i = 0 To CountVertices(surf) - 1
	If VertexY(surf, i) > top Then top = VertexY(surf, i)
Next

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "Highest VertexY after ScaleMesh 1, 1.5, 1: " + top
	Text 10, 58, "Esc: quit"
	Flip
Wend
End
```
