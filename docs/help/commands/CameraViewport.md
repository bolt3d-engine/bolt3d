Sets the rectangle of the screen that a camera draws into. Two cameras with different rectangles make a split screen or a small map in a corner.

## Parameters

- `camera`: the camera.
- `x`: the left edge of the rectangle in pixels, counted from the left of the screen.
- `y`: the top edge of the rectangle in pixels, counted from the top of the screen.
- `width`: how many pixels wide the rectangle is.
- `height`: how many pixels high the rectangle is.

## Things to know

- A camera made after `Graphics3D` starts with the whole window. The width of the view stays the same whatever the rectangle, and its height follows the rectangle's shape, so objects are not squashed.
- `RenderWorld` clears the rectangle to the camera's clear colour first (see `CameraClsColor` and `CameraClsMode`) and draws nothing outside it. What was on the screen outside the rectangle stays.
- A `width` or `height` of 0 or less makes the camera draw nothing, not even its clear colour.
- In Blitz3D a rectangle that reaches past the edge of the display is refused. Bolt cuts the rectangle to the display and draws where the program says.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `CreateCamera`
- `CameraClsColor`
- `CameraClsMode`
- `CameraZoom`
- `RenderWorld`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 1, -5
CameraClsColor cam, 30,60,110
light = CreateLight()
RotateEntity light, 40, 30, 0
cube = CreateCube()
EntityColor cube, 230, 120, 40

w = 400
While Not KeyHit(1)
	If KeyDown(203) Then w = w - 4
	If KeyDown(205) Then w = w + 4
	If w < 40 Then w = 40
	If w > 600 Then w = 600
	TurnEntity cube, 0.5, 1, 0
	Cls
	CameraViewport cam, 20, 60, w, 300
	RenderWorld
	Color 255,255,255
	Text 10, 10, "Left and right: width of the viewport (" + w + ").  Esc: quit"
	Flip
Wend
End
```
