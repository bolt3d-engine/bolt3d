Copies a piece of the current buffer into a frame of an image, as large as the image, so that you can draw it again later.

## Parameters

- `image`: the handle of the image to copy into. Its size sets how much is copied.
- `x`: the horizontal position in the buffer, in pixels, where the image's handle point sits.
- `y`: the vertical position in the buffer, in pixels, where the image's handle point sits.
- `frame`: which frame of the image receives the pixels, counted from 0. Leave it out for frame 0.

## Things to know

- The copy covers the area the image would cover if you drew it at `x`,`y`. With the default handle of 0,0, `x` and `y` are the top-left corner of the area taken.
- The pixels replace the frame's. Pixels that are the mask colour (black by default) are left out when you draw the image with `DrawImage`, and drawn by `DrawBlock`.
- Parts of the area that are outside the buffer leave the frame's old pixels as they were. The buffer's `Origin` is added to `x` and `y`.
- On the back buffer, grab before `Flip` and draw the picture you want; what is taken is what has been drawn so far on that frame.
- A handle that is not an image stops the program with "Image does not exist", and a `frame` that the image does not have stops it with "Image frame out of range".

## See also

- `CopyRect`
- `CreateImage`
- `ImageBuffer`
- `DrawBlock`
- `HandleImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

snap = CreateImage(64,64)
n = 0
While Not KeyHit(1)
	Cls
	Color 40,60,120 : Rect 0,0,640,480
	Color 255,200,0
	Oval 20 + (n * 2) Mod 100,20,60,60
	Color 255,255,255 : Rect 40,40,40,40,False

	; take a picture of the top-left corner and show it five times
	GrabImage snap,0,0
	For i = 0 To 4
		DrawBlock snap,100 + i * 80,300
	Next
	Text 10,200,"Esc: quit"
	n = n + 1
	Flip
Wend
FreeImage snap
End
```
