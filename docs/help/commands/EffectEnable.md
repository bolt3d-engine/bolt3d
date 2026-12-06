Switches an effect on or off on every camera it is on. A switched-off effect stays attached and can be switched on again.

## Parameters

- `effect`: the effect to switch.
- `on`: 0 switches it off, anything else switches it on.

## Things to know

- Effects start switched on.
- A camera whose effects are all switched off draws exactly as a camera with no effects.
- Handle 0 stops the program with `Camera effect does not exist`, as any other bad handle does.
- An underwater view is made this way: a fog, a colour filter and a wobble, switched on while the camera is below the water and off above it.

## See also

- `AddCameraEffect`
- `RemoveCameraEffect`
- `CreateWobble`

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
filter = CreateColorFilter()
ColorFilterSaturation filter, 0
AddCameraEffect cam, filter
on = 1
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	If KeyHit(57) Then on = 1 - on : EffectEnable filter, on
	RenderWorld
	Text 10, 10, "Space: grey filter on/off (now " + on + ").  Esc: quit"
	Flip
Wend
End
```
