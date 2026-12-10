Returns the stored gamma value for one green level, the answer to what `SetGamma` put in the table.

## Parameters

- `green`: the green level to look up, 0 to 255. Only the lowest 8 bits are used, so 256 reads the same entry as 0.

## Returns

The stored value as a number from 0 to 255 with decimals. Right after `Graphics` each entry holds its level divided by 257, so `GammaGreen(255)` returns about 0.992 and `GammaGreen(0)` returns 0.

## Things to know

- `SetGamma` changes an entry and this command reads it back. Nothing on screen changes: Bolt keeps the table but does not apply it.
- Every `Graphics` call sets the whole table back to the values above.
- The stored value has 16 bits, so a value read back can differ from the one given by a fraction: `SetGamma` with 100.5 reads back as 100.498.
- It works without `Graphics`, on the default 400 by 300 window.

## See also

- `SetGamma`
- `UpdateGamma`
- `GammaRed`
- `GammaBlue`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

SetGamma 10,10,10,100,150,200
While Not KeyHit(1)
	Cls
	Text 10,10,"Entry 10 after SetGamma 10,10,10,100,150,200"
	Text 10,40,"Red: " + GammaRed(10)
	Text 10,60,"Green: " + GammaGreen(10)
	Text 10,80,"Blue: " + GammaBlue(10)
	Text 10,110,"The screen itself does not change. Esc: quit"
	Flip
Wend
End
```
