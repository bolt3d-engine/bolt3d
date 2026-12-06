Chooses whether a camera clears the colour and the depth of its viewport before it draws. Switch the clearing off to draw a second camera over the first one or the 3D world over a 2D picture.

## Parameters

- `camera`: the camera.
- `cls_color`: 0 keeps what is already on the screen under the 3D picture. Any other value fills the viewport with the clear colour first. A camera starts with clearing on.
- `cls_zbuffer`: 0 keeps the depth of what was drawn before, so the new picture hides behind it where it was nearer. Any other value clears the depth first. A camera starts with clearing on.

## Things to know

- With `cls_color` at 0, what the program drew before `RenderWorld` (2D drawing, or an earlier camera's picture) shows through wherever the 3D scene draws nothing.
- If neither is cleared and the world is drawn every frame, the picture of the last frame stays under the new one. Draw a 2D background or clear the colour on the first camera.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a camera stops it with `Entity is not a camera`.

## See also

- `CameraClsColor`
- `CameraViewport`
- `RenderWorld`
- `Cls`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
AmbientLight 80,80,80
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
light = CreateLight()
RotateEntity light, 40, 30, 0
cube = CreateCube()
EntityColor cube, 60, 200, 120

keep = 0
While Not KeyHit(1)
	If KeyHit(57) Then keep = 1 - keep
	CameraClsMode cam, 1 - keep, 1 - keep
	TurnEntity cube, 0.7, 1, 0.3
	If keep = 0 Then Cls
	RenderWorld
	Color 255,255,255
	Text 10, 10, "Space: keep the old picture (now " + keep + ").  Esc: quit"
	Flip
Wend
End
```
