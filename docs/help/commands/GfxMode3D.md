Tells whether a mode from the list can be used for 3D.

## Parameters

- `mode`: the mode number in the list that `CountGfxModes` or `CountGfxModes3D` made, counted from 1.

## Returns

1 when the mode can be used for 3D, 0 when it cannot. Every mode in Bolt's list returns 1.

## Things to know

- Make the list first with `CountGfxModes3D` (or `CountGfxModes`). A `mode` outside the list, or any `mode` when the list was never made, stops the program with "Illegal graphics mode index".
- To ask about a size without the list, use `GfxMode3DExists`.

## See also

- `CountGfxModes3D`
- `GfxMode3DExists`
- `GfxModeWidth`
- `Graphics3D`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

n = CountGfxModes3D()
While Not KeyHit(1)
	Cls
	For i = 1 To n
		If GfxMode3D(i) Then
			Text 10,10 + i * 20,"Mode " + i + " works in 3D"
		Else
			Text 10,10 + i * 20,"Mode " + i + " is 2D only"
		EndIf
	Next
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
