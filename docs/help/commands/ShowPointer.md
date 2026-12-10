Shows the mouse pointer again over the program's window after `HidePointer` hid it.

## Things to know

- A window starts with the pointer shown, so the command matters only after `HidePointer`.
- It changes only the picture of the pointer. `MouseX`, `MouseY` and the buttons work the same either way.
- The pointer outside the window is not affected.
- It does not move the pointer.

## See also

- `HidePointer`
- `MouseX`
- `MouseY`
- `MoveMouse`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

shown = True
While Not KeyHit(1)
	If KeyHit(57)
		shown = Not shown
		If shown Then ShowPointer Else HidePointer
	EndIf

	Cls
	Color 255,255,255
	Text 10,10,"Space shows or hides the pointer. Esc quits."
	If shown Then Text 10,40,"Pointer shown" Else Text 10,40,"Pointer hidden"
	Color 255,200,0
	Oval MouseX() - 5,MouseY() - 5,10,10,True
	Flip
Wend
ShowPointer
End
```
