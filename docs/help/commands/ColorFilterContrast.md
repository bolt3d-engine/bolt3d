Sets how far the picture's colours are pushed away from middle grey. A higher contrast makes lights lighter and darks darker.

## Parameters

- `filter`: a colour filter made by `CreateColorFilter`.
- `value#`: 1 leaves the picture as it is, which is where it starts. 0 makes everything middle grey. More than 1 gives more contrast.

## Things to know

- A negative value or NaN stops the program with `ColorFilterContrast: value must be 0 or more`. Infinity stops it with `ColorFilterContrast: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a colour filter`.

## See also

- `CreateColorFilter`
- `ColorFilterBrightness`
- `ColorFilterSaturation`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 1.5, -6
CameraClsColor cam, 20,25,50
ground = CreatePlane()
floorTex = LoadTexture("../media/checker.png")
ScaleTexture floorTex, 8, 8
EntityTexture ground, floorTex
For i = 0 To 9
	lamp = CreateSphere(12)
	ScaleEntity lamp, 0.4, 0.4, 0.4
	PositionEntity lamp, (i Mod 2) * 5 - 2.5, 2.5, (i / 2) * 3
	EntityColor lamp, 255,220,140
	EntityFX lamp, 1
Next
filter = CreateColorFilter()
AddCameraEffect cam, filter
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 1 + 0.7 * Sin(t * 90)
	ColorFilterContrast filter, v
	RenderWorld
	Text 10, 10, "Contrast " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
