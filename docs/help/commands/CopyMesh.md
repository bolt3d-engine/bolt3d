Makes a new mesh with its own copy of another mesh's vertices and triangles. Changing the copy does not change the original.

## Parameters

- `mesh`: the mesh to copy.
- `parent`: an entity to attach the copy to. Leave it out, or give 0, for a copy with no parent.

## Returns

The new mesh, as an entity handle.

## Things to know

- The copy starts at the origin, unturned and unscaled, whatever position, turn and scale the original entity has. The vertices are copied as they are in the mesh.
- `CopyEntity` is different: the entity it makes shares the original's mesh, so `PaintMesh`, `ScaleMesh` and the other mesh commands change both. Use `CopyMesh` when you want to change the shape of one of them.
- Free the copy with `FreeEntity` when you are done.
- Surfaces whose brushes draw the same way (same colour, alpha, shininess, blend, effects and textures) are joined into one surface in the copy. The copy can have fewer surfaces than the original.
- A `mesh` that is not a mesh stops the program with `Entity is not a mesh`, and a bad handle with `Entity does not exist`. A `parent` that is not an entity stops it with `Parent entity does not exist`.

## See also

- `CopyEntity`
- `AddMesh`
- `CreateMesh`
- `ScaleMesh`
- `FreeEntity`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -8
light = CreateLight()
RotateEntity light, 40, 30, 0

original = CreateCube()
EntityColor original, 90, 160, 255
PositionEntity original, -2.5, 0, 0

copy = CopyMesh(original)
ScaleMesh copy, 1, 2, 1
EntityColor copy, 255, 160, 90
PositionEntity copy, 2.5, 0, 0

While Not KeyHit(1)
	TurnEntity original, 0, 1, 0
	TurnEntity copy, 0, 1, 0
	RenderWorld
	Text 10, 10, "Heights: " + MeshHeight(original) + " and " + MeshHeight(copy) + "   Esc: quit"
	Flip
Wend
End
```
