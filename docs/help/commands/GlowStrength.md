Sets how much of the glow is added back to the picture.

## Parameters

- `glow`: a glow effect made by `CreateGlow`.
- `value#`: the amount added. It starts at 1. Larger values make a stronger glow.

## Things to know

- An effect of another kind stops the program with `Camera effect is not a glow`.
- A negative value or NaN stops the program with `GlowStrength: value must be 0 or more`. Infinity stops it with `GlowStrength: value must be a number`.

## See also

- `CreateGlow`
- `GlowThreshold`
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
	v# = 1 + Sin(t * 90)
	GlowStrength glow, v   ; none, then twice as much
	RenderWorld
	Text 10, 10, "Glow strength " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
