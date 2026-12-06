Gives the horizontal screen position of the point of the last `CameraProject`, in pixels from the left edge of the camera's viewport.

## Returns

A decimal number. Add the viewport's own left edge to get a position in the window, when the camera does not fill it. It is 0 before the first `CameraProject`, and when that call gave a point behind the camera or beyond its far distance.

## Things to know

- Call `CameraProject` first. This command only reads what it stored, and it keeps the same value until the next `CameraProject`.
- If a later `Graphics3D` opens another world, the stored point reads as 0 again.

## See also

- `CameraProject`
- `ProjectedY`
- `ProjectedZ`
- `CameraViewport`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 2, -9
light = CreateLight()
RotateEntity light, 40, 30, 0
ball = CreateSphere(16)
EntityColor ball, 240, 160, 40

While Not KeyHit(1)
	t# = MilliSecs() / 700.0
	PositionEntity ball, Sin(t * 57) * 4, Cos(t * 80) * 1.5, 0
	RenderWorld
	CameraProject cam, EntityX(ball), EntityY(ball), EntityZ(ball)
	Color 255,255,255
	Rect ProjectedX() - 20, ProjectedY() - 20, 40, 40, False
	Text 10, 10, "ProjectedX = " + ProjectedX() + ".  Esc: quit"
	Flip
Wend
End
```
