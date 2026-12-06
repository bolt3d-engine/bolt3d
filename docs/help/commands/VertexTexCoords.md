Sets where one vertex picks its colour from a texture, which stretches, shifts or tiles the texture over the mesh.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0.
- `u#`: the horizontal position in the texture. 0 is the left edge and 1 the right edge. Above 1 the texture repeats.
- `v#`: the vertical position in the texture. 0 is the top edge and 1 the bottom edge.
- `w#`: not used. It is accepted so that programs written for Blitz3D compile. Leave it out for 1.
- `coord_set`: which set of texture coordinates to change, 0 or 1. Leave it out for 0.

## Things to know

- A vertex holds two sets of texture coordinates. `AddVertex` puts the same `u#` and `v#` in both. A texture reads set 0 unless `TextureCoords` tells it to read set 1, so two textures on one mesh can be placed differently.
- Changing only the `u#` and `v#` of the corners and leaving the rest moves the picture on the mesh. Add a little to every `u#` each frame to scroll it, as the example does.
- A `coord_set` other than 0 or 1 stops the program with `Texture coordinate set out of range`. An `index` below 0 or past the last vertex stops it with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexU`
- `VertexV`
- `AddVertex`
- `TextureCoords`
- `EntityTexture`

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
v0 = AddVertex(surf, -2, -1.5, 0)
v1 = AddVertex(surf, -2, 1.5, 0)
v2 = AddVertex(surf, 2, 1.5, 0)
v3 = AddVertex(surf, 2, -1.5, 0)
AddTriangle surf, v0, v1, v2
AddTriangle surf, v0, v2, v3
EntityTexture mesh, tex
EntityFX mesh, 1 + 16

shift# = 0
While Not KeyHit(1)
	shift = shift + 0.01
	VertexTexCoords surf, v0, shift, 1
	VertexTexCoords surf, v1, shift, 0
	VertexTexCoords surf, v2, shift + 2, 0
	VertexTexCoords surf, v3, shift + 2, 1
	RenderWorld
	Text 10, 10, "The texture slides along the mesh.  Esc: quit"
	Flip
Wend
End
```
