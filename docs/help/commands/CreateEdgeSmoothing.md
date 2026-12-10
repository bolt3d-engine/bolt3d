Makes an edge-smoothing effect, which smooths jagged edges in the finished picture.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- It has no settings.
- Attach it last, so that it smooths what the other effects made too.
- It works on the finished picture, so it also smooths the edges of cut-out (masked) textures, which `AntiAlias` cannot see. For the edges of ordinary shapes `AntiAlias` is the better choice.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.

## See also

- `AddCameraEffect`
- `CreateBlur`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 1.5, -6
CameraClsColor cam, 20,25,50
ground = CreatePlane()
EntityColor ground, 90, 120, 90
For i = 0 To 9
	lamp = CreateSphere(12)
	ScaleEntity lamp, 0.4, 0.4, 0.4
	PositionEntity lamp, (i Mod 2) * 5 - 2.5, 2.5, (i / 2) * 3
	EntityColor lamp, 255,220,140
	EntityFX lamp, 1
Next
smooth = CreateEdgeSmoothing()
AddCameraEffect cam, smooth
on = 1
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	If KeyHit(57) Then on = 1 - on : EffectEnable smooth, on
	RenderWorld
	Text 10, 10, "Space: edge smoothing on/off (now " + on + ").  Esc: quit"
	Flip
Wend
End
```
