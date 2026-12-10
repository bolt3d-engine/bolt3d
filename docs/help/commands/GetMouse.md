Takes the next mouse button press from the queue and gives which button it was, or 0 when nothing is waiting.

## Returns

1 for the left button, 2 for the right button and 3 for the middle button. It is 0 when no press is waiting.

## Things to know

- Every press goes into a queue, and each call takes one off in the order they were made. The queue holds 32 presses; later ones are not queued, though `MouseHit` still counts them.
- It reports presses only, not releases and not whether a button is held now: use `MouseDown` for that.
- `FlushMouse` empties the queue. `WaitMouse` waits until a press comes.
- It does not give the pointer position: that is `MouseX` and `MouseY`.

## See also

- `FlushMouse`
- `MouseHit`
- `MouseDown`
- `WaitMouse`
- `GetKey`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

lastButton = 0
count = 0
While Not KeyHit(1)
	b = GetMouse()
	While b <> 0
		lastButton = b
		count = count + 1
		b = GetMouse()
	Wend

	Cls
	Color 255,255,255
	Text 10,10,"Click in the window (Esc quits)."
	Text 10,40,"Last button: " + lastButton + "   clicks: " + count
	Text 10,60,"1 left, 2 right, 3 middle"
	Flip
Wend
End
```
