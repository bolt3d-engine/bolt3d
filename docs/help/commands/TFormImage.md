Transforms an image with a matrix of four numbers, which can scale, turn, mirror and shear it in one step.

## Parameters

- `image`: the image handle.
- `a#`: how far a point moves right for each pixel it lies to the right of the handle.
- `b#`: how far a point moves down for each pixel it lies to the right of the handle.
- `c#`: how far a point moves right for each pixel it lies below the handle.
- `d#`: how far a point moves down for each pixel it lies below the handle.

## Things to know

- The four numbers are the matrix [a c; b d]. `TFormImage i,1,0,0,1` changes nothing, `2,0,0,2` doubles the size, `1,0,0,-1` flips it upside down, and `1,0,0.5,1` slides each row to the right by half the number of rows it lies below the handle (a shear). `ScaleImage` and `RotateImage` are special cases.
- The image itself is changed, for every frame, and cannot be brought back. Transform a `CopyImage` copy to keep the original.
- The picture is transformed about the handle and the handle stays on the same point of the picture. The new image is just large enough to hold the four transformed corners; corners the picture does not cover are filled with the mask colour.
- Smoothing follows `TFormFilter`, which is on by default.
- A matrix that leaves the new image with no width or no height, such as all four numbers 0, stops the program with "Memory access violation", and so does a result too big for the graphics card.
- If a frame of the image is the current drawing buffer, the front buffer becomes the current buffer first.
- A handle that is 0, was never an image or has been freed stops the program with "Image does not exist".

## See also

- `ScaleImage`
- `RotateImage`
- `ResizeImage`
- `TFormFilter`
- `MaskImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

ship = LoadAnimImage("../sprites/ship.bmp",32,32,0,4)
leaning = CopyImage(ship)
; each pixel down moves a pixel to the right: the picture leans
TFormImage leaning,1,0,1,1
flipped = CopyImage(ship)
TFormImage flipped,1,0,0,-1

While Not KeyHit(1)
	Cls
	DrawImage ship,100,200
	DrawImage leaning,250,200
	DrawImage flipped,400,200
	Text 100,300,"original"
	Text 250,300,"1,0,1,1"
	Text 400,300,"1,0,0,-1"
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
