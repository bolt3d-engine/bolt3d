Gives the size of a mesh along the X axis: the distance between its lowest and its highest vertex, in the mesh's own units.

## Parameters

- `mesh`: the mesh to measure.

## Returns

The size along X as a number. A mesh with no vertices gives -20000000.

## Things to know

- The size is of the vertices as they are in the mesh. `ScaleEntity` does not change it, and neither does `PositionEntity` or `TurnEntity`. `ScaleMesh`, `FitMesh` and `VertexCoords` do. To get the size on screen, multiply by the entity's scale.
- `CreateCube` gives 2 on each axis.
- `MeshCullBox` does not change it.
- A `mesh` that is not a mesh stops the program with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.

## See also

- `MeshHeight`
- `MeshDepth`
- `FitMesh`
- `ScaleMesh`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -9
light = CreateLight()
RotateEntity light, 40, 30, 0

block = CreateCube()
ScaleMesh block, 3, 1, 0.5
EntityColor block, 90, 160, 255

While Not KeyHit(1)
	TurnEntity block, 0, 1, 0.3
	ScaleEntity block, 1 + 0.3 * Sin(MilliSecs() / 10), 1, 1
	RenderWorld
	Text 10, 10, "Width " + MeshWidth(block) + "  height " + MeshHeight(block) + "  depth " + MeshDepth(block)
	Text 10, 30, "They stay the same while the entity is scaled.  Esc: quit"
	Flip
Wend
End
```
