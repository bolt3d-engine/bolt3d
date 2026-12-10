Opens the program's window and sets the size of the drawing area, ready for 3D and 2D drawing.

## Parameters

- `width`: the width of the drawing area in pixels, 1 to 16384.
- `height`: the height of the drawing area in pixels, 1 to 16384.
- `depth`: the colour depth in bits. Bolt accepts it and ignores it; the window always has 32. Leave it out for 0.
- `mode`: how the window is opened. Leave it out for 0. Bolt accepts 0, 1, 2, 3, 6 and 7 and opens the same kind of window for every one of them, so leaving it out is fine. Many programs pass 2, which asks Blitz3D for a window.

## Things to know

- The 3D commands (`CreateCamera`, `CreateCube`, `RenderWorld` and the rest) work only after this call. Before it they stop the program with "3D Graphics mode not set", and so they do after a later `Graphics` or `EndGraphics`.
- The back buffer is the current buffer after this call, not the front buffer. Finish each frame with `RenderWorld` and `Flip`.
- A size outside 1 to 16384, or larger than the biggest picture the graphics card can hold, stops the program with "Unable to set graphics mode". A `mode` that is not one of the numbers above stops it with "Illegal Graphics3D mode".
- Calling it again, or calling `Graphics`, closes the 3D world: every entity, and every image and font, is freed, so handles from before the call stop working.
- In Bolt every mode is a window that the user cannot resize. In Blitz3D, mode 0 is full screen in the release build.

## See also

- `Graphics`
- `EndGraphics`
- `RenderWorld`
- `CreateCamera`
- `Flip`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

camera = CreateCamera()
PositionEntity camera,0,0,-4
light = CreateLight()
cube = CreateCube()

While Not KeyHit(1)
	TurnEntity cube,0.5,1,0
	RenderWorld
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
