Sets how soft the edges of a light's shadows are.

## Parameters

- `light`: the light.
- `amount#`: the softness, in texels of the light's shadow maps. It starts at 1. 0 gives hard edges.

## Things to know

- Above about 2 the edge shows steps. Values above 16 act as 16, although the value is kept as you gave it.
- A softer shadow starts a little further from the thing that casts it, on surfaces the light only grazes.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`. A negative amount, or one that is not a number, stops it with `LightShadowSoftness: amount must be 0 or more`.

## See also

- `LightShadows`
- `LightShadowSize`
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
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 1.5 + 1.5 * Sin(t * 90)
	LightShadowSoftness sun, v   ; hard edges, then soft
	RenderWorld
	Text 10, 10, "Softness " + Int(v * 100) / 100.0 + ".  Esc: quit"
	Flip
Wend
End
```
