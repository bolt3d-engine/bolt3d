Tells you how many vertices a surface holds.

## Parameters

- `surface`: the surface to look at. Get one from `GetSurface` or `CreateSurface`.

## Returns

The number of vertices. It is 0 for a new surface. A surface of a cube from `CreateCube` has 24 and the first surface of `CreateSphere(8)` has 151.

## Things to know

- Vertices are numbered from 0 to the count minus 1, the numbers `AddVertex` gives back and the vertex commands take. A number outside that stops those commands with `Vertex index out of range`.
- `ClearSurface` sets the count back to 0, and the next `AddVertex` gives 0 again.
- The count is for one surface only. A mesh with several surfaces has a count for each.
- A `surface` that is not a surface, or whose mesh was freed, stops the program with `Surface does not exist`.

## See also

- `CountTriangles`
- `CountSurfaces`
- `AddVertex`
- `GetSurface`
- `ClearSurface`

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
