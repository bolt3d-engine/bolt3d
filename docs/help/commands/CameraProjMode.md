Chooses how a camera projects the world: not at all, in perspective or as a flat orthographic plan. Mode 0 switches the camera's view off without freeing the camera.

## Parameters

- `camera`: the camera.
- `mode`: 0 draws nothing. 1 is perspective, where distant things look smaller. 2 is orthographic, where size does not depend on distance. A camera starts with 1. Any other value is kept and draws as perspective.

## Things to know

- A camera with mode 0 draws nothing, not even its clear colour.
- In orthographic mode the view is `2 * near / zoom` units wide whatever the distance (2 / zoom with the default near of 1), so `CameraZoom` sets how many world units fit across the window. The camera's own distance does not change the size of objects.
- Near and far still cut the scene in orthographic mode (`CameraRange`).
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `CameraZoom`
- `CameraRange`
- `CameraViewport`
- `CreateCamera`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 4, 5, -9
RotateEntity cam, 25, -15, 0
CameraClsColor cam, 25,30,50
light = CreateLight()
RotateEntity light, 40, 30, 0
For i = 0 To 5
	c = CreateCube()
	PositionEntity c, -4 + (i Mod 2) * 3, 0, i * 3
	EntityColor c, 255 - i * 30, 150, 60 + i * 30
Next

mode = 1
While Not KeyHit(1)
	If KeyHit(57) Then mode = 3 - mode
	CameraProjMode cam, mode
	CameraZoom cam, 0.25 + (mode = 1) * 0.75
	RenderWorld
	Text 10, 10, "Space: perspective (1) or orthographic (2), now " + mode + ".  Esc: quit"
	Flip
Wend
End
```
