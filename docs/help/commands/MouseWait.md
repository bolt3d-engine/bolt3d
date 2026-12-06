Stops the program until a mouse button is pressed, and gives which button it was.

## Returns

1 for the left button, 2 for the right button and 3 for the middle button.

## Things to know

- The window keeps working while the program waits, and closing it ends the program.
- A click made before the call and not yet read counts, so call `FlushMouse` first to wait for a new click.
- It takes the press off the queue, so `GetMouse` does not see it afterwards.
- It does not give the pointer position: read `MouseX` and `MouseY` after it.
- `WaitMouse` is the same command under its other name.
- Call `Graphics` first: the pointer, buttons and keys are read from the window it opens.

## See also

- `WaitMouse`
- `GetMouse`
- `FlushMouse`
- `WaitKey`
- `MouseX`

## Example

```bb run
Graphics 640,480,0,2
Print "Click in the window. A right click quits."
Repeat
	FlushMouse
	b = MouseWait()
	Print "Button " + b + " at " + MouseX() + "," + MouseY()
Until b = 2
End
```
