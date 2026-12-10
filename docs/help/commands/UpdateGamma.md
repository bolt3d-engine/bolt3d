Applies the gamma table to the screen. In Bolt it does nothing.

## Parameters

- `calibrate`: Bolt ignores it. Leave it out for 0.

## Things to know

- `SetGamma` only stores values in Bolt, and nothing shows them on screen, so there is nothing to update. The call does no harm and a program that uses it still runs.
- It works without `Graphics`.

## See also

- `SetGamma`
- `GammaRed`
- `GammaGreen`
- `GammaBlue`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

SetGamma 255,255,255,128,128,128
UpdateGamma
While Not KeyHit(1)
	Cls
	Color 255,255,255
	Rect 100,100,200,200,True
	Text 10,10,"Esc: quit. The square stays white; the table holds " + GammaRed(255)
	Flip
Wend
End
```
