Sets the normal of one vertex: the direction the vertex faces, which the lighting uses.

## Parameters

- `surface`: the surface that holds the vertex.
- `index`: the vertex's number, as `AddVertex` gave it back. The first vertex is 0.
- `nx#`: the X part of the direction.
- `ny#`: the Y part of the direction.
- `nz#`: the Z part of the direction.

## Things to know

- The three numbers are stored as you give them and are not made one unit long. Give a direction of length 1 for normal lighting: 0, 0, -1 for a vertex facing a camera that looks along Z.
- A triangle is lit by the normals of its three vertices, blended across it. Give the three corners the same normal for flat shading, or different ones to make a flat triangle look curved.
- A new vertex has the normal 0, 0, 0, which is lit as black. `UpdateNormals` works out normals from the triangles and replaces all of them, so call it first and give hand-made normals after it.
- `FlipMesh` reverses every normal, and `RotateMesh` and `ScaleMesh` change them to match the new shape.
- An `index` below 0 or past the last vertex stops the program with `Vertex index out of range`. A `surface` that is not a surface, or whose mesh was freed, stops it with `Surface does not exist`.

## See also

- `VertexNX`
- `UpdateNormals`
- `AddVertex`
- `FlipMesh`
- `CreateLight`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -5
light = CreateLight()
RotateEntity light, 0, 60, 0
AmbientLight 20, 20, 20

mesh = CreateMesh()
surf = CreateSurface(mesh)
v0 = AddVertex(surf, -2, -1.5, 0)
v1 = AddVertex(surf, -2, 1.5, 0)
v2 = AddVertex(surf, 2, 1.5, 0)
v3 = AddVertex(surf, 2, -1.5, 0)
AddTriangle surf, v0, v1, v2
AddTriangle surf, v0, v2, v3
EntityColor mesh, 255, 200, 0
EntityFX mesh, 16

angle = 0
While Not KeyHit(1)
	angle = angle + 2
	tilt# = Sin(angle) * 0.8
	For i = 0 To 3
		VertexNormal surf, i, tilt, 0, -1
	Next
	RenderWorld
	Text 10, 10, "Normal: " + tilt + ", 0, -1.  Esc: quit"
	Flip
Wend
End
```
