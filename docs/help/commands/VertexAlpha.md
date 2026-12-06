Gives how solid a vertex's colour is: 0 is invisible and 1 is solid.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.

## Returns

The alpha, from 0 (invisible) to 1 (solid).

## Things to know

- Alpha is stored in 256 steps. `VertexColor` with 0.5 gives 127 out of 255 back, which is 0.498039.
- A new vertex is opaque, so it gives 1 until you change it. The alpha draws only on an entity with `EntityFX 2` and `EntityFX 32` together, which is `EntityFX 34`; reading it back works without.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexColor`
- `VertexRed`
- `VertexGreen`
- `VertexBlue`
- `EntityFX`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -5

mesh = CreateMesh()
surf = CreateSurface(mesh)
a = AddVertex(surf, -1.5, -1, 0)
b = AddVertex(surf, 0, 1.5, 0)
c = AddVertex(surf, 1.5, -1, 0)
AddTriangle surf, a, b, c
EntityFX mesh, 1 + 2 + 16 + 32
VertexColor surf, a, 255, 200, 0, 1
VertexColor surf, b, 255, 200, 0, 0.5
VertexColor surf, c, 255, 200, 0, 0.1

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	For i = 0 To 2
		Text 10, 10 + i * 16, "VertexAlpha of vertex " + i + ": " + VertexAlpha(surf, i)
	Next
	Text 10, 58, "Esc: quit"
	Flip
Wend
End
```
