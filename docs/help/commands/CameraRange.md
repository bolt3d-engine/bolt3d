Sets the nearest and the farthest distance at which a camera draws. Anything closer than `near` or farther than `far` is cut off.

## Parameters

- `camera`: the camera.
- `near#`: the nearest distance drawn, in world units along the way the camera looks. A camera starts with 1.
- `far#`: the farthest distance drawn, in world units. A camera starts with 1000.

## Things to know

- `near` must be above 0 and `far` must differ from `near`. A camera with a `near` of 0 or less, or a `far` equal to `near`, draws nothing at all, not even its clear colour.
- In Blitz3D the clip distance is the same, but the edge where an object is cut can differ by a few pixels.
- `CameraFogRange` is separate. Fog does not move the cut-off.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `CameraZoom`
- `CameraFogRange`
- `CameraProjMode`
- `CameraViewport`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 90,90,90
cam = CreateCamera()
CameraClsColor cam, 20,30,60
PositionEntity cam, 0, 3, -10
RotateEntity cam, 12, 0, 0
light = CreateLight()
RotateEntity light, 40, 30, 0
For i = 0 To 9
	c = CreateCube()
	PositionEntity c, ((i Mod 2) * 2 - 1) * 2, 0, i * 5
	EntityColor c, 255 - i * 20, 120, 40 + i * 20
Next

far# = 40
While Not KeyHit(1)
	If KeyDown(200) Then far = far + 0.5
	If KeyDown(208) Then far = far - 0.5
	If far < 5 Then far = 5
	CameraRange cam, 1, far
	RenderWorld
	Text 10, 10, "Up and down: far distance (" + far + ").  Esc: quit"
	Flip
Wend
End
```
