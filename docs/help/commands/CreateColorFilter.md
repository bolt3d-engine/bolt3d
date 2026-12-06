Makes a colour filter effect, which changes the colours of the whole picture: brighter or darker, flatter or harsher, paler or more vivid, or tinted.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Each pixel is multiplied by the brightness, pushed away from middle grey by the contrast, made more or less colourful by the saturation, and then multiplied by the tint, in that order.
- It changes nothing until you change one of its settings with `ColorFilterBrightness`, `ColorFilterContrast`, `ColorFilterSaturation` or `ColorFilterTint`.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.

## See also

- `ColorFilterTint`
- `ColorFilterBrightness`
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
ColorFilterSaturation filter, 0.3
ColorFilterTint filter, 255, 220, 170   ; a warm, faded look
AddCameraEffect cam, filter
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	RenderWorld
	Text 10, 10, "A faded, warm colour filter.  Esc: quit"
	Flip
Wend
End
```
