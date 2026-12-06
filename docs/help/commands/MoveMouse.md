Puts the mouse pointer at a place in the window, and makes that the position the program reads.

## Parameters

- `x`: the horizontal position in pixels, counted from the left edge of the window's picture.
- `y`: the vertical position in pixels, counted from the top edge of the window's picture.

## Things to know

- `MouseX` and `MouseY` give the new position straight away, and the pointer on the screen moves there too.
- The speed commands start again from the new place, so the jump is not counted as movement by `MouseXSpeed` and `MouseYSpeed`. Reading the speed and then centring the pointer each frame lets a program turn a view without the pointer reaching the edge of the window.
- The values are not limited to the window: the position read is exactly the one passed. A pointer moved by the user is kept inside the window.
- It moves the user's real pointer, so use it sparingly and give a way to stop, such as Esc.
- Call `Graphics` first: the pointer, buttons and keys are read from the window it opens.

## See also

- `MouseX`
- `MouseY`
- `MouseXSpeed`
- `HidePointer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	If KeyHit(57) Then MoveMouse 320,240

	Cls
	Color 255,255,255
	Text 10,10,"Move the mouse, then press Space to bring it to the centre."
	Text 10,30,"Esc quits."
	Text 10,60,"MouseX: " + MouseX() + "   MouseY: " + MouseY()
	Color 255,200,0
	Oval MouseX() - 5,MouseY() - 5,10,10,True
	Flip
Wend
End
```
