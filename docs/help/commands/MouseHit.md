Counts how many times a mouse button has been clicked since the last time the program asked about it.

## Parameters

- `button`: which button: 1 for the left, 2 for the right, 3 for the middle.

## Returns

The number of presses since the last `MouseHit` for this button, which is 0 when there were none. Asking resets the count for that button to 0, so a second call at once gives 0. A `button` that is not 1, 2 or 3 gives 0.

## Things to know

- Holding the button does not count again: only a new press does. Use `MouseDown` to know that it is held.
- The count keeps building while the program does something else, such as a `Delay`, so the first call afterwards can give more than 1. `FlushMouse` clears the counts.
- Each button has its own count.
- Call `Graphics` first: the pointer, buttons and keys are read from the window it opens.

## See also

- `MouseDown`
- `GetMouse`
- `FlushMouse`
- `MouseX`
- `KeyHit`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

clicks = 0
x = 320
y = 240
While Not KeyHit(1)
	If MouseHit(1)
		clicks = clicks + 1
		x = MouseX()
		y = MouseY()
	EndIf

	Cls
	Color 255,255,255
	Text 10,10,"Click with the left button (Esc quits)."
	Text 10,30,"Clicks: " + clicks
	Color 255,200,0
	Rect x - 5,y - 5,10,10,True
	Flip
Wend
End
```
