Gives the Y part of a vertex's normal, which says how far the vertex faces up (positive) or down (negative).

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.

## Returns

The Y part of the normal. For a normal of length 1 it runs from -1 to 1.

## Things to know

- A floor, a triangle lying flat in the X and Z plane, faces up or down, so its normals have a Y part of 1 or -1. With the corners running clockwise seen from above, the floor faces up.
- `VertexNormal` stores what it is given, so the number read back is not made 1 long: a normal set to 0, 2, 0 gives 2. Only `UpdateNormals` makes normals one unit long.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexNormal`
- `UpdateNormals`
- `VertexNX`
- `VertexNZ`
- `FlipMesh`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -5
light = CreateLight()
RotateEntity light, 40, 30, 0

mesh = CreateMesh()
surf = CreateSurface(mesh)
a = AddVertex(surf, -1.5, 0, -1.5)
b = AddVertex(surf, -1.5, 0, 1.5)
c = AddVertex(surf, 1.5, 0, 1.5)
AddTriangle surf, a, b, c
UpdateNormals mesh
EntityColor mesh, 255, 200, 0
EntityFX mesh, 16
RotateEntity mesh, 30, 0, 0
nyWorked# = VertexNY(surf, a)
VertexNormal surf, a, 0, 2, 0
nyByHand# = VertexNY(surf, a)

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "VertexNY after UpdateNormals: " + nyWorked
	Text 10, 26, "VertexNY after VertexNormal 0, 2, 0: " + nyByHand
	Text 10, 58, "Esc: quit"
	Flip
Wend
End
```
