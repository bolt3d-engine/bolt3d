Lists the screen modes the display can use for 3D and returns how many there are.

## Returns

The number of modes. Bolt always returns 10, the same list as `CountGfxModes`.

## Things to know

- Every mode in the list can be used for 3D, so `GfxMode3D` returns 1 for each of them.
- Call it before `GfxMode3D`, which stops the program with "Illegal graphics mode index" for a number outside the list or when the list was never made. Calling it makes the list that `GfxModeWidth` and the other mode commands read, too.
- The list is only information: `Graphics3D` opens a window at any size from 1 to 16384 a side, listed or not.
- It works without `Graphics`.

## See also

- `GfxMode3D`
- `GfxMode3DExists`
- `CountGfxModes`
- `Graphics3D`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

n = CountGfxModes3D()
While Not KeyHit(1)
	Cls
	Text 10,10,n + " modes for 3D. Esc: quit"
	For i = 1 To n
		Text 10,10 + i * 20,GfxModeWidth(i) + " x " + GfxModeHeight(i) + " x " + GfxModeDepth(i) + "  3D: " + GfxMode3D(i)
	Next
	Flip
Wend
End
```
