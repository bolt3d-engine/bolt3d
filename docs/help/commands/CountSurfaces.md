Tells you how many surfaces a mesh has. A surface is a batch of vertices and triangles drawn with one brush.

## Parameters

- `mesh`: the mesh to look at.

## Returns

The number of surfaces. It is 0 for a mesh made by `CreateMesh` that has no surface yet. A cube or a sphere from `CreateCube` or `CreateSphere` has 1.

## Things to know

- Surfaces are numbered from 1 to the count for `GetSurface`, so a loop over all of them runs `For i = 1 To CountSurfaces(mesh)`.
- `CreateSurface` adds one. `AddMesh` and `CopyMesh` add one only where a brush differs from those already there, so the count may be lower than the number of shapes you put in.
- `PaintMesh` does not join or remove surfaces. A mesh with three surfaces still has three after every one is painted with the same brush.
- A `mesh` that is not a mesh stops the program with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.

## See also

- `GetSurface`
- `CreateSurface`
- `CountVertices`
- `CountTriangles`
- `FindSurface`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -6
light = CreateLight()
RotateEntity light, 40, 30, 0

cube = CreateCube()
PositionEntity cube, -1.5, 0, 0
ball = CreateSphere(8)
PositionEntity ball, 1.5, 0, 0
empty = CreateMesh()

While Not KeyHit(1)
	TurnEntity cube, 0.5, 1, 0
	TurnEntity ball, 0, 1, 0
	RenderWorld
	s = GetSurface(cube, 1)
	t = GetSurface(ball, 1)
	Text 10, 10, "Cube: " + CountSurfaces(cube) + " surface, " + CountVertices(s) + " vertices, " + CountTriangles(s) + " triangles"
	Text 10, 30, "Sphere: " + CountSurfaces(ball) + " surface, " + CountVertices(t) + " vertices, " + CountTriangles(t) + " triangles"
	Text 10, 50, "Empty mesh: " + CountSurfaces(empty) + " surfaces.  Esc: quit"
	Flip
Wend
End
```
