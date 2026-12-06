Sets the colour and transparency of one vertex. The colour fades smoothly across each triangle between its corners.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0.
- `red#`: the red amount, from 0 to 255.
- `green#`: the green amount, from 0 to 255.
- `blue#`: the blue amount, from 0 to 255.
- `alpha#`: how solid the vertex is, from 0 (invisible) to 1 (solid). Leave it out for 1.

## Things to know

- A value outside its range is cut to the nearest end: 300 becomes 255 and -5 becomes 0. Each channel is stored in 8 bits and the part after the point is dropped, so 127.9 is stored as 127. An alpha of 0.5 is stored as 127 of 255.
- Vertex colours show only on an entity with `EntityFX 2`. The alpha counts only when `EntityFX 32` is on as well, so the usual setting is `EntityFX 34`. Without `EntityFX 2` the colours are stored and ignored.
- `LightMesh` adds light to the vertex colours of a whole mesh.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexRed`
- `VertexGreen`
- `VertexBlue`
- `VertexAlpha`
- `EntityFX`
- `LightMesh`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -5

mesh = CreateMesh()
surf = CreateSurface(mesh)
v0 = AddVertex(surf, -1.5, -1.5, 0)
v1 = AddVertex(surf, -1.5, 1.5, 0)
v2 = AddVertex(surf, 1.5, 1.5, 0)
v3 = AddVertex(surf, 1.5, -1.5, 0)
AddTriangle surf, v0, v1, v2
AddTriangle surf, v0, v2, v3
EntityFX mesh, 1 + 2 + 16

angle = 0
While Not KeyHit(1)
	angle = angle + 2
	VertexColor surf, v0, 127 + 127 * Sin(angle), 60, 60
	VertexColor surf, v1, 60, 127 + 127 * Sin(angle + 90), 60
	VertexColor surf, v2, 60, 60, 127 + 127 * Sin(angle + 180)
	VertexColor surf, v3, 127 + 127 * Sin(angle + 270), 127 + 127 * Sin(angle), 60
	RenderWorld
	Text 10, 10, "Four corners, four colours.  Esc: quit"
	Flip
Wend
End
```
