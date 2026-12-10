Gives the number of texture layers that the world can put on one surface in one pass.

## Returns

Always 8.

## Things to know

- Open a window with `Graphics3D` first. Before that the command stops the program with `3D Graphics mode not set`.
- The number is the same on every computer.
- It tells nothing about the graphics card in the computer.

## See also

- `GfxDriverCaps3D`
- `HWMultiTex`
- `EntityTexture`
- `TextureBlend`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

units = HWTexUnits()
While Not KeyHit(1)
	Cls
	Text 10, 10, "Texture layers: " + units
	Text 10, 30, "Esc: quit"
	Flip
Wend
End
```
