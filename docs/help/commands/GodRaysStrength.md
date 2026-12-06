Sets how much of the sky's light the rays add to the picture.

## Parameters

- `rays`: a god-rays effect made by `CreateGodRays`.
- `value#`: the amount. It starts at 0.5. 0 means none, and more means stronger rays.

## Things to know

- Above about 0.5 a bright sky washes out.
- A negative value or NaN stops the program with `GodRaysStrength: value must be 0 or more`. Infinity stops it with `GodRaysStrength: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not god rays`.

## See also

- `CreateGodRays`
- `GodRaysLight`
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
GodRaysLight rays, sun
AddCameraEffect cam, rays
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 0.25 + 0.25 * Sin(t * 90)
	GodRaysStrength rays, v
	RenderWorld
	Text 10, 10, "Strength " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
