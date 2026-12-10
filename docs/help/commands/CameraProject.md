Works out where a point of the 3D world appears on the screen. Read the answer with `ProjectedX`, `ProjectedY` and `ProjectedZ`. Use it to put a 2D label, a marker or a health bar over a 3D object.

## Parameters

- `camera`: the camera whose view is used.
- `x#`: the point's X in world space.
- `y#`: the point's Y in world space.
- `z#`: the point's Z in world space.

## Things to know

- `ProjectedX` and `ProjectedY` are in pixels, counted from the top left corner of the camera's viewport, not of the window. Add the viewport's left and top edge when the camera does not fill the window.
- `ProjectedZ` is the camera's near distance (1 unless `CameraRange` changed it), not the distance of the point.
- A point behind the camera or beyond its far distance gives 0, 0, 0. That is also a valid place on screen, so check where the point is before you trust 0.
- In orthographic mode every point projects, wherever it is.
- The result stays until the next `CameraProject`. `ProjectedX`, `ProjectedY` and `ProjectedZ` give 0 before the first call.
- The camera's current position is used, so call it after you move the camera.
- In orthographic mode, a viewport of no size, or a camera or point that is not a number, gives a result that is not a number, and debug mode warns once.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `ProjectedX`
- `ProjectedY`
- `ProjectedZ`
- `CameraViewport`
- `CameraRange`
- `EntityInView`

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
	CameraProject cam, EntityX(ball), EntityY(ball) + 1.3, EntityZ(ball)
	Color 255,255,255
	Text ProjectedX(), ProjectedY(), "ball", True, True
	Text 10, 10, "Esc: quit"
	Flip
Wend
End
```
