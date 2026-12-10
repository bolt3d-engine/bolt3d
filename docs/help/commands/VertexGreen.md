Gives the green part of a vertex's colour, from 0 to 255.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.

## Returns

The green amount, a whole number from 0 (none) to 255 (full).

## Things to know

- `VertexColor` cuts a value outside 0 to 255 to the nearest end before it stores it, so a green of 300 gives 255 here and a green of -20 gives 0.
- A new vertex is white, so it gives 255 until you colour it. The colour shows on screen only on an entity with `EntityFX 2`; reading it back works without.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexColor`
- `VertexRed`
- `VertexBlue`
- `VertexAlpha`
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
VertexColor surf, a, 0, 300, 0
VertexColor surf, b, 0, -20, 0
VertexColor surf, c, 0, 128, 0
green0# = VertexGreen(surf, a)
green1# = VertexGreen(surf, b)
green2# = VertexGreen(surf, c)

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "Set 300, VertexGreen gives " + green0
	Text 10, 26, "Set -20, VertexGreen gives " + green1
	Text 10, 42, "Set 128, VertexGreen gives " + green2
	Text 10, 58, "Esc: quit"
	Flip
Wend
End
```
