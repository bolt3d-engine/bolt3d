Gives the colour depth, in bits, of one mode in the list made by `CountGfxModes`.

## Parameters

- `mode`: the mode number, counted from 1 up to the number `CountGfxModes` gave.

## Returns

The depth of that mode in bits: 16 or 32.

## Things to know

- Call `CountGfxModes` (or `CountGfxModes3D`) first; it makes the list. A `mode` below 1 or past the end of the list, or any `mode` when the list was never made, stops the program with "Illegal graphics mode index".
- Bolt's list has ten modes, sorted by width, then height, then depth, so each size appears once at 16 bits and once at 32 bits.
- `SetGfxDriver` empties the list; call `CountGfxModes` again after it.
- The depth is only information. `Graphics` opens a window and `GraphicsDepth` then reports 32 whatever depth you asked for.

## See also

- `CountGfxModes`
- `GfxModeWidth`
- `GfxModeHeight`
- `GfxModeExists`
- `GraphicsDepth`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

n = CountGfxModes()
While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	For i = 1 To n
		Text 10,20 + i * 20,"Mode " + i + ": " + GfxModeDepth(i) + " bits"
	Next
	Flip
Wend
End
```
