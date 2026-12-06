Covers the whole drawing area with copies of an image side by side, drawing every pixel including those of the mask colour.

## Parameters

- `image`: the image handle.
- `x`: where the handle of one copy lies, in pixels from the left. The copies repeat from there in both directions, so any value gives the same pattern shifted. Leave it out for 0.
- `y`: the same for the vertical position. Leave it out for 0.
- `frame`: the frame to draw, counting from 0. Leave it out for the first frame.

## Things to know

- The tiles fill the current `Viewport`, which is the whole buffer unless it was changed. `Origin` moves the pattern like every other drawing command.
- Changing `x` and `y` a little each frame scrolls the pattern, and a negative number scrolls the other way. Because the pattern repeats, it works for any size of number.
- The handle of the image counts: with `MidHandle`, the middle of a copy lies on `x`,`y`.
- Pixels of the mask colour are drawn like any other, so the tiles hide what was on the buffer. `TileImage` leaves them out instead.
- Open a window with `Graphics` first. A `frame` outside the image stops the program with "Image frame out of range", and a handle that is not an image stops it with "Image does not exist".
- Drawing on the back buffer shows on screen only after `Flip`.

## See also

- `TileImage`
- `DrawBlock`
- `MaskImage`
- `Viewport`
- `Origin`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

stones = LoadImage("../media/stones.png")

scroll = 0
While Not KeyHit(1)
	; the tiles cover everything, so there is no need for Cls
	TileBlock stones,-scroll,scroll / 2
	scroll = scroll + 2
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
