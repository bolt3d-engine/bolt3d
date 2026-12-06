Gives the vertical texture position of a vertex: 0 is the top edge of the texture and 1 the bottom edge.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.
- `coord_set`: which set of texture coordinates to read, 0 or 1. Leave it out for 0.

## Returns

The V value. 0 is the top of the picture, so a quad whose top corners have 0 shows the picture the right way up.

## Things to know

- `AddVertex` stores its `u#` and `v#` in both coordinate sets and `VertexTexCoords` changes one set. A texture reads set 0 unless `TextureCoords` tells it to read set 1.
- A `coord_set` other than 0 or 1 stops the program with `Texture coordinate set out of range`.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexU`
- `VertexW`
- `VertexTexCoords`
- `TextureCoords`
- `AddVertex`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -5

tex = LoadTexture("../media/stones.png")

mesh = CreateMesh()
surf = CreateSurface(mesh)
v0 = AddVertex(surf, -2, -1.5, 0, 0, 1)
v1 = AddVertex(surf, -2, 1.5, 0, 0, 0)
v2 = AddVertex(surf, 2, 1.5, 0, 2, 0)
v3 = AddVertex(surf, 2, -1.5, 0, 2, 1)
AddTriangle surf, v0, v1, v2
AddTriangle surf, v0, v2, v3
EntityTexture mesh, tex
EntityFX mesh, 1 + 16

While Not KeyHit(1)
	TurnEntity mesh, 0, 0.5, 0
	RenderWorld
	Text 10, 10, "VertexV of the top-left corner: " + VertexV(surf, v1)
	Text 10, 26, "VertexV of the bottom-left corner: " + VertexV(surf, v0)
	Text 10, 58, "Esc: quit"
	Flip
Wend
End
```
