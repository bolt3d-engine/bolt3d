Sets the colour that distant objects fade into when fog is on.

## Parameters

- `camera`: the camera.
- `red#`: the red part, 0 to 255.
- `green#`: the green part, 0 to 255.
- `blue#`: the blue part, 0 to 255.

## Things to know

- The colour starts black. It shows only while `CameraFogMode` is 1.
- A part above 255 or below 0 is kept as given but the fog is drawn with 8 bits for each part, so it counts as 255 or 0.
- Use the same colour in `CameraClsColor`, so that objects fade into the background and no hard edge shows.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `CameraFogMode`
- `CameraFogRange`
- `CameraClsColor`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 120,120,120
cam = CreateCamera()
PositionEntity cam, 0, 2, -6
RotateEntity cam, 8, 0, 0
CameraFogMode cam, 1
CameraFogRange cam, 5, 45
light = CreateLight()
RotateEntity light, 40, 30, 0
For i = 0 To 11
	c = CreateCube()
	PositionEntity c, ((i Mod 2) * 2 - 1) * 2, 1, i * 4
	EntityColor c, 230, 230, 80
Next

n = 0
While Not KeyHit(1)
	If KeyHit(57) Then n = (n + 1) Mod 3
	If n = 0 Then r = 160 : g = 190 : b = 230
	If n = 1 Then r = 230 : g = 140 : b = 90
	If n = 2 Then r = 20 : g = 20 : b = 30
	CameraFogColor cam, r, g, b
	CameraClsColor cam, r, g, b
	RenderWorld
	Text 10, 10, "Space: next fog colour.  Esc: quit"
	Flip
Wend
End
```
