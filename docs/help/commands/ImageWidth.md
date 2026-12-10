Returns the width of an image in pixels.

## Parameters

- `image`: the image handle, from `LoadImage`, `LoadAnimImage`, `CreateImage` or `CopyImage`.

## Returns

The width in pixels of one frame of the image. Every frame of an image has the same size.

## Things to know

- The value changes when `ScaleImage`, `ResizeImage`, `RotateImage` or `TFormImage` changes the image.
- A handle that is 0, was never an image or has been freed with `FreeImage` stops the program with "Image does not exist".
- An image made with `CreateImage` and a frame count below 1 has no frames, and asking its width stops the program with "Image frame out of range".

## See also

- `ImageHeight`
- `LoadAnimImage`
- `CreateImage`
- `ResizeImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

ship = LoadAnimImage("../sprites/ship.bmp",32,32,0,4)
w = ImageWidth(ship)

While Not KeyHit(1)
	Cls
	; lay the four frames side by side, each one frame width plus a gap apart
	For f = 0 To 3
		DrawImage ship,100 + f * (w + 10),200,f
	Next
	Text 10,10,"One frame is " + w + " pixels wide"
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```
