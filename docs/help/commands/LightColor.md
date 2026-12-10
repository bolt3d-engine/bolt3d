Sets the colour of a light. White light shows every colour of the surfaces it hits as they are, and coloured light tints them.

## Parameters

- `light`: the light.
- `red#`: the red part, 0 to 255 for normal brightness.
- `green#`: the green part, 0 to 255 for normal brightness.
- `blue#`: the blue part, 0 to 255 for normal brightness.

## Things to know

- A light starts white (255, 255, 255).
- The parts are not cut to 0 to 255, as in Blitz3D. `LightColor light,510,510,510` lights about twice as bright as white, and a negative part takes light away from that colour.
- The light adds to `AmbientLight` and to the other lights. A surface's colour (`EntityColor`) is multiplied by the sum, so a red light on a blue surface shows almost nothing.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`.

## See also

- `CreateLight`
- `LightRange`
- `AmbientLight`
- `EntityColor`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 20,20,20
cam = CreateCamera()
PositionEntity cam, 0, 2, -7
RotateEntity cam, 12, 0, 0
CameraClsColor cam, 10,10,20
sun = CreateLight()
RotateEntity sun, 45, 30, 0
ground = CreatePlane()
EntityColor ground, 200,200,200
ball = CreateSphere(24)
PositionEntity ball, 0, 1, 0
EntityColor ball, 255,255,255

r = 255 : g = 255 : b = 255
While Not KeyHit(1)
	If KeyHit(2) Then r = 255 : g = 255 : b = 255
	If KeyHit(3) Then r = 255 : g = 80 : b = 60
	If KeyHit(4) Then r = 60 : g = 120 : b = 255
	If KeyHit(5) Then r = 510 : g = 510 : b = 510
	LightColor sun, r, g, b
	RenderWorld
	Text 10, 10, "1 white, 2 red, 3 blue, 4 twice as bright (" + r + "," + g + "," + b + ").  Esc: quit"
	Flip
Wend
End
```
