Lists the screen modes the display can use and returns how many there are.

## Returns

The number of modes. Bolt always returns 10, on every machine: 640x480, 800x600, 1024x768, 1280x720 and 1920x1080, each at 16 and 32 bits.

## Things to know

- Call it before `GfxModeWidth`, `GfxModeHeight` or `GfxModeDepth`. They read the list this call makes, numbered from 1 to the returned number, and stop the program with "Illegal graphics mode index" for a number outside it or when the list was never made.
- The modes are sorted by width, then height, then depth.
- The list is only information: every `Graphics` mode opens a window in Bolt, and a mode in the list is not needed to open one. `Graphics` accepts any size from 1 to 16384 a side.
- In Blitz3D the list comes from the graphics card, so it differs from one computer to the next. In Bolt it is the same everywhere.
- `SetGfxDriver` clears the list, so call `CountGfxModes` again after it.

## See also

- `GfxModeWidth`
- `GfxModeHeight`
- `GfxModeDepth`
- `GfxModeExists`
- `CountGfxModes3D`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

n = CountGfxModes()
While Not KeyHit(1)
	Cls
	Text 10,10,n + " screen modes. Esc: quit"
	For i = 1 To n
		Text 10,10 + i * 20,i + ": " + GfxModeWidth(i) + " x " + GfxModeHeight(i) + " x " + GfxModeDepth(i)
	Next
	Flip
Wend
End
```
