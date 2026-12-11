Returns the zoom of a camera, as `CameraZoom` last set it. This command is Bolt's own and does not exist in Blitz3D.

## Parameters

- `camera`: the camera.

## Returns

The camera's zoom factor. A new camera gives 1. After `CameraZoom cam, 2.5` it gives 2.5; the number comes back as it was given, even 0 or a negative one.

## Things to know

- Each camera has its own zoom. `MirrorEntity` places a camera but does not copy the zoom, so a mirror camera keeps its own. Use `CameraZoom eye, GetCameraZoom(cam)` after the main camera's zoom changes.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `CameraZoom`
- `MirrorEntity`
- `CameraViewport`
- `CreateCamera`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 1, -6
light = CreateLight()
RotateEntity light, 40, 30, 0
box = CreateCube()
EntityColor box, 220, 120, 60

While Not KeyHit(1)
	If KeyDown(200) Then CameraZoom cam, GetCameraZoom(cam) * 1.02
	If KeyDown(208) Then CameraZoom cam, GetCameraZoom(cam) / 1.02
	TurnEntity box, 0.5, 1, 0
	RenderWorld
	Text 10, 10, "Zoom: " + GetCameraZoom(cam)
	Text 10, 30, "Up and down: zoom in and out.  Esc: quit"
	Flip
Wend
End
```
