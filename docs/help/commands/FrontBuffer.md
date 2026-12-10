Returns the handle of the front buffer, the picture that is on the screen.

## Returns

A buffer handle, to pass to `SetBuffer`. It is a different number from `BackBuffer()`. The handle stops working when `Graphics`, `Graphics3D` or `EndGraphics` opens a new display.

## Things to know

- After `Graphics` the front buffer is the current buffer, so drawing needs no `SetBuffer` at all. After `Graphics3D` the back buffer is current.
- In Bolt the front and the back buffer are one surface, as in Blitz3D's windowed mode: what is drawn on one is seen on the other. The window is brought up to date every so often even without `Flip`, at the next call that waits or reads input.
- A handle from before a second `Graphics` stops the program with "Buffer does not exist" when it is used.
- For animation draw on `BackBuffer` and call `Flip` once for each frame.

## See also

- `BackBuffer`
- `SetBuffer`
- `GraphicsBuffer`
- `Flip`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer FrontBuffer()

x = 0
While Not KeyHit(1)
	Cls
	Color 60,160,255
	Oval x,200,60,60,True
	Color 255,255,255
	Text 10,10,"Drawn on the front buffer. Esc: quit"
	x = (x + 3) Mod 640
	Delay 16
Wend
End
```
