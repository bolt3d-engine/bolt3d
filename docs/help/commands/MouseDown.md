Tells whether a mouse button is being held down right now.

## Parameters

- `button`: which button: 1 for the left, 2 for the right, 3 for the middle.

## Returns

1 while the button is down and 0 when it is not. A `button` that is not 1, 2 or 3 gives 0.

## Things to know

- It reports the state at the moment of the call, so a quick click between two calls is missed. Use `MouseHit` to count clicks.
- A button held down keeps giving 1, so `MouseDown` suits dragging, and `MouseHit` suits a click that does one thing.
- The pointer position is `MouseX` and `MouseY`.
- Call `Graphics` first: the pointer, buttons and keys are read from the window it opens.

## See also

- `MouseHit`
- `GetMouse`
- `MouseX`
- `MouseY`
- `KeyDown`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Hold a mouse button (Esc quits)."
	If MouseDown(1) Then Text 10,40,"Left is down"
	If MouseDown(2) Then Text 10,60,"Right is down"
	If MouseDown(3) Then Text 10,80,"Middle is down"

	If MouseDown(1)
		Color 255,200,0
		Oval MouseX() - 10,MouseY() - 10,20,20,True
	EndIf
	Flip
Wend
End
```
