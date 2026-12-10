Gives every surface of a mesh a copy of a brush, so the whole mesh takes its colour, textures and effects.

## Parameters

- `mesh`: the mesh to paint.
- `brush`: the brush to copy onto each surface. The mesh keeps copies, so the brush can be freed or changed afterwards.

## Things to know

- The brush goes on the surfaces, so every entity that shares the mesh, such as a `CopyEntity` copy, changes too. Use `PaintEntity` to paint one entity only.
- The mesh keeps its surfaces: a mesh with three surfaces still has three after it is painted. Paint one surface with `PaintSurface`.
- A brush with no colour set is white, so painting with a new `CreateBrush` gives a plain white mesh.
- A `brush` that is not a brush stops the program with `Brush does not exist`. A `mesh` that is not a mesh stops it with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.

## See also

- `PaintEntity`
- `PaintSurface`
- `CreateBrush`
- `BrushColor`
- `CopyMesh`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -8
light = CreateLight()
RotateEntity light, 40, 30, 0

one = CreateCube()
PositionEntity one, -2.5, 0, 0
two = CopyEntity(one)
PositionEntity two, 2.5, 0, 0
three = CopyMesh(one)
PositionEntity three, 0, 2.5, 0

brush = CreateBrush(90, 200, 120)
PaintMesh one, brush
FreeBrush brush

While Not KeyHit(1)
	TurnEntity one, 0.5, 1, 0
	TurnEntity two, 0.5, 1, 0
	TurnEntity three, 0.5, 1, 0
	RenderWorld
	Text 10, 10, "Green: painted mesh and its CopyEntity copy.  White: CopyMesh made earlier.  Esc: quit"
	Flip
Wend
End
```
