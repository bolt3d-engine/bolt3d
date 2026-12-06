Moves one vertex of a surface to a new position, which reshapes the mesh.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0.
- `x#`: the new position along X, in the mesh's own units.
- `y#`: the new position along Y.
- `z#`: the new position along Z.

## Things to know

- The position is absolute: it replaces the old one, it does not add to it. `PositionMesh` moves all vertices together.
- The vertex's normal is left as it was. After you reshape a mesh that is lit, call `UpdateNormals` or set the normals with `VertexNormal`, or the shading no longer follows the shape.
- You can call it every frame to animate a mesh, as the example does.
- The mesh's size, `MeshWidth` and the others, follows the new positions.
- An entity made with `CopyEntity` shares the mesh and shows the change too.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexX`
- `AddVertex`
- `PositionMesh`
- `UpdateNormals`
- `VertexNormal`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -6

mesh = CreateMesh()
surf = CreateSurface(mesh)
For i = 0 To 10
	AddVertex surf, i * 0.6 - 3, 1, 0
	AddVertex surf, i * 0.6 - 3, -1, 0
Next
For i = 0 To 9
	AddTriangle surf, i * 2, i * 2 + 2, i * 2 + 1
	AddTriangle surf, i * 2 + 1, i * 2 + 2, i * 2 + 3
Next
EntityFX mesh, 1 + 16
EntityColor mesh, 255, 200, 0

t = 0
While Not KeyHit(1)
	t = t + 4
	For i = 0 To 10
		wave# = Sin(t + i * 36) * 0.8
		VertexCoords surf, i * 2, i * 0.6 - 3, 1 + wave, 0
		VertexCoords surf, i * 2 + 1, i * 0.6 - 3, -1 + wave, 0
	Next
	RenderWorld
	Text 10, 10, "Vertices moved every frame.  Esc: quit"
	Flip
Wend
End
```
