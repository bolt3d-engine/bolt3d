Copies every surface of one mesh into another, so that the second mesh holds both shapes. The source mesh is not changed.

## Parameters

- `source_mesh`: the mesh to copy from.
- `dest_mesh`: the mesh to add to.

## Things to know

- The vertices are copied as they are in the source mesh. The position, turn and scale of the source entity are not used, so place the shape first with `PositionMesh`, `RotateMesh` and `ScaleMesh`.
- Each surface of the source goes into the first surface of the destination whose brush draws the same way (same colour, alpha, shininess, blend, effects and textures). If there is none, the destination gets a new surface. `CountSurfaces` grows only when the brushes differ.
- The source stays as it is. Free it with `FreeEntity` when you have no more use for it.
- Every entity that shares the destination mesh, such as one made with `CopyEntity`, shows the change.
- A mesh added to itself stops the program with `A mesh cannot be added to itself`. A `source_mesh` or `dest_mesh` that is not a mesh stops it with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.
- In Blitz3D, adding a model to its own `CopyEntity` copy, which shares its mesh, never ends. In Bolt it doubles the mesh.
- In Blitz3D, adding onto a surface that already holds more than 65,535 vertices wraps the triangle numbers and draws wrong triangles. Bolt keeps them whole.

## See also

- `CopyMesh`
- `CreateMesh`
- `PositionMesh`
- `CountSurfaces`
- `FreeEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 2, -9
light = CreateLight()
RotateEntity light, 40, 30, 0

tower = CreateCube()
ScaleMesh tower, 0.6, 1.5, 0.6
roof = CreateCube()
ScaleMesh roof, 1, 0.3, 1
PositionMesh roof, 0, 1.8, 0
AddMesh roof, tower
FreeEntity roof
EntityColor tower, 220, 170, 90

While Not KeyHit(1)
	TurnEntity tower, 0, 1, 0
	RenderWorld
	Text 10, 10, "One mesh with " + CountVertices(GetSurface(tower, 1)) + " vertices.  Esc: quit"
	Flip
Wend
End
```
