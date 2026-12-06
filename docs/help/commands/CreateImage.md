Makes a new, empty image of the size you give, with one or more frames, to draw into or to use as a sprite you build yourself.

## Parameters

- `width`: how many pixels wide each frame is. It must be at least 1.
- `height`: how many pixels high each frame is. It must be at least 1.
- `frames`: how many frames the image has, counted from frame 0. Leave it out for 1.

## Returns

The handle of the new image, or 0 if it could not be made: a `width` or `height` below 1, too many pixels, too many frames, or a size too big for one texture of the graphics card.

## Things to know

- Every frame starts black, and black is the default mask colour, so a new image shows nothing with `DrawImage` until you draw into it. `DrawBlock` shows it as a black rectangle.
- To draw into a frame, make it the current buffer: `SetBuffer ImageBuffer(image)` (or `ImageBuffer(image, frame)`), draw, then `SetBuffer BackBuffer()`.
- The handle is 0,0, or the middle of the image after `AutoMidHandle True`.
- A `frames` below 1 gives an image with no frames. Every command on it except `FreeImage` stops the program with "Image frame out of range".
- A new `Graphics` call frees every image, and their handles stop working.

## See also

- `ImageBuffer`
- `SetBuffer`
- `DrawImage`
- `FreeImage`
- `LoadImage`
- `MaskImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

star = CreateImage(32,32)
SetBuffer ImageBuffer(star)
Color 255,220,0
Oval 0,0,32,32
Color 255,0,0
Rect 12,12,8,8
SetBuffer BackBuffer()

x = 0
While Not KeyHit(1)
	Cls
	Color 40,60,120 : Rect 0,0,640,480
	For i = 0 To 9
		DrawImage star,(x + i * 64) Mod 640,100 + i * 30
	Next
	x = x + 2
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
FreeImage star
End
```
