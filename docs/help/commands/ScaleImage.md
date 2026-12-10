Makes an image larger or smaller by factors, stretching the picture about its handle.

## Parameters

- `image`: the image handle.
- `xscale#`: the factor for the width. 1 keeps the width, 2 doubles it, 0.5 halves it. A negative number mirrors the picture left to right.
- `yscale#`: the factor for the height, in the same way. A negative number mirrors the picture top to bottom.

## Things to know

- The image itself is changed, for every frame, and cannot be brought back. Scale a `CopyImage` copy to keep the original, and scale from the original again rather than scaling the same image many times, which loses detail.
- The handle moves with the picture, so an image with its handle at 0,0 grows to the right and down, and one with `MidHandle` grows about its centre.
- Smoothing follows `TFormFilter`, which is on by default. With `TFormFilter False` the pixels are only repeated or dropped, which keeps the hard edges of pixel art. Smoothed edges blend into the mask colour.
- A factor of 0 stops the program with "Memory access violation", and so does a result too big for the graphics card.
- If a frame of the image is the current drawing buffer, the front buffer becomes the current buffer first.
- A handle that is 0, was never an image or has been freed stops the program with "Image does not exist".

## See also

- `ResizeImage`
- `RotateImage`
- `TFormFilter`
- `TFormImage`
- `MidHandle`
- `CopyImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

orb = LoadImage("../sprites/orb.bmp")
big = CopyImage(orb)
ScaleImage big,3,3
flat = CopyImage(orb)
ScaleImage flat,3,1
mirror = CopyImage(orb)
ScaleImage mirror,-1,1

While Not KeyHit(1)
	Cls
	DrawImage orb,40,100
	DrawImage big,100,100
	DrawImage flat,250,100
	DrawImage mirror,400,100
	Text 40,200,"1,1"
	Text 100,200,"3,3"
	Text 250,200,"3,1"
	Text 400,200,"-1,1"
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
