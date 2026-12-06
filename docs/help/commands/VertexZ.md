Gives where a vertex is along Z, in the mesh's own units. Positive is away from a camera that looks along Z, negative is towards it.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.

## Returns

The Z position of the vertex.

## Things to know

- The position is in the mesh's own space, as `AddVertex` and `VertexCoords` set it. Moving or turning the entity does not change it; `PositionMesh`, `RotateMesh`, `ScaleMesh` and `FitMesh` do.
- `VertexCoords` replaces a position, so reading `VertexZ` straight after it gives exactly the number you passed.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexCoords`
- `VertexX`
- `VertexY`
- `MeshDepth`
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

mesh = CreateMesh()
surf = CreateSurface(mesh)
a = AddVertex(surf, -1.5, -1, 0)
b = AddVertex(surf, 0, 1.5, 0)
c = AddVertex(surf, 1.5, -1, 0)
AddTriangle surf, a, b, c
EntityFX mesh, 1 + 16
EntityColor mesh, 255, 200, 0
VertexCoords surf, b, 0, 1.5, 1.25

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "VertexZ of the top corner: " + VertexZ(surf, b)
	Text 10, 58, "Esc: quit"
	Flip
Wend
End
```
