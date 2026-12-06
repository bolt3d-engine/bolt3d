Adds one vertex, a corner point, to a surface and gives back its number. Triangles are built from vertex numbers.

## Parameters

- `surface`: the surface to add the vertex to.
- `x#`: the position along X, in the mesh's own units.
- `y#`: the position along Y.
- `z#`: the position along Z.
- `u#`: the horizontal position in the texture: 0 is the left edge and 1 the right edge. Leave it out for 0.
- `v#`: the vertical position in the texture: 0 is the top edge and 1 the bottom edge. Leave it out for 0.
- `w#`: not used. It is accepted so that programs written for Blitz3D still compile. Leave it out for 1.

## Returns

The vertex's number in the surface. The first vertex is 0, the next 1, and so on. Pass it to `AddTriangle`, `VertexColor` and the other vertex commands.

## Things to know

- A new vertex is white and opaque, and has the normal 0, 0, 0. The `u#` and `v#` you give are stored in both texture coordinate sets.
- A vertex belongs to one surface. Two triangles that share a corner use the same vertex number. Vertices that must differ at the same place (a sharp edge with its own colour or normal) are separate vertices.
- Vertex colours show only on an entity with `EntityFX 2`. Add it to other effects: `EntityFX 1 + 2` is vertex colours at full brightness.
- Without normals the mesh gets only ambient light: call `UpdateNormals` when the triangles are done, or use `EntityFX 1`.
- A `surface` that is not a surface, or whose mesh was freed, stops the program with `Surface does not exist`.

## See also

- `AddTriangle`
- `CreateSurface`
- `VertexCoords`
- `VertexColor`
- `UpdateNormals`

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
b = AddVertex(surf, -1.5, 1.5, 0)
c = AddVertex(surf, 1.5, -1, 0)
VertexColor surf, a, 255, 0, 0
VertexColor surf, b, 0, 255, 0
VertexColor surf, c, 0, 0, 255
AddTriangle surf, a, b, c
EntityFX mesh, 1 + 2 + 16

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "Vertex numbers: " + a + ", " + b + ", " + c + "   Esc: quit"
	Flip
Wend
End
```
