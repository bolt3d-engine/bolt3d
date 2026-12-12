Tells whether 3D can be shown in a window instead of the full screen.

## Returns

Always 1 in Bolt: 3D can always be shown in a window.

## Things to know

- Programs use it to decide whether to offer a windowed choice. In Bolt the answer is always yes: `Graphics3D` opens a window in every mode but 1, which covers the screen.
- It works without `Graphics`.

## See also

- `Graphics3D`
- `GfxDriver3D`
- `GfxMode3D`
- `CountGfxModes3D`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	If Windowed3D() Then
		Text 10,40,"3D can run in a window"
	Else
		Text 10,40,"3D needs the full screen"
	EndIf
	Flip
Wend
End
```
