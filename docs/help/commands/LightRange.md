Sets how far a point light or a spot light reaches. Its strength falls off with distance at every distance, not only beyond `range`.

## Parameters

- `light`: the light.
- `range#`: the distance in world units. A light starts with 1000. A small range gives a small pool of light around the lamp.

## Things to know

- The light's strength is `range` divided by the distance, at every distance: at twice `range` it gives half its strength, at four times a quarter. Nearer than `range` it is stronger than the light's colour, until the lit colour reaches full white.
- It affects point lights and spot lights. A directional light, the kind `CreateLight` makes by default, has no position and ignores it.
- With the default 1000 a lamp lights a whole small scene. Set a smaller range such as 5 or 10 for a lamp that lights only its surroundings.
- Lighting is worked out at the corners of each triangle. A large flat surface lit by a short-range lamp can look flat. Use `LightingMode 1` to light every pixel.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`.

## See also

- `LightColor`
- `LightConeAngles`
- `LightingMode`
- `CreateLight`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 15,15,15
LightingMode 1
cam = CreateCamera()
PositionEntity cam, 0, 4, -9
RotateEntity cam, 25, 0, 0
CameraClsColor cam, 5,5,15
lamp = CreateLight(2)
PositionEntity lamp, 0, 2, 0
ground = CreatePlane()
EntityColor ground, 220,220,220
For i = -2 To 2
	c = CreateCube()
	PositionEntity c, i * 2.5, 1, 2
	EntityColor c, 230, 200, 120
Next

range# = 4
While Not KeyHit(1)
	If KeyDown(200) Then range = range + 0.1
	If KeyDown(208) Then range = range - 0.1
	If range < 0.5 Then range = 0.5
	LightRange lamp, range
	RenderWorld
	Text 10, 10, "Up and down: light range (" + range + ").  Esc: quit"
	Flip
Wend
End
```
