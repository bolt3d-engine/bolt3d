Gives how far across the window the mouse pointer is, in pixels.

## Returns

The pointer's horizontal position in pixels, counted from the left edge of the window's picture: 0 is the left-most column. It is kept between 0 and the width of the `Graphics` window minus 1.

## Things to know

- `MouseY` gives the vertical position, and `MouseZ` the wheel.
- The position is in the pixels of the window's picture, so it can be used directly with `Rect`, `Oval` and `DrawImage`.
- `MoveMouse` sets the position and moves the pointer there. It is the one way to give a position outside the window.
- `HidePointer` hides the pointer picture but `MouseX` goes on working, so a program can draw its own cursor.
- Call `Graphics` first: the pointer, buttons and keys are read from the window it opens.

## See also

- `MouseY`
- `MouseZ`
- `MouseXSpeed`
- `MoveMouse`
- `HidePointer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Move the mouse over the window (Esc quits)."
	Text 10,30,"MouseX: " + MouseX()
	Text 10,50,"MouseY: " + MouseY()
	Color 255,200,0
	Line MouseX(),0,MouseX(),479
	Line 0,MouseY(),639,MouseY()
	Flip
Wend
End
```
