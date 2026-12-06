Gives the width, in pixels, of one mode in the list made by `CountGfxModes`.

## Parameters

- `mode`: the mode number, counted from 1 up to the number `CountGfxModes` gave.

## Returns

The width of that mode in pixels.

## Things to know

- Call `CountGfxModes` (or `CountGfxModes3D`) first; it makes the list. A `mode` below 1 or past the end of the list, or any `mode` when the list was never made, stops the program with "Illegal graphics mode index".
- Bolt's list has ten modes, the same on every computer, sorted by width, then height, then depth: 640, 800, 1024, 1280 and 1920 pixels wide, each twice (once at 16 bits and once at 32).
- `SetGfxDriver` empties the list; call `CountGfxModes` again after it.

## See also

- `CountGfxModes`
- `GfxModeHeight`
- `GfxModeDepth`
- `GraphicsWidth`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

n = CountGfxModes()
While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	For i = 1 To n
		Text 10,20 + i * 20,"Mode " + i + " is " + GfxModeWidth(i) + "x" + GfxModeHeight(i) + "x" + GfxModeDepth(i)
	Next
	Flip
Wend
End
```
