Tells whether the surfaces of two meshes cross each other, as they stand in the world.

## Parameters

- `mesh_a`: the first mesh.
- `mesh_b`: the second mesh.

## Returns

1 when at least one triangle of one mesh cuts through a triangle of the other. 0 when they do not touch, and also 0 when one mesh lies wholly inside the other, because their surfaces never cross.

## Things to know

- Each mesh is taken where its entity stands: its position, turn and scale are used.
- It answers only yes or no, not where the meshes meet.
- An edge that lies in the plane of the other triangle is ignored.
- A mesh that is not a mesh stops the program with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.

## See also

- `EntityCollided`
- `Collisions`
- `EntityDistance`
- `CreateCube`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -10
light = CreateLight()
RotateEntity light, 40, 30, 0

fixed = CreateCube()
EntityColor fixed, 90, 160, 255
mover = CreateCube()
ScaleEntity mover, 0.4, 2, 0.4

While Not KeyHit(1)
	TurnEntity mover, 0.5, 1, 0
	PositionEntity mover, Sin(MilliSecs() / 15.0) * 3, 0, 0
	If MeshesIntersect(fixed, mover)
		EntityColor mover, 255, 80, 80
		state$ = "crossing"
	Else
		EntityColor mover, 120, 255, 120
		state$ = "not crossing"
	EndIf
	RenderWorld
	Text 10, 10, "The tall block and the cube are " + state$ + "   Esc: quit"
	Flip
Wend
End
```
