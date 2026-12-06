Chooses how the world is lit: per vertex, as Blitz3D does it, or per pixel, which is smoother.

## Parameters

- `mode`: 0 lights per vertex. 1 lights per pixel, with the same light formula.

## Things to know

- It takes effect from the next render on.
- `Graphics3D` starts each world from the command-line option `--pixel-lighting`, which is off by default.
- Some surfaces are always lit per pixel, whatever the mode says. These are surfaces with a normal map, a specular map, a distortion or fresnel layer, a texture placed by screen or world position (`TextureCoords` 2 or 3), sway, or shadows from a light that reaches them.
- Any other mode stops the program with `LightingMode must be 0 or 1`.

## See also

- `LightShadows`
- `TextureRole`
- `EntitySway`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 4, -5
RotateEntity cam, 40, 0, 0
CameraClsColor cam, 110, 150, 200
lamp = CreateLight(2)
LightRange lamp, 5
PositionEntity lamp, 0, 1.2, 0
floor = CreateCube()
ScaleEntity floor, 4, 0.1, 4
EntityColor floor, 200, 200, 200
mode = 0
LightingMode mode
While Not KeyHit(1)
	If KeyHit(57) Then
		mode = 1 - mode
		LightingMode mode   ; takes effect from the next render
	EndIf
	RenderWorld
	Text 10, 10, "Space: per-vertex (0) or per-pixel (1) lighting.  Now: " + mode
	Flip
Wend
End
```
