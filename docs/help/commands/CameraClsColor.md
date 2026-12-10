Sets the colour a camera fills its viewport with before it draws the scene. It is the background of the picture.

## Parameters

- `camera`: the camera.
- `red#`: the red part, 0 to 255.
- `green#`: the green part, 0 to 255.
- `blue#`: the blue part, 0 to 255.

## Things to know

- The camera starts with black.
- A part above 255 or below 0 is kept as given, but the screen holds 8 bits for each part, so it is cut to 0 to 255 when the viewport is cleared.
- The colour is only used while the camera clears its colour. After `CameraClsMode cam,0,1` the old picture stays and this colour does nothing.
- It fills the camera's viewport, not the whole window. `CameraViewport` sets the area.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `CameraClsMode`
- `CameraViewport`
- `CameraFogColor`
- `RenderWorld`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
light = CreateLight()
RotateEntity light, 40, 30, 0
cone = CreateCone(16)
EntityColor cone, 240, 220, 60

r = 20 : g = 40 : b = 100
While Not KeyHit(1)
	If KeyHit(2) Then r = Rand(0,255) : g = Rand(0,255) : b = Rand(0,255)
	CameraClsColor cam, r, g, b
	TurnEntity cone, 0, 1, 0.5
	RenderWorld
	Text 10, 10, "1: new random colour (" + r + "," + g + "," + b + ").  Esc: quit"
	Flip
Wend
End
```
