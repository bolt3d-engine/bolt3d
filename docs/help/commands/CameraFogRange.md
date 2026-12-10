Sets the two distances that bound the fog: where it starts and where it is thick enough to hide everything.

## Parameters

- `camera`: the camera.
- `near#`: the distance where the fog starts, in world units along the way the camera looks. A camera starts with 1.
- `far#`: the distance from which an object is wholly the fog colour. A camera starts with 1000.

## Things to know

- The fog blends in a straight line between the two distances. Closer than `near` an object has no fog.
- It has an effect only while `CameraFogMode` is 1.
- The range is separate from `CameraRange`: an object beyond the fog's `far` is still drawn, as a flat patch of the fog colour, until the camera's own far distance cuts it off.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `CameraFogMode`
- `CameraFogColor`
- `CameraRange`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 120,120,120
cam = CreateCamera()
PositionEntity cam, 0, 2, -6
RotateEntity cam, 8, 0, 0
CameraClsColor cam, 150,170,200
CameraFogColor cam, 150,170,200
CameraFogMode cam, 1
light = CreateLight()
RotateEntity light, 40, 30, 0
For i = 0 To 11
	c = CreateCube()
	PositionEntity c, ((i Mod 2) * 2 - 1) * 2, 1, i * 4
	EntityColor c, 220, 80, 60
Next

far# = 45
While Not KeyHit(1)
	If KeyDown(200) Then far = far + 0.5
	If KeyDown(208) Then far = far - 0.5
	If far < 8 Then far = 8
	CameraFogRange cam, 5, far
	RenderWorld
	Text 10, 10, "Up and down: fog far distance (" + far + ").  Esc: quit"
	Flip
Wend
End
```
