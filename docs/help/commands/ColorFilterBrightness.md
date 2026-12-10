Sets what the picture's colours are multiplied by first, which makes the picture brighter or darker.

## Parameters

- `filter`: a colour filter made by `CreateColorFilter`.
- `value#`: the multiplier. 1 leaves the picture as it is, which is where it starts. 0 makes it black and 2 makes it twice as bright.

## Things to know

- A negative value or NaN stops the program with `ColorFilterBrightness: value must be 0 or more`. Infinity stops it with `ColorFilterBrightness: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a colour filter`.

## See also

- `CreateColorFilter`
- `ColorFilterContrast`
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
	v# = 1 + 0.8 * Sin(t * 90)
	ColorFilterBrightness filter, v   ; dusk to glare
	RenderWorld
	Text 10, 10, "Brightness " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
