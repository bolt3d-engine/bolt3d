Sets the box that decides whether a mesh is in view. The mesh is drawn only while this box is in view, whatever the mesh itself looks like.

## Parameters

- `mesh`: the mesh to change.
- `x#`: the left edge of the box (the smallest X), in the mesh's own units.
- `y#`: the bottom edge of the box (the smallest Y).
- `z#`: the near edge of the box (the smallest Z).
- `width#`: the size of the box along X.
- `height#`: the size of the box along Y.
- `depth#`: the size of the box along Z.

## Things to know

- Normally the box is the one around the mesh's vertices. A box that is smaller than the mesh hides the mesh as soon as the box leaves the view, even while part of the mesh is still on screen. The mesh then disappears at the edge of the screen too early.
- A box that lies outside the view hides the mesh even when the mesh itself is in view.
- The box is given by its corner and its size, in the mesh's own units, and it moves, turns and scales with the entity.
- The change is made to the mesh, so every entity that shares it, such as a `CopyEntity` copy, uses the box.
- `MeshWidth`, `MeshHeight` and `MeshDepth` do not change: they measure the vertices.
- A `mesh` that is not a mesh stops the program with `Entity is not a mesh`, and a bad handle with `Entity does not exist`.

## See also

- `MeshWidth`
- `MeshHeight`
- `MeshDepth`
- `VertexCoords`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
CameraClsColor cam, 20, 30, 50
PositionEntity cam, 0, 0, -6
light = CreateLight()
RotateEntity light, 40, 30, 0

cube = CreateCube()
EntityColor cube, 255, 200, 60

While Not KeyHit(1)
	TurnEntity cube, 0.5, 1, 0
	; The box sits on the cube for one second and behind the camera the next.
	If (MilliSecs() / 1000) Mod 2 = 0
		MeshCullBox cube, -1, -1, -1, 2, 2, 2
		state$ = "on the cube: drawn"
	Else
		MeshCullBox cube, 0, 0, -50, 2, 2, 2
		state$ = "behind the camera: not drawn"
	EndIf
	RenderWorld
	Text 10, 10, "Cull box " + state$ + "   Esc: quit"
	Flip
Wend
End
```
