Hides the mouse pointer while it is over the program's window.

## Things to know

- Only the picture of the pointer goes away. `MouseX`, `MouseY` and the buttons work as before, so a game can draw its own cursor at the pointer's position.
- The pointer is shown again by `ShowPointer`. A window starts with the pointer shown.
- The pointer outside the window is not affected.
- It does not move the pointer or keep it inside the window.

## See also

- `ShowPointer`
- `MouseX`
- `MouseY`
- `MoveMouse`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
HidePointer

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"The real pointer is hidden. Esc quits."
	x = MouseX()
	y = MouseY()
	Color 255,200,0
	Oval x - 6,y - 6,12,12,True
	Flip
Wend
ShowPointer
End
```
