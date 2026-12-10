Sets the colour that `DrawImage` leaves out when it draws an image, so that the picture can have a shape other than a rectangle.

## Parameters

- `image`: the image handle.
- `red`: the red part of the colour, 0 to 255.
- `green`: the green part of the colour, 0 to 255.
- `blue`: the blue part of the colour, 0 to 255.

## Things to know

- A new image has the mask colour black (0,0,0). Pixels of exactly the mask colour are not drawn, so what is behind them shows through.
- `DrawBlock` and `TileBlock` ignore the mask and draw every pixel. `DrawImage`, `TileImage` and `DrawImageRect` leave masked pixels out.
- The mask also decides what counts as part of the picture for `ImagesCollide` and `ImageRectCollide`: masked pixels never touch anything.
- It sets one colour for every frame of the image, and changing it takes effect at the next draw.
- `RotateImage` and `TFormImage` fill the corners they uncover with the mask colour, and `CopyImage` copies the mask to the copy.
- Transparency in a picture file is ignored when it is loaded, so a picture meant to be cut out needs a background of one colour that you then set here.
- A handle that is 0, was never an image or has been freed stops the program with "Image does not exist".

## See also

- `DrawImage`
- `DrawBlock`
- `CreateImage`
- `ImagesCollide`
- `LoadImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

; a yellow disc on a magenta background
pic = CreateImage(100,100)
SetBuffer ImageBuffer(pic)
Color 255,0,255 : Rect 0,0,100,100
Color 255,220,0 : Oval 5,5,90,90
SetBuffer BackBuffer()

cut = CopyImage(pic)
MaskImage cut,255,0,255

While Not KeyHit(1)
	Cls
	Color 40,80,160 : Rect 0,0,640,480
	; the black mask leaves out nothing here, so the magenta shows
	DrawImage pic,100,150
	; this copy has the magenta masked
	DrawImage cut,300,150
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
