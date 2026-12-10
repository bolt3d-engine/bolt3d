Switches the fog of a camera on or off. Fog fades distant objects into the fog colour.

## Parameters

- `camera`: the camera.
- `mode`: 1 switches linear fog on. 0 switches it off. A camera starts with it off. Any other value draws without fog too.

## Things to know

- Linear fog is clear up to the near distance of `CameraFogRange` and fully the fog colour from its far distance on, with a straight blend between.
- The fog colour is black until `CameraFogColor` sets it. Set the clear colour to the same colour, or the far objects fade to a colour that does not match the background.
- Fog is computed for each pixel from the distance along the way the camera looks, in both lighting modes.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `CameraFogColor`
- `CameraFogRange`
- `CameraClsColor`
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
CameraFogRange cam, 5, 45
light = CreateLight()
RotateEntity light, 40, 30, 0
For i = 0 To 11
	c = CreateCube()
	PositionEntity c, ((i Mod 2) * 2 - 1) * 2, 1, i * 4
	EntityColor c, 220, 80, 60
Next

fog = 1
While Not KeyHit(1)
	If KeyHit(57) Then fog = 1 - fog
	CameraFogMode cam, fog
	RenderWorld
	Text 10, 10, "Space: fog on or off (now " + fog + ").  Esc: quit"
	Flip
Wend
End
```
