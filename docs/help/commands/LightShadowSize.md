Sets how big a light's shadow maps are. Bigger maps give sharper shadows.

## Parameters

- `light`: the light.
- `pixels`: the side of each shadow map, from 64 to 2048. It starts at 1024. The value is kept as the nearest power of two, and halfway goes up.

## Things to know

- A directional light has three maps of this side, a spot light one, and a point light six of half this side.
- All maps share one atlas of 4096 by 4096 pixels (2048 by 2048 on a graphics card whose largest texture is smaller). Large maps can run out of room. Then the light lights without shadows, and in debug mode a warning says so.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`. A size outside 64 to 2048 stops it with `LightShadowSize must be 64 to 2048`.

## See also

- `LightShadows`
- `LightShadowSoftness`
- `LightShadowDistance`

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
big = 1
LightShadowSize sun, 2048
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	If KeyHit(57) Then big = 1 - big
	If big Then LightShadowSize sun, 2048 Else LightShadowSize sun, 64
	RenderWorld
	Text 10, 10, "Space: shadow maps 2048 or 64 pixels (big = " + big + ").  Esc: quit"
	Flip
Wend
End
```
