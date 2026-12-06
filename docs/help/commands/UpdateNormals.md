Works out the normals of every vertex of a mesh from its triangles, so the mesh is lit smoothly.

## Parameters

- `mesh`: the mesh to work on.

## Things to know

- A normal is the direction a vertex faces, and lighting needs it. Vertices made with `AddVertex` start with the normal 0, 0, 0 and are lit as black until you call this or draw with `EntityFX 1`.
- Each vertex gets the average direction of the triangles that touch its position, made one unit long. Vertices at the same position share that average even when they are separate vertices, so a cube built with its own vertices on every face comes out with rounded, smooth shading. Give such edges their own normals with `VertexNormal` instead.
- Call it after the last `AddTriangle` and after any `VertexCoords`. It does nothing when no vertex position and no triangle has changed since its last call, so normals you set with `VertexNormal` in between are kept.
- A vertex that no triangle touches, or whose triangles cancel out, gets a normal that is not a number. In debug mode a warning about this is written to the debug log, once.
- Cubes, spheres and the other shapes that Bolt makes already have normals.
- A `mesh` that is not an entity stops the program with `Entity does not exist`. An entity that is not a mesh stops it with `Entity is not a mesh`.

## See also

- `VertexNormal`
- `VertexNX`
- `AddTriangle`
- `FlipMesh`
- `EntityFX`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -6
light = CreateLight()
RotateEntity light, 40, 30, 0

mesh = CreateMesh()
surf = CreateSurface(mesh)
a = AddVertex(surf, -1.5, -1, 0)
b = AddVertex(surf, 0, 1.5, 0)
c = AddVertex(surf, 1.5, -1, 0)
d = AddVertex(surf, 0, -1, 1.5)
AddTriangle surf, a, b, c
AddTriangle surf, a, d, b
AddTriangle surf, b, d, c
AddTriangle surf, a, c, d
EntityColor mesh, 255, 200, 0

was$ = "Normal before: " + VertexNX(surf, a) + ", " + VertexNY(surf, a) + ", " + VertexNZ(surf, a)
UpdateNormals mesh
now$ = "Normal after: " + VertexNX(surf, a) + ", " + VertexNY(surf, a) + ", " + VertexNZ(surf, a)

While Not KeyHit(1)
	TurnEntity mesh, 0.5, 1, 0
	RenderWorld
	Text 10, 10, was$
	Text 10, 26, now$
	Text 10, 42, "Esc: quit"
	Flip
Wend
End
```
