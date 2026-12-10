Gives the red part of a vertex's colour, from 0 to 255.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.

## Returns

The red amount, a whole number from 0 (none) to 255 (full).

## Things to know

- Red is stored in 8 bits, so a fraction is cut off: after `VertexColor` with 127.9 this gives 127.
- A new vertex is white, so it gives 255 until you colour it. The colour shows on screen only on an entity with `EntityFX 2`; reading it back works without.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexColor`
- `VertexGreen`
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

red# = 0
While Not KeyHit(1)
	red = red + 1
	If red > 255 Then red = 0
	VertexColor surf, a, red, 40, 40
	VertexColor surf, b, red, 40, 40
	VertexColor surf, c, red, 40, 40
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "Red set: " + red + "   VertexRed gives: " + VertexRed(surf, a)
	Text 10, 26, "Esc: quit"
	Flip
Wend
End
```
