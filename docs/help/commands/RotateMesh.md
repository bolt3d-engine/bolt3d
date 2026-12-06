Turns every vertex of a mesh around the mesh's own origin, so the shape itself points a new way.

## Parameters

- `mesh`: the mesh to change.
- `pitch#`: the turn about the X axis, in degrees.
- `yaw#`: the turn about the Y axis, in degrees.
- `roll#`: the turn about the Z axis, in degrees.

## Things to know

- This changes the vertices and their normals, not the entity. `EntityPitch`, `EntityYaw` and `EntityRoll` give the same angles as before. A cylinder turned 90 degrees on its roll lies on its side, and the entity still has a rotation of 0.
- The turn is about the point 0, 0, 0 of the mesh, not about the middle of the shape. A shape that is off that point moves round it.
- The turn is added to the shape as it is now, so two calls of 45 degrees on the same axis make 90.
- Use it to correct a shape built or loaded pointing the wrong way, so that the entity commands then work with the direction you want, for example `MoveEntity` along Z.
- An entity made with `CopyEntity` shares the mesh, so it turns too. A mesh made with `CopyMesh` does not.
- A `mesh` that is not an entity stops the program with `Entity does not exist`. An entity that is not a mesh stops it with `Entity is not a mesh`.

## See also

- `PositionMesh`
- `ScaleMesh`
- `FlipMesh`
- `RotateEntity`
- `CreateCylinder`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -9
light = CreateLight()
RotateEntity light, 40, 30, 0

upright = CreateCylinder(16)
PositionEntity upright, -2.5, 0, 0
EntityColor upright, 80, 200, 80

onside = CreateCylinder(16)
RotateMesh onside, 0, 0, 90
PositionEntity onside, 2.5, 0, 0
EntityColor onside, 255, 160, 0

While Not KeyHit(1)
	TurnEntity upright, 0, 1, 0
	TurnEntity onside, 0, 1, 0
	RenderWorld
	Text 10, 10, "Both entities turn the same way.  The right mesh was rotated.  Esc: quit"
	Flip
Wend
End
```
