Clears the current drawing buffer to the clear colour, wiping everything drawn on it.

## Things to know

- The clear colour is the one `ClsColor` last set. It starts as black, and `Graphics` sets it back to black.
- `Cls` fills the whole buffer unless a `Viewport` is set. Then it clears only the pixels inside the viewport.
- `Origin` does not move it: `Cls` always starts at the corner of the buffer.
- A game loop usually calls `Cls` first in each frame, draws, then calls `Flip`.
- It clears the buffer chosen by `SetBuffer`, which may be an image's buffer.
- It works without `Graphics`, on the default 400 by 300 window.

## See also

- `ClsColor`
- `Flip`
- `SetBuffer`
- `Viewport`
- `Color`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	ClsColor 0,0,60
	Cls

	; clear only a box in the middle to a different colour
	Viewport 220,140,200,200
	ClsColor 200,60,60
	Cls
	Viewport 0,0,640,480

	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
