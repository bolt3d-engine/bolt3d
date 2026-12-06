Tells you which vertex sits at one corner of a triangle of a surface.

## Parameters

- `surface`: the surface that holds the triangle.
- `index`: the triangle's number. The first triangle added is 0. `CountTriangles` gives how many there are.
- `vertex`: the corner, 0, 1 or 2.

## Returns

The number of the vertex at that corner, the same number `AddVertex` gave back. Use it with `VertexX` and the other vertex commands to read where the corner is.

## Things to know

- The corners are in the order `AddTriangle` was given them. A triangle is drawn on the side where its corners 0, 1 and 2 run clockwise. `FlipMesh` swaps corners 1 and 2 of every triangle.
- A vertex number is kept in 16 bits, so a number above 65535 comes back with 65536 taken off it. `AddTriangle` with 70000 gives 4464.
- An `index` below 0 or past the last triangle stops the program with `Triangle index out of range`. A `vertex` other than 0, 1 or 2 stops it with `Triangle corner out of range`.
- A `surface` that is not a surface, or whose mesh was freed, stops the program with `Surface does not exist`.

## See also

- `AddTriangle`
- `CountTriangles`
- `VertexX`
- `FlipMesh`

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
EntityFX mesh, 1 + 16
EntityColor mesh, 255, 200, 0

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	For t = 0 To CountTriangles(surf) - 1
		Text 10, 10 + t * 16, "Triangle " + t + ": " + TriangleVertex(surf, t, 0) + ", " + TriangleVertex(surf, t, 1) + ", " + TriangleVertex(surf, t, 2)
	Next
	Text 10, 50, "Esc: quit"
	Flip
Wend
End
```
