Gives the third texture position of a vertex. In Bolt it is always 1.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.
- `coord_set`: which set of texture coordinates to read, 0 or 1. Leave it out for 0.

## Returns

Always 1.

## Things to know

- Bolt does not store a third texture coordinate. The `w#` of `AddVertex` and `VertexTexCoords` is accepted so that programs written for Blitz3D compile, and it is thrown away.
- The call still checks its arguments: a `coord_set` other than 0 or 1 stops the program with `Texture coordinate set out of range`, an `index` below 0 or past the last vertex stops it with `Vertex index out of range`, and a `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexU`
- `VertexV`
- `VertexTexCoords`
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
v0 = AddVertex(surf, -1.5, -1, 0, 0, 1, 0.25)
v1 = AddVertex(surf, 0, 1.5, 0, 0.5, 0, 0.5)
v2 = AddVertex(surf, 1.5, -1, 0, 1, 1, 0.75)
AddTriangle surf, v0, v1, v2
EntityFX mesh, 1 + 16
EntityColor mesh, 255, 200, 0

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	For i = 0 To 2
		Text 10, 10 + i * 16, "Vertex " + i + ": w " + VertexW(surf, i)
	Next
	Text 10, 60, "Esc: quit"
	Flip
Wend
End
```
