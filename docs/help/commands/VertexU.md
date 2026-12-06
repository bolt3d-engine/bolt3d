Gives the horizontal texture position of a vertex: 0 is the left edge of the texture and 1 the right edge.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.
- `coord_set`: which set of texture coordinates to read, 0 or 1. Leave it out for 0.

## Returns

The U value. Above 1 it reaches into the next repeat of the texture, as the right-hand corners of the example do with 2.

## Things to know

- `AddVertex` stores its `u#` and `v#` in both coordinate sets and `VertexTexCoords` changes one set. A texture reads set 0 unless `TextureCoords` tells it to read set 1.
- A `coord_set` other than 0 or 1 stops the program with `Texture coordinate set out of range`.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexV`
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
PositionEntity cam, 0, 0, -5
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
	Text 10, 10, "VertexU of the left-bottom corner: " + VertexU(surf, v0)
	Text 10, 26, "VertexU of the right-bottom corner: " + VertexU(surf, v3)
	Text 10, 58, "Esc: quit"
	Flip
Wend
End
```
