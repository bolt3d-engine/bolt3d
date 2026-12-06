Gives how far the mouse pointer has moved sideways since the last time this command was called, in pixels.

## Returns

The change in `MouseX` since the previous `MouseXSpeed` call: positive when the pointer moved right, negative when it moved left, 0 when it did not move.

## Things to know

- It compares with the value this command last returned, not with the last frame. Call it once in each pass of the loop, or the number covers more than one frame.
- Only the first call is special: the pointer is counted from position 0, so it gives the whole of `MouseX`. Call it once before the loop to start from the current place.
- `MoveMouse` sets the starting point to the place it moves to, so a jump made by `MoveMouse` does not show as movement. A program that wants to turn a camera with the mouse reads this command, then puts the pointer back to the middle with `MoveMouse`.
- `MouseXSpeed`, `MouseYSpeed` and `MouseZSpeed` each keep their own last value.
- The position is limited to the window, so the speed drops to 0 when the pointer reaches the edge.
- Call `Graphics` first: the pointer, buttons and keys are read from the window it opens.

## See also

- `MouseYSpeed`
- `MouseZSpeed`
- `MouseX`
- `MoveMouse`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

dx = MouseXSpeed()
dy = MouseYSpeed()
x# = 320
y# = 240
While Not KeyHit(1)
	x# = x# + MouseXSpeed()
	y# = y# + MouseYSpeed()

	Cls
	Color 255,255,255
	Text 10,10,"Move the mouse; the square follows its movement (Esc quits)."
	Color 255,200,0
	Rect x# - 10,y# - 10,20,20,True
	Flip
Wend
End
```
