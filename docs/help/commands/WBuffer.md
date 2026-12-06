Chooses the kind of depth buffer in Blitz3D; in Bolt it is kept so that old programs compile, and it does nothing.

## Parameters

- `enable`: 1 or 0. Bolt ignores the value.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- It changes nothing in the picture.
- In debug mode the first call in a run writes `WBuffer has no effect in Bolt` to the debug log, which is standard error when the program runs with `bolt run`.

## See also

- `Dither`
- `HWMultiTex`
- `CameraRange`
- `Graphics3D`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -6
light = CreateLight()
cube = CreateCube()
PositionEntity cube, -1, 0, 0
ball = CreateSphere(16)
PositionEntity ball, 1, 0, 0

w = 1
While Not KeyHit(1)
	If KeyHit(57) Then w = 1 - w
	WBuffer w
	TurnEntity cube, 0.4, 0.7, 0
	RenderWorld
	Text 10, 10, "WBuffer " + w + ": the picture does not change."
	Text 10, 30, "Space: switch it.  Esc: quit"
	Flip
Wend
End
```
