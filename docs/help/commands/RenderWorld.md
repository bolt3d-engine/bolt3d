Draws what every camera in the world sees onto the back buffer.

## Parameters

- `tween#`: how far between the state saved by the last `CaptureWorld` (0) and the present state (1) to draw. Leave it out for 1, which draws the world as it is now.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- It always draws on the back buffer, whatever `SetBuffer` chose. Nothing shows until `Flip`.
- The world needs a camera. `RenderWorld` draws once for every camera that is not hidden, each into its own viewport. With no camera it draws nothing and leaves the buffer as it was.
- Drawing with `Text`, `Rect` and the other 2D commands after `RenderWorld` lands on top of the 3D picture. The 2D origin, viewport and colour are left as they were.
- `RenderWorld` does not move anything. Entities that move by themselves (animations, collisions, physics) do so in `UpdateWorld`.
- A `tween#` below 1 draws entities between where `CaptureWorld` saw them and where they are now. This is for programs that update at a fixed rate and draw as fast as they can.
- `TrisRendered` gives the number of triangles of the last call.
- In Blitz3D the same scene can differ from Bolt's picture by a few levels of colour and by half a pixel; the numbers a program reads back are the same.

## See also

- `UpdateWorld`
- `CaptureWorld`
- `TrisRendered`
- `CreateCamera`
- `Flip`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
camera = CreateCamera()
PositionEntity camera, 0, 0, -4
light = CreateLight()
cube = CreateCube()
EntityColor cube, 220, 140, 60

While Not KeyHit(1)
	TurnEntity cube, 0.5, 1, 0
	RenderWorld
	Text 10, 10, "Triangles drawn: " + TrisRendered()
	Text 10, 30, "Esc: quit"
	Flip
Wend
End
```
