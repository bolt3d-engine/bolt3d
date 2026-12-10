Gives the X part of a vertex's normal, which says how far the vertex faces right (positive) or left (negative).

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.

## Returns

The X part of the normal. For a normal of length 1 it runs from -1 to 1.

## Things to know

- A triangle standing in the Y and Z plane faces right or left, so its normals have an X part of 1 or -1. `FlipMesh` changes the sign, as the example shows.
- The numbers are in the mesh's own space. Turning the entity with `TurnEntity` does not change them; `RotateMesh`, `ScaleMesh`, `FlipMesh` and `UpdateNormals` do.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexNormal`
- `UpdateNormals`
- `VertexNY`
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
a = AddVertex(surf, 0, -1.5, -1.5)
b = AddVertex(surf, 0, 1.5, 0)
c = AddVertex(surf, 0, -1.5, 1.5)
AddTriangle surf, a, b, c
UpdateNormals mesh
EntityColor mesh, 255, 200, 0
EntityFX mesh, 16
nxBefore# = VertexNX(surf, a)
FlipMesh mesh
nxAfter# = VertexNX(surf, a)

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "VertexNX before FlipMesh: " + nxBefore
	Text 10, 26, "VertexNX after FlipMesh: " + nxAfter
	Text 10, 58, "Esc: quit"
	Flip
Wend
End
```
