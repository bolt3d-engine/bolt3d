Says which light a god-rays effect streams from.

## Parameters

- `rays`: a god-rays effect made by `CreateGodRays`.
- `light`: the light. 0 means none. It starts as none.

## Things to know

- If you free the light, the rays are left without one.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`.
- An effect of another kind stops the program with `Camera effect is not god rays`.

## See also

- `CreateGodRays`
- `GodRaysStrength`
- `GodRaysLength`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 1.5, -6
CameraClsColor cam, 130,160,210
sun = CreateLight()
RotateEntity sun, 12, 180, 0
For i = 0 To 9
	lamp = CreateSphere(12)
	ScaleEntity lamp, 0.4, 0.4, 0.4
	PositionEntity lamp, (i Mod 2) * 5 - 2.5, 2.5, (i / 2) * 3
	EntityColor lamp, 40,40,50
	EntityFX lamp, 1
Next
rays = CreateGodRays()
GodRaysStrength rays, 0.3
AddCameraEffect cam, rays
GodRaysLight rays, sun
on = 1
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	If KeyHit(57) Then on = 1 - on
	If on Then GodRaysLight rays, sun Else GodRaysLight rays, 0
	RenderWorld
	Text 10, 10, "Space: light on/off (now " + on + ").  Esc: quit"
	Flip
Wend
End
```
