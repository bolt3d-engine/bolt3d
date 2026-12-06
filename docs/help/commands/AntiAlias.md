Switches smoothing of the jagged edges of 3D shapes on or off.

## Parameters

- `enable`: 1 turns smoothing on, 0 turns it off. Any value but 0 counts as on.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- It smooths the edges of geometry by drawing with 4 samples for each pixel.
- It does not reach the edges of cut-out (masked) textures or those that camera effects make. `CreateEdgeSmoothing` smooths the finished picture and does reach them; attach it last.
- The setting is for the whole world and stays until the next call.

## See also

- `CreateEdgeSmoothing`
- `Graphics3D`
- `RenderWorld`
- `WireFrame`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -3
light = CreateLight()
cube = CreateCube()
EntityColor cube, 255, 255, 255
TurnEntity cube, 20, 30, 0

smooth = 0
While Not KeyHit(1)
	If KeyHit(57) Then smooth = 1 - smooth
	AntiAlias smooth
	TurnEntity cube, 0, 0.2, 0
	RenderWorld
	Text 10, 10, "Smoothing: " + smooth
	Text 10, 30, "Space: switch it.  Esc: quit"
	Flip
Wend
End
```
