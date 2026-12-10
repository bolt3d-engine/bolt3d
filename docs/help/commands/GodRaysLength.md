Sets how far the rays reach from the light.

## Parameters

- `rays`: a god-rays effect made by `CreateGodRays`.
- `value#`: the reach as a fraction of the diagonal of the camera's viewport. It starts at 0.5. 0 means none.

## Things to know

- A value above 1 acts as 1, without an error.
- A negative value, or one that is not a number, stops the program with `GodRaysLength: value must be 0 to 1`.
- An effect of another kind stops the program with `Camera effect is not god rays`.

## See also

- `CreateGodRays`
- `GodRaysLight`
- `GodRaysStrength`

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
GodRaysStrength rays, 0.3
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 0.5 + 0.5 * Sin(t * 90)
	GodRaysLength rays, v
	RenderWorld
	Text 10, 10, "Length " + Int(v * 100) / 100.0 + "  Esc: quit"
	Flip
Wend
End
```
