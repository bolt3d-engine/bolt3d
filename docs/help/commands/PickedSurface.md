Returns the surface of the mesh that the last pick hit by its triangles.

## Returns

The handle of the surface, as `GetSurface` gives it. It is 0 before the first polygon hit and for a freed mesh.

## Things to know

- Only a hit on an entity with pick mode 2 (triangles, see `EntityPickMode`) sets it. After a hit on a sphere or a box, and after a miss, it still holds the surface of the last polygon hit.
- `PickedTriangle` is the triangle within this surface.
- In Blitz3D a freed mesh's old pointer comes back; here it is 0.

## See also

- `PickedTriangle`
- `GetSurface`
- `PickedEntity`
- `EntityPickMode`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 1, -12
RotateEntity cam, 0, 14, 0
light = CreateLight()
RotateEntity light, 40, 30, 0

cube = CreateCube()
PositionEntity cube, -3, 0, 0
EntityColor cube, 200, 80, 60
EntityPickMode cube, 2

ball = CreateSphere(16)
PositionEntity ball, 3, 0, 0
EntityColor ball, 80, 130, 200
EntityPickMode ball, 1

mark = CreateSphere(8)
ScaleEntity mark, 0.15, 0.15, 0.15
EntityColor mark, 255, 230, 0
EntityOrder mark, -1

While Not KeyHit(1)
	If KeyDown(203) Then TurnEntity cam, 0, 0.5, 0
	If KeyDown(205) Then TurnEntity cam, 0, -0.5, 0

	hit = CameraPick(cam, 320, 240)
	If hit Then
		ShowEntity mark
		PositionEntity mark, PickedX(), PickedY(), PickedZ()
	Else
		HideEntity mark
	EndIf

	RenderWorld
	Line 310, 240, 330, 240
	Line 320, 230, 320, 250
	Text 10, 10, "PickedSurface: " + PickedSurface()
	Text 10, 30, "Surface 1 of the cube: " + GetSurface(cube, 1)
	Text 10, 50, "Left, right: turn the camera.  Esc: quit"
	Flip
Wend
End
```
