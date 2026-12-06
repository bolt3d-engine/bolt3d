Stretches or shrinks the vertices of a mesh along each axis, which changes the shape itself.

## Parameters

- `mesh`: the mesh to change.
- `x_scale#`: the factor for the X positions of the vertices. 1 keeps the size, 2 doubles it and 0.5 halves it.
- `y_scale#`: the factor for the Y positions.
- `z_scale#`: the factor for the Z positions.

## Things to know

- Vertices are scaled about the point 0, 0, 0 of the mesh. A shape that is not centred there also moves, away from that point when stretched and towards it when shrunk.
- This changes the vertices, so `MeshWidth`, `MeshHeight` and `MeshDepth` give the new sizes. `ScaleEntity` leaves the vertices alone and only changes how the entity is drawn.
- Normals are changed to match the stretch but are not made one unit long again. `UpdateNormals` works them out afresh.
- The factors multiply with earlier calls: 2 and then 3 along X is a factor of 6.
- An entity made with `CopyEntity` shares the mesh, so it changes too. A mesh made with `CopyMesh` does not.
- A `mesh` that is not an entity stops the program with `Entity does not exist`. An entity that is not a mesh stops it with `Entity is not a mesh`.

## See also

- `FitMesh`
- `PositionMesh`
- `RotateMesh`
- `ScaleEntity`
- `MeshWidth`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -8
light = CreateLight()
RotateEntity light, 40, 30, 0

ball = CreateSphere(16)
PositionEntity ball, -2.5, 0, 0
EntityColor ball, 80, 200, 80

egg = CreateSphere(16)
ScaleMesh egg, 0.6, 1.4, 0.6
PositionEntity egg, 2.5, 0, 0
EntityColor egg, 255, 160, 0

While Not KeyHit(1)
	TurnEntity ball, 0, 1, 0
	TurnEntity egg, 0, 1, 0
	RenderWorld
	Text 10, 10, "Egg width " + MeshWidth(egg) + ", height " + MeshHeight(egg) + ".  Esc: quit"
	Flip
Wend
End
```
