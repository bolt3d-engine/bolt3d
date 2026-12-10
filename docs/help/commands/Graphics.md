Opens the program's window and sets the size of the drawing area, ready for 2D drawing.

## Parameters

- `width`: the width of the drawing area in pixels, 1 to 16384.
- `height`: the height of the drawing area in pixels, 1 to 16384.
- `depth`: the colour depth in bits. Bolt accepts it and ignores it; the window always has 32. Leave it out for 0.
- `mode`: how the window is opened. Leave it out for 0. Bolt accepts 0, 1, 2, 3, 6 and 7 and opens the same kind of window for every one of them, so leaving it out is fine. Many programs pass 2, which asks Blitz3D for a window.

## Things to know

- A size outside 1 to 16384, or larger than the biggest picture the graphics card can hold, stops the program with "Unable to set graphics mode". A `mode` that is not one of the numbers above stops it with "Illegal Graphics mode".
- The window shows nothing of the program until it draws. Drawing goes to the front buffer first. Call `SetBuffer BackBuffer()` and finish each frame with `Flip` to avoid flicker.
- Calling `Graphics` again opens a new window size and starts again: images and fonts are freed, the buffer handles from before stop working, and the colour is white, the clear colour black, the origin 0,0 and the viewport the whole window.
- Without any `Graphics` call a program has a 400 by 300 drawing area.
- In Blitz3D, mode 0 is full screen in the release build. In Bolt every mode is a window that the user cannot resize.
- Use `Graphics3D` for a program that draws 3D.

## See also

- `Graphics3D`
- `EndGraphics`
- `SetBuffer`
- `Flip`
- `GraphicsWidth`

## Example

```bb run
Graphics 400,300,0,2
SetBuffer BackBuffer()

x = 0
While Not KeyHit(1)
	Cls
	Color 255,200,0
	Rect x,120,60,60,True
	Color 255,255,255
	Text 10,10,"A " + GraphicsWidth() + " by " + GraphicsHeight() + " window. Esc: quit"
	x = (x + 3) Mod 400
	Flip
Wend
End
```
