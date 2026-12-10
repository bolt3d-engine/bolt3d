Gives the Z part of a vertex's normal, which says how far the vertex faces away from the camera (positive) or towards it (negative).

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0, and `CountVertices` gives how many there are.

## Returns

The Z part of the normal. For a normal of length 1 it runs from -1 to 1.

## Things to know

- A wall facing a camera that looks along Z has normals with a Z part of -1: the normal points at the viewer, and the viewer sees the corners run clockwise. Seen from behind the same triangle is the other way round.
- A vertex in no triangle gets a normal that is not a number from `UpdateNormals`, and this then gives that, not 0.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexNormal`
- `UpdateNormals`
- `VertexNX`
- `VertexNY`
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
a = AddVertex(surf, -1.5, -1.5, 0)
b = AddVertex(surf, -1.5, 1.5, 0)
c = AddVertex(surf, 1.5, 1.5, 0)
AddTriangle surf, a, b, c
UpdateNormals mesh
EntityColor mesh, 255, 200, 0
EntityFX mesh, 16
nzFront# = VertexNZ(surf, a)

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "VertexNZ of the wall: " + nzFront
	Text 10, 58, "Esc: quit"
	Flip
Wend
End
```
