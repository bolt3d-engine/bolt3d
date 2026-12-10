Covers the whole drawing area with copies of an image side by side, leaving out the pixels of the image's mask colour.

## Parameters

- `image`: the image handle.
- `x`: where the handle of one copy lies, in pixels from the left. The copies repeat from there in both directions, so any value gives the same pattern shifted. Leave it out for 0.
- `y`: the same for the vertical position. Leave it out for 0.
- `frame`: the frame to draw, counting from 0. Leave it out for the first frame.

## Things to know

- The tiles fill the current `Viewport`, which is the whole buffer unless it was changed. `Origin` moves the pattern like every other drawing command.
- Changing `x` and `y` a little each frame scrolls the pattern, and a negative number scrolls the other way. Because the pattern repeats, it works for any size of number.
- The handle of the image counts: with `MidHandle`, the middle of a copy lies on `x`,`y`.
- Pixels of the mask colour are not drawn, so what is already on the buffer shows through them. `TileBlock` draws every pixel instead.
- Open a window with `Graphics` first. A `frame` outside the image stops the program with "Image frame out of range", and a handle that is not an image stops it with "Image does not exist".
- Drawing on the back buffer shows on screen only after `Flip`.

## See also

- `TileBlock`
- `DrawImage`
- `MaskImage`
- `Viewport`
- `Origin`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

stones = LoadImage("../media/stones.png")
ship = LoadAnimImage("../sprites/ship.bmp",32,32,0,4)

scroll = 0
While Not KeyHit(1)
	Cls
	; the ground scrolls to the left as the offset grows
	TileImage stones,-scroll,0
	DrawImage ship,300,220,0
	scroll = scroll + 2
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
