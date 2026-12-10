Creates an empty mesh, a shape with no surfaces, vertices or triangles yet. You build its shape with `CreateSurface`, `AddVertex` and `AddTriangle`.

## Parameters

- `parent`: an entity to attach the mesh to, so that the mesh moves and turns with it. Leave it out, or give 0, for a mesh with no parent.

## Returns

The new mesh, as an entity handle. Use it with the entity commands (`PositionEntity`, `TurnEntity`, `EntityColor`) and the mesh commands.

## Things to know

- Call `Graphics3D` first. Without it the program stops with `3D Graphics mode not set`.
- An empty mesh draws nothing and `MeshWidth`, `MeshHeight` and `MeshDepth` give -20000000 for it. Add a surface, vertices and a triangle before you expect to see it.
- A triangle is drawn on one side only, the side from which its corners run clockwise. Add `EntityFX mesh, 16` to draw both sides.
- A vertex starts with no normal, so a mesh you build by hand is lit by the ambient light only and looks flat and dim until you give it normals with `UpdateNormals`. `EntityFX mesh, 1` draws it at full brightness instead.
- A `parent` that is not an entity stops the program with `Parent entity does not exist`.
- Free the mesh with `FreeEntity` when you no longer need it.

## See also

- `CreateSurface`
- `AddVertex`
- `AddTriangle`
- `UpdateNormals`
- `CopyMesh`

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
c = AddVertex(surf, 1, -1, 0)
AddTriangle surf, a, b, c
EntityFX mesh, 1 + 16
EntityColor mesh, 255, 200, 0

While Not KeyHit(1)
	TurnEntity mesh, 0, 1, 0
	RenderWorld
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
