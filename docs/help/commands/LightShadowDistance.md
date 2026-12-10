Sets how far from the camera a directional light's shadows are drawn.

## Parameters

- `light`: the light.
- `distance#`: the distance along the camera's view, in world units. It starts at 100.

## Things to know

- The shadows fade out over the last tenth of the distance.
- A shorter distance gives sharper shadows near the camera.
- It is not the light's reach. That is `LightRange`.
- It does not apply to spot and point lights. Their shadows reach 10 times `LightRange`.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`. A distance of 0 or less, or one that is not a number or is infinite, stops it with `LightShadowDistance: distance must be more than 0`.

## See also

- `LightShadows`
- `LightShadowSize`
- `LightShadowSoftness`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 60, 60, 70
cam = CreateCamera()
CameraClsColor cam, 110, 150, 200
PositionEntity cam, 0, 6, -9
RotateEntity cam, 30, 0, 0
sun = CreateLight()
RotateEntity sun, 50, -30, 0
LightShadows sun, 1
ground = CreatePlane()
EntityColor ground, 150, 170, 140
tower = CreateCylinder(16)
ScaleEntity tower, 0.5, 2, 0.5
PositionEntity tower, -2, 2, 1
EntityColor tower, 220, 60, 50
ball = CreateSphere(16)
PositionEntity ball, 2, 1, 1
EntityColor ball, 230, 200, 40
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 14 + 6 * Sin(t * 90)
	LightShadowDistance sun, v   ; shadows stop 8 to 20 units from the camera
	RenderWorld
	Text 10, 10, "Shadow distance " + Int(v) + ".  Esc: quit"
	Flip
Wend
End
```
