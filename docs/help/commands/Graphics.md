Opens the program's window and sets the size of the drawing area, ready for 2D drawing.

## Parameters

- `width`: the width of the drawing area in pixels, 1 to 16384.
- `height`: the height of the drawing area in pixels, 1 to 16384.
- `depth`: the colour depth in bits. Bolt accepts it and ignores it; the window always has 32. Leave it out for 0.
- `mode`: how the window is opened. Leave it out for 0. 1 covers the whole screen; 0, 2, 3, 6 and 7 open a window. Many programs pass 2, which is a window in Blitz3D too.

## Things to know

- A size outside 1 to 16384, or larger than the biggest picture the graphics card can hold, stops the program with "Unable to set graphics mode". A `mode` that is not one of the numbers above stops it with "Illegal Graphics mode".
- The window shows nothing of the program until it draws. Drawing goes to the front buffer first. Call `SetBuffer BackBuffer()` and finish each frame with `Flip` to avoid flicker.
- Calling `Graphics` again opens a new window size and starts again: images and fonts are freed, the buffer handles from before stop working, and the colour is white, the clear colour black, the origin 0,0 and the viewport the whole window.
- Without any `Graphics` call a program has a 400 by 300 drawing area.
- The user cannot resize the window. In Blitz3D, mode 0 is full screen in the release build; in Bolt it is always a window.
- Full screen (mode 1) keeps the desktop's resolution. The drawing area keeps the size you asked for and is enlarged as far as it fits, with black at the sides if the screen has another shape. The mouse commands still count in your own pixels.
- Alt+Enter (Option+Return on a Mac) switches between the window and the full screen while the program runs. Give a full screen program its own way to quit as well, such as Esc.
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
