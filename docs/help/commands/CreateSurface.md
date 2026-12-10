Adds a new, empty surface to a mesh. A surface is one batch of vertices and triangles that is drawn with one brush, so a mesh needs a separate surface for each look it has.

## Parameters

- `mesh`: the mesh to add the surface to.
- `brush`: a brush that gives the surface its colour, textures and effects. The surface keeps its own copy. Leave it out, or give 0, for a plain white surface.

## Returns

The new surface, as a handle. Pass it to `AddVertex`, `AddTriangle` and the other surface commands.

## Things to know

- A new surface has no vertices and no triangles. It draws nothing until you add both.
- To add to a surface that may already exist, ask `FindSurface` first. `CreateSurface` always makes a new one.
- A `brush` that is not a brush stops the program with `Brush does not exist`.
- A `mesh` that is not a mesh stops the program with `Entity is not a mesh`, and a freed or invalid handle with `Entity does not exist`.
- A surface belongs to its mesh. When the mesh is freed, the surface handle stops working and the commands that use it stop with `Surface does not exist`.

## See also

- `CreateMesh`
- `FindSurface`
- `AddVertex`
- `GetSurface`
- `CreateBrush`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -5

mesh = CreateMesh()
red = CreateBrush(255, 60, 60)
green = CreateBrush(60, 255, 60)

s1 = CreateSurface(mesh, red)
a = AddVertex(s1, -2, -1, 0) : b = AddVertex(s1, -2, 1, 0) : c = AddVertex(s1, 0, -1, 0)
AddTriangle s1, a, b, c

s2 = CreateSurface(mesh, green)
a = AddVertex(s2, 0, 1, 0) : b = AddVertex(s2, 2, 1, 0) : c = AddVertex(s2, 2, -1, 0)
AddTriangle s2, a, b, c
EntityFX mesh, 1 + 16

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "Surfaces: " + CountSurfaces(mesh) + "   Esc: quit"
	Flip
Wend
End
```
