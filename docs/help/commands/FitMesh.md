Scales and moves a mesh so that it exactly fills a box. It can stretch the mesh to the box, or keep its proportions.

## Parameters

- `mesh`: the mesh to change.
- `x#`: the left edge of the box (the smallest X), in the mesh's own units.
- `y#`: the bottom edge of the box (the smallest Y).
- `z#`: the near edge of the box (the smallest Z).
- `width#`: the size of the box along X.
- `height#`: the size of the box along Y.
- `depth#`: the size of the box along Z.
- `uniform`: 0 stretches the mesh to fill the box on every axis. Any other value scales every axis by the same amount, the smallest of the three, and centres the mesh in the box. Leave it out for 0.

## Things to know

- The vertices of the mesh are changed. Afterwards `MeshWidth`, `MeshHeight` and `MeshDepth` give `width#`, `height#` and `depth#`. With `uniform`, at least one axis fills the box and the others are the same size or smaller.
- The box is given by its corner and its size, not by two corners. `FitMesh mesh, -1, -1, -1, 2, 2, 2` fits the mesh into the box from -1 to 1 on each axis.
- The normals are changed to match. Every entity that shares the mesh, such as a `CopyEntity` copy, changes too.
- A mesh that is flat along an axis (all its vertices at one Y, for example) cannot be stretched along that axis: its coordinates become not-a-number. In debug mode the debug log says once: `FitMesh produced NaN: the mesh is flat along an axis`.
- A `mesh` that is not a mesh stops the program with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.

## See also

- `ScaleMesh`
- `PositionMesh`
- `MeshWidth`
- `MeshHeight`
- `MeshDepth`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -9
light = CreateLight()
RotateEntity light, 40, 30, 0

stretched = CreateCube()
ScaleMesh stretched, 2, 1, 1
kept = CopyMesh(stretched)
FitMesh stretched, -1, -1, -1, 2, 2, 2
FitMesh kept, -1, -1, -1, 2, 2, 2, True
PositionEntity stretched, -2.5, 0, 0
PositionEntity kept, 2.5, 0, 0
EntityColor stretched, 90, 160, 255
EntityColor kept, 255, 160, 90

While Not KeyHit(1)
	TurnEntity stretched, 0, 1, 0
	TurnEntity kept, 0, 1, 0
	RenderWorld
	Text 10, 10, "Stretched: " + MeshWidth(stretched) + " x " + MeshHeight(stretched) + " x " + MeshDepth(stretched)
	Text 10, 30, "Uniform: " + MeshWidth(kept) + " x " + MeshHeight(kept) + " x " + MeshDepth(kept) + "   Esc: quit"
	Flip
Wend
End
```
