Loads a picture file that holds a row or grid of equal cells and makes an image with one frame for each cell.

## Parameters

- `bmpfile$`: the file name, with its folder if it is not in the current one. BMP, PNG and JPG files are read.
- `cellwidth`: the width of one cell in pixels. This is also the width of each frame.
- `cellheight`: the height of one cell in pixels.
- `first`: the number of the first cell to use, counting from 0. Cells are numbered along each row from the left, then down the rows.
- `count`: how many frames to make, 1 or more.

## Returns

The image handle, or 0 when the file is missing, is not a readable picture, or is too big (more than about 67 million pixels, or wider or taller than the largest picture the computer can draw).

## Things to know

- Draw a frame with `DrawImage image,x,y,frame`, where `frame` counts from 0 for the first cell you took.
- A part of the picture at the right or bottom edge that is too small for a whole cell is left out.
- Every frame starts with the mask colour black and the handle at the top-left corner, or in the middle after `AutoMidHandle True`.
- Transparency in the file is ignored; pixels of the mask colour are what `DrawImage` leaves out.
- The program stops with "Illegal frame count" when `count` is below 1, with "Illegal first frame" when `first` is below 0, with "Integer divide by zero" when `cellwidth` or `cellheight` is 0, and with "Not enough frames in bitmap" when `first` and `count` reach past the last whole cell. A missing file is reported first as 0, before the cell size is checked.
- Free the image with `FreeImage` when it is no longer needed.

## See also

- `LoadImage`
- `DrawImage`
- `CreateImage`
- `MaskImage`
- `AutoMidHandle`
- `FreeImage`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

; ship.bmp holds four cells of 32 x 32 pixels in a row
ship = LoadAnimImage("../sprites/ship.bmp",32,32,0,4)
If ship = 0 Then RuntimeError "ship.bmp was not found"
MidHandle ship

While Not KeyHit(1)
	Cls
	frame = (MilliSecs() / 150) Mod 4
	DrawImage ship,320,240,frame
	Text 10,10,"Frame " + frame + " of " + ImageWidth(ship) + " x " + ImageHeight(ship)
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```
