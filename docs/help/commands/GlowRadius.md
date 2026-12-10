Sets how far the glow reaches around a bright part.

## Parameters

- `glow`: a glow effect made by `CreateGlow`.
- `pixels#`: the reach, in pixels of a picture 480 pixels high. It starts at 8.

## Things to know

- The radius is scaled to the height of the picture drawn into, so a glow looks the same at any resolution.
- A radius must be 0 or more. A negative one, or one that is not a number, stops the program with `GlowRadius: value must be 0 or more`.
- A radius above 64 acts as 64, without an error.
- An effect of another kind stops the program with `Camera effect is not a glow`.

## See also

- `CreateGlow`
- `GlowThreshold`
- `GlowStrength`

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
	v# = 14 + 12 * Sin(t * 90)
	GlowRadius glow, v   ; between 2 and 26 pixels
	RenderWorld
	Text 10, 10, "Glow radius " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
