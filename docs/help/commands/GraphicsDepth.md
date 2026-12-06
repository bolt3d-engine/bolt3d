Gives the colour depth of the window in bits.

## Returns

Always 32, whatever depth `Graphics` or `Graphics3D` was asked for.

## Things to know

- It works without `Graphics` and gives 32 there too.
- Every window in Bolt is a 32-bit surface, so the `depth` passed to `Graphics` changes nothing. `GfxModeDepth` reports the depths of the mode list, which has entries of 16 and 32 bits.

## See also

- `Graphics`
- `GraphicsWidth`
- `GraphicsHeight`
- `GfxModeDepth`

## Example

```bb run
Graphics 640,480,16,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	Text 10,40,"Asked for 16 bits, the window has " + GraphicsDepth()
	Flip
Wend
End
```
