Gives the height of an image in pixels.

## Parameters

- `image`: the handle of the image.

## Returns

The height of the image in pixels. All frames of an image have the same height.

## Things to know

- For an image from `LoadAnimImage` it is the height of one frame, the `cellheight` you gave, and not the height of the file.
- `ImageWidth` gives the width.
- A turn or scale with `RotateImage`, `ScaleImage`, `ResizeImage` or `TFormImage` changes the size, so ask again afterwards.
- A handle that is not an image stops the program with "Image does not exist".

## See also

- `ImageWidth`
- `LoadImage`
- `LoadAnimImage`
- `ResizeImage`
- `MidHandle`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

stones = LoadImage("../media/stones.png")
ship = LoadAnimImage("../sprites/ship.bmp",32,32,0,4)

While Not KeyHit(1)
	Cls
	DrawBlock stones,20,60
	DrawImage ship,200,60
	Color 255,255,255
	Text 20,20,"stones: " + ImageWidth(stones) + " x " + ImageHeight(stones)
	Text 200,20,"ship frame: " + ImageWidth(ship) + " x " + ImageHeight(ship)
	; a line as high as the picture, drawn beside it
	Line 160,60,160,60 + ImageHeight(stones) - 1
	Text 10,400,"Esc: quit"
	Flip
Wend
End
```
