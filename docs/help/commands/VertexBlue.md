Gives the blue part of a vertex's colour, from 0 to 255.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.

## Returns

The blue amount, a whole number from 0 (none) to 255 (full).

## Things to know

- `LightMesh` adds light to the colours of the vertices, so the blue read afterwards is higher by the blue of that light, up to 255.
- A new vertex is white, so it gives 255 until you colour it. The colour shows on screen only on an entity with `EntityFX 2`; reading it back works without.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexColor`
- `VertexRed`
- `VertexGreen`
- `LightMesh`
- `AddVertex`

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
EntityFX mesh, 1 + 2 + 16
VertexColor surf, a, 100, 100, 100
VertexColor surf, b, 100, 100, 100
VertexColor surf, c, 100, 100, 100
blueWas# = VertexBlue(surf, a)
LightMesh mesh, 0, 0, 90
blueNow# = VertexBlue(surf, a)

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "VertexBlue blueWas LightMesh: " + blueWas
	Text 10, 26, "VertexBlue blueNow LightMesh 0, 0, 90: " + blueNow
	Text 10, 42, "Esc: quit"
	Flip
Wend
End
```
