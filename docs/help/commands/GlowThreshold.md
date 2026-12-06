Sets how bright a part of the picture must be to glow.

## Parameters

- `glow`: a glow effect made by `CreateGlow`.
- `value#`: the brightness, from 0 to 1, judged by the brightest colour channel of each pixel. It starts at 0.8.

## Things to know

- 0 makes everything glow. 1 or more makes nothing glow.
- A negative value or NaN stops the program with `GlowThreshold: value must be 0 or more`. Infinity stops it with `GlowThreshold: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a glow`.

## See also

- `CreateGlow`
- `GlowStrength`
- `GlowRadius`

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
glow = CreateGlow()
AddCameraEffect cam, glow
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 0.5 + 0.5 * Sin(t * 90)
	GlowThreshold glow, v   ; from everything bright to nothing
	RenderWorld
	Text 10, 10, "Threshold " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
