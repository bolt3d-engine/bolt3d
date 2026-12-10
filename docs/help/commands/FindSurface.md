Looks for a surface of a mesh that is painted like a brush, and gives it back, or 0 if there is none. It lets you add to a surface that already exists instead of making another.

## Parameters

- `mesh`: the mesh to search.
- `brush`: the brush to match.

## Returns

The first surface of the mesh whose brush draws the same way as `brush`. 0 when no surface matches, and for a mesh with no surfaces.

## Things to know

- Two brushes match when they have the same colour, alpha, shininess, blend, effects and textures. A surface made with no brush matches a new brush that was given no colour or texture.
- The usual pattern is `surf = FindSurface(mesh, brush)`, then `If surf = 0 Then surf = CreateSurface(mesh, brush)`. A mesh built that way has one surface for each look, however many triangles it holds.
- The brush may be freed afterwards. The surface keeps its own copy.
- A `brush` that is not a brush stops the program with `Brush does not exist`. A `mesh` that is not a mesh stops it with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.

## See also

- `CreateSurface`
- `GetSurface`
- `GetSurfaceBrush`
- `CreateBrush`
- `AddMesh`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -6

mesh = CreateMesh()
red = CreateBrush(255, 60, 60)
green = CreateBrush(60, 255, 60)
For i = 0 To 3
	If i Mod 2 = 0 Then brush = red Else brush = green
	surf = FindSurface(mesh, brush)
	If surf = 0 Then surf = CreateSurface(mesh, brush)
	x# = i * 1.6 - 3
	a = AddVertex(surf, x, -1, 0)
	b = AddVertex(surf, x, 1, 0)
	c = AddVertex(surf, x + 1.4, -1, 0)
	AddTriangle surf, a, b, c
Next
EntityFX mesh, 1 + 16

While Not KeyHit(1)
	RenderWorld
	Text 10, 10, "4 triangles in " + CountSurfaces(mesh) + " surfaces.  Esc: quit"
	Flip
Wend
End
```
