Frees an image, with all its frames, so that its memory can be used again and its handle stops working.

## Parameters

- `image`: the handle of the image to free.

## Things to know

- Free an image when the program is done with it, above all images made in a loop. A program that makes a new image on every pass without freeing the old ones uses more and more memory.
- A handle that is 0, was never an image, or was freed already is ignored without an error, so freeing twice is harmless.
- Using the handle afterwards stops the program with "Image does not exist". The buffers that `ImageBuffer` gave for it stop working too: using one stops the program with "Buffer does not exist".
- If a frame of the image is the current buffer, the front buffer becomes the current buffer. Call `SetBuffer BackBuffer()` again if you draw on the back buffer.
- A copy made with `CopyImage` is a separate image and stays.
- Calling `Graphics` again frees every image at once.

## See also

- `CopyImage`
- `LoadImage`
- `CreateImage`
- `ImageBuffer`
- `SetBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
SeedRnd 7

n = 0
While Not KeyHit(1)
	Cls
	; a new small picture every frame, used once, then freed
	tile = CreateImage(40,40)
	SetBuffer ImageBuffer(tile)
	Color Rnd(80,255),Rnd(80,255),Rnd(80,255)
	Rect 0,0,40,40
	Color 0,0,0
	Rect 10,10,20,20
	SetBuffer BackBuffer()

	TileBlock tile,n,n / 2
	FreeImage tile

	Color 255,255,255
	Text 10,10,"Esc: quit"
	n = n + 1
	Flip
Wend
End
```
