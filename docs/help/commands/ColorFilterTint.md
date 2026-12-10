Sets the colour that the whole picture is multiplied by, last of all the filter's steps.

## Parameters

- `filter`: a colour filter made by `CreateColorFilter`.
- `red#`: the red channel, 0 to 255 as in `EntityColor`.
- `green#`: the green channel.
- `blue#`: the blue channel.

## Things to know

- 255,255,255 keeps the picture as it is. That is the default.
- 0 removes a channel. More than 255 makes it stronger.
- A negative value or NaN stops the program with `ColorFilterTint: value must be 0 or more`. Infinity stops it with `ColorFilterTint: value must be a number`.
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
	ColorFilterTint filter, 180 + 75 * Sin(t * 90), 200, 255 - 75 * Sin(t * 90)   ; warm, then cool
	RenderWorld
	Text 10, 10, "Tint: warm and cool.  Esc: quit"
	Flip
Wend
End
```
