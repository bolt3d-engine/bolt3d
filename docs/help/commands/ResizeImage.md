Changes an image to a new size in pixels, stretching or shrinking the picture to fit.

## Parameters

- `image`: the image handle.
- `width#`: the new width in pixels.
- `height#`: the new height in pixels.

## Things to know

- The image itself is changed, for every frame, and cannot be brought back. Resize a `CopyImage` copy to keep the original, and resize from the original again rather than resizing the same image repeatedly, which loses detail.
- The picture is stretched about the handle, and the handle moves with the picture. The result can be a pixel larger than asked when the numbers do not divide evenly.
- Smoothing follows `TFormFilter`, which is on by default. Smoothed edges blend into the mask colour.
- A negative `width#` or `height#` mirrors the picture. A width or height of 0 stops the program with "Memory access violation", and so does a result too big for the graphics card.
- If a frame of the image is the current drawing buffer, the front buffer becomes the current buffer first.
- A handle that is 0, was never an image or has been freed stops the program with "Image does not exist".

## See also

- `ScaleImage`
- `TFormFilter`
- `RotateImage`
- `CopyImage`
- `ImageWidth`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

stones = LoadImage("../media/stones.png")
small = CopyImage(stones)
ResizeImage small,64,64
wide = CopyImage(stones)
ResizeImage wide,256,64

While Not KeyHit(1)
	Cls
	DrawImage stones,20,40
	DrawImage small,200,40
	DrawImage wide,200,140
	Text 20,190,ImageWidth(stones) + " x " + ImageHeight(stones)
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
