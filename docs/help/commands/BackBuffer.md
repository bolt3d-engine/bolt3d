Returns the handle of the back buffer, the picture a program draws on before it shows it with `Flip`.

## Returns

A buffer handle, to pass to `SetBuffer`. It is a different number from `FrontBuffer()`. The handle stops working when `Graphics`, `Graphics3D` or `EndGraphics` opens a new display.

## Things to know

- A program that draws and flips each frame begins with `SetBuffer BackBuffer()`, then clears, draws and calls `Flip` in a loop. Without `SetBuffer`, `Graphics` leaves the front buffer current. `Graphics3D` makes the back buffer current for you.
- In Bolt the front and the back buffer are one surface, as in Blitz3D's windowed mode: pixels drawn on one are seen on the other, and `Flip` copies nothing. It presents the picture and waits for the next frame.
- A handle from before a second `Graphics` stops the program with "Buffer does not exist" when it is used.
- It works without `Graphics`, using the default 400 by 300 window.

## See also

- `FrontBuffer`
- `SetBuffer`
- `GraphicsBuffer`
- `Flip`
- `Cls`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

x = 0
While Not KeyHit(1)
	Cls
	Color 255,200,0
	Rect x,200,80,80,True
	Color 255,255,255
	Text 10,10,"Drawing on the back buffer. Esc: quit"
	x = (x + 4) Mod 640
	Flip
Wend
End
```
