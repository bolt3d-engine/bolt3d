Gives how far the mouse wheel has been turned since the program began, counted in notches.

## Returns

The wheel position as a whole number. It starts at 0, goes up by 1 for each notch turned away from you and down by 1 for each notch turned towards you. It has no limit at either end.

## Things to know

- It is a running total, not a change: to find how much the wheel moved in a frame, use `MouseZSpeed`, or keep the last value and subtract.
- A mouse without a wheel always gives 0.
- `MoveMouse` does not change it.
- Call `Graphics` first: the pointer, buttons and keys are read from the window it opens.

## See also

- `MouseZSpeed`
- `MouseX`
- `MouseY`
- `MouseDown`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Turn the mouse wheel (Esc quits)."
	Text 10,30,"MouseZ: " + MouseZ()
	Color 255,200,0
	Oval 300,230 - MouseZ() * 10,20,20,True
	Flip
Wend
End
```
