Makes a glow effect: the bright parts of the picture are blurred and added back, so they seem to shine.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Change it with `GlowThreshold`, `GlowStrength` and `GlowRadius`.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.
- It runs inside the camera's viewport, after the camera has drawn.

## See also

- `GlowThreshold`
- `GlowStrength`
- `GlowRadius`
- `AddCameraEffect`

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
GlowThreshold glow, 0.9
AddCameraEffect cam, glow
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	RenderWorld
	Text 10, 10, "The lamps glow.  Esc: quit"
	Flip
Wend
End
```
