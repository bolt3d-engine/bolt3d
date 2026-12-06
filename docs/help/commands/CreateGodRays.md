Makes a god-rays effect: light seems to stream from a light through gaps in what stands in front of it. The sky seen around those things is smeared away from the light.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Tell it which light the rays come from with `GodRaysLight`. Without a light, nothing is drawn.
- Nothing is drawn either when the light is hidden or behind the camera.
- A point or spot light's place is its position. For a directional light the place is where its sun would be.
- Change the amount with `GodRaysStrength` and the reach with `GodRaysLength`.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.

## See also

- `GodRaysLight`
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
GodRaysLight rays, sun
GodRaysStrength rays, 0.3
AddCameraEffect cam, rays
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	RenderWorld
	Text 10, 10, "Rays from the low sun.  Esc: quit"
	Flip
Wend
End
```
