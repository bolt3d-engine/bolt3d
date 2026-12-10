Moves every vertex of a mesh by the same amount, so the shape sits somewhere else around the entity's own position.

## Parameters

- `mesh`: the mesh to change.
- `x#`: how far to move the vertices along X, in the mesh's own units.
- `y#`: how far to move them along Y.
- `z#`: how far to move them along Z.

## Things to know

- This changes the vertices, not the entity. `EntityX`, `EntityY` and `EntityZ` give the same numbers as before, and the shape appears moved because it is now off the entity's centre.
- Because the entity's centre is where it turns, a mesh moved off-centre swings round that point when you `TurnEntity` it. Move the mesh so its middle is on the origin when you want it to spin in place.
- The move is added to any earlier one. Two calls of 1 along X move the vertices by 2 in total.
- `MeshWidth`, `MeshHeight` and `MeshDepth` do not change: the shape has the same size.
- An entity made with `CopyEntity` shares the mesh, so it moves too. A mesh made with `CopyMesh` does not.
- A `mesh` that is not an entity stops the program with `Entity does not exist`. An entity that is not a mesh (a camera, a sprite) stops it with `Entity is not a mesh`.

## See also

- `ScaleMesh`
- `RotateMesh`
- `FitMesh`
- `PositionEntity`
- `CopyMesh`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 4, -9
RotateEntity cam, 25, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

plain = CreateCube()
EntityColor plain, 80, 200, 80

moved = CreateCube()
ScaleMesh moved, 0.5, 0.5, 0.5
PositionMesh moved, 3, 0, 0
EntityColor moved, 255, 160, 0

While Not KeyHit(1)
	TurnEntity plain, 0, 1, 0
	TurnEntity moved, 0, 1, 0
	RenderWorld
	Text 10, 10, "Green: turns in place.  Orange: its mesh sits 3 units from the centre.  Esc: quit"
	Flip
Wend
End
```
