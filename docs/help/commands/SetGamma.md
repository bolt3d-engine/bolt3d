Stores one entry of the gamma table, which maps a colour value to the value shown on screen. In Bolt the table has no effect on the picture.

## Parameters

- `src_red`: the red value to change, 0 to 255.
- `src_green`: the green value to change, 0 to 255.
- `src_blue`: the blue value to change, 0 to 255.
- `dest_red#`: the red value to store for it, 0 to 255 and fractions allowed. Numbers outside the range are cut to it.
- `dest_green#`: the green value to store for it, 0 to 255.
- `dest_blue#`: the blue value to store for it, 0 to 255.

## Things to know

- The three channels are separate: `src_red` and `dest_red` change one entry of the red table, and likewise for green and blue.
- The stored values are kept so that `GammaRed`, `GammaGreen` and `GammaBlue` read them back, but nothing on screen changes. In Blitz3D only a full-screen display used the table, and Bolt has no full-screen display.
- A new `Graphics`, `Graphics3D` or `EndGraphics` call sets every entry back to its own number.
- The values are kept in 16 bits, so reading back 100.5 gives 100.498.
- `UpdateGamma` does nothing.

## See also

- `GammaRed`
- `GammaGreen`
- `GammaBlue`
- `UpdateGamma`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

SetGamma 10,10,10,100.5,200,50
While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	Text 10,40,"Red entry 10 now holds " + GammaRed(10)
	Text 10,60,"Green entry 10 now holds " + GammaGreen(10)
	Text 10,80,"Blue entry 10 now holds " + GammaBlue(10)
	Text 10,100,"Red entry 11 is unchanged: " + GammaRed(11)
	Flip
Wend
End
```
