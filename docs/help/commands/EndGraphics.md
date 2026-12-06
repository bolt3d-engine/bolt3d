Closes the current graphics display and frees what belongs to it, so that a program can open a new one.

## Things to know

- Bolt keeps a window open: after `EndGraphics` the display is the default 400 by 300 one, and `GraphicsWidth()` and `GraphicsHeight()` return 400 and 300.
- Every image and font the program loaded or created is freed, so their handles stop working. The 3D world made by `Graphics3D` is freed too.
- `FrontBuffer()` and `BackBuffer()` give new handles. A handle taken earlier stops the program with "Buffer does not exist" when it is used.
- The drawing colour goes back to white, the clear colour to black, and the current buffer to the front buffer.
- Calling `Graphics` or `Graphics3D` again does all of this too, so `EndGraphics` is needed only when the program should go on with the plain default display.

## See also

- `Graphics`
- `Graphics3D`
- `FreeImage`
- `FrontBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

frames = 0
While Not KeyHit(1)
	Cls
	Text 10,10,"Window " + GraphicsWidth() + " x " + GraphicsHeight()
	Text 10,30,"EndGraphics runs after 120 frames. Esc: skip"
	Flip
	frames = frames + 1
	If frames >= 120 Then Exit
Wend

EndGraphics
Print "After EndGraphics: " + GraphicsWidth() + " x " + GraphicsHeight()
Print "Press Esc to quit"
While Not KeyHit(1)
	Delay 10
Wend
End
```
