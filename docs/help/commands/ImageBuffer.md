Gives the buffer of one frame of an image, so that you can draw into the frame or read and write its pixels.

## Parameters

- `image`: the handle of the image.
- `frame`: which frame's buffer to give, counted from 0. Leave it out for frame 0.

## Returns

A buffer handle. Pass it to `SetBuffer` to draw into the frame, or to `ReadPixel`, `WritePixel`, `CopyRect`, `LockBuffer` and the other commands that take a buffer. Asking again for the same frame gives the same handle.

## Things to know

- After `SetBuffer ImageBuffer(image)`, `Color`, `Rect`, `Text`, `DrawImage` and the rest draw into the frame. Call `SetBuffer BackBuffer()` to go back to the screen.
- Each frame of an image has its own buffer, and the picture it draws is cut to the frame's size.
- `Origin` and `Viewport` belong to each buffer: setting them on the frame leaves the screen's alone.
- Black is the default mask colour, so pixels you leave black are not drawn by `DrawImage`.
- A handle that is not an image stops the program with "Image does not exist", and a `frame` that the image does not have stops it with "Image frame out of range". After `FreeImage`, a handle given earlier stops the program with "Buffer does not exist" when it is used.
- In Blitz3D these checks are made only in debug mode. Bolt makes them in every run.

## See also

- `SetBuffer`
- `CreateImage`
- `ReadPixel`
- `WritePixel`
- `CopyRect`
- `GrabImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

sheet = CreateImage(32,32,3)
For f = 0 To 2
	SetBuffer ImageBuffer(sheet,f)
	Color 255,255,255
	Oval 4,4,24,24
	Color 255 * (f = 0),255 * (f = 1),255 * (f = 2)
	Oval 8,8,16,16
Next
SetBuffer BackBuffer()
MidHandle sheet

n = 0
While Not KeyHit(1)
	Cls
	For f = 0 To 2
		DrawImage sheet,200 + f * 120,200,(f + n / 20) Mod 3
	Next
	Color 255,255,255
	Text 10,10,"Esc: quit"
	n = n + 1
	Flip
Wend
End
```
