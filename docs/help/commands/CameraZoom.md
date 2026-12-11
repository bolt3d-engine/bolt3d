Zooms a camera in or out. A larger number shows less of the scene, larger.

## Parameters

- `camera`: the camera.
- `zoom#`: the zoom factor. 1 is the normal view, 2 shows half the width in twice the size, 0.5 shows twice the width. A camera starts with 1.

## Things to know

- With zoom 1 the view is 90 degrees wide. The width of the view at distance 1 is `2 / zoom`.
- The camera does not move. Objects keep their distance from it, so their perspective does not change the way it does when you move the camera closer.
- `GetCameraZoom` reads a camera's zoom back (Bolt's own command; Blitz3D has none, so a program for Blitz3D keeps the number in a variable).
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `GetCameraZoom`
- `CameraRange`
- `CameraProjMode`
- `CameraViewport`
- `CreateCamera`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 1, -8
light = CreateLight()
RotateEntity light, 40, 30, 0
For i = -2 To 2
	s = CreateSphere(16)
	PositionEntity s, i * 2.5, 0, Abs(i) * 2
	EntityColor s, 120 + i * 40, 200 - Abs(i) * 40, 90
Next

zoom# = 1
While Not KeyHit(1)
	If KeyDown(200) Then zoom = zoom + 0.02
	If KeyDown(208) Then zoom = zoom - 0.02
	If zoom < 0.2 Then zoom = 0.2
	CameraZoom cam, zoom
	RenderWorld
	Text 10, 10, "Up and down: zoom (" + zoom + ").  Esc: quit"
	Flip
Wend
End
```
