Adds a triangle to a surface, joining three of its vertices, and gives back the triangle's number. Triangles are what a mesh is drawn from.

## Parameters

- `surface`: the surface to add the triangle to.
- `v0`: the number `AddVertex` gave the first corner.
- `v1`: the number of the second corner.
- `v2`: the number of the third corner.

## Returns

The triangle's number in the surface. The first triangle is 0, the next 1, and so on. Use it with `TriangleVertex`.

## Things to know

- A triangle is drawn on one side only, the front. The front is the side from which `v0`, `v1` and `v2` run clockwise. Seen from the other side it is invisible, unless the entity has `EntityFX 16`. `FlipMesh` swaps the sides.
- `UpdateNormals` gives each vertex a normal that points out of the front side.
- The corner numbers are not checked. A triangle that names a vertex that does not exist is kept but not drawn, until that vertex is added.
- The corner numbers are stored as 16-bit numbers, so a number above 65535 wraps round: `TriangleVertex` reads back 4464 for 70000.
- The three vertices must belong to the same `surface`. Add the vertices first.
- A `surface` that is not a surface, or whose mesh was freed, stops the program with `Surface does not exist`.

## See also

- `AddVertex`
- `TriangleVertex`
- `CountTriangles`
- `FlipMesh`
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
a = AddVertex(surf, -1, -1, 0)
b = AddVertex(surf, -1, 1, 0)
c = AddVertex(surf, 1, 1, 0)
d = AddVertex(surf, 1, -1, 0)
AddTriangle surf, a, b, c
AddTriangle surf, a, c, d
EntityFX mesh, 1
EntityColor mesh, 120, 220, 120

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "The square is seen from its front only.  Esc: quit"
	Flip
Wend
End
```
