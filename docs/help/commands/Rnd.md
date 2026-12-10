Gives a random decimal number between two limits. The same numbers come in the same order in every run, unless the program calls `SeedRnd`.

## Parameters

- `from#`: the lower limit. With only this one given, it is the upper limit instead and the lower limit is 0.
- `to#`: the upper limit. Leave it out to use 0, so that `Rnd(10)` is a number from 0 to 10.

## Returns

A float from `from#` up to `to#`. The result never equals either limit exactly, but can come very close. If `from#` is larger than `to#`, the numbers are still between the two.

## Things to know

- The numbers are not whole. To pick a whole number, use `Rand`.
- A new run starts the generator at the same place, so a program prints the same numbers each time it runs. Call `SeedRnd MilliSecs()` once at the start for numbers that differ from run to run.
- `Rnd` and `Rand` share one generator. Every call of either moves it on.

## See also

- `Rand`
- `SeedRnd`
- `RndSeed`
- `Floor`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
SeedRnd MilliSecs()

Dim x#(49), y#(49)
For i = 0 To 49
	x(i) = Rnd(10, 630)
	y(i) = Rnd(60, 470)
Next

While Not KeyHit(1)
	Cls
	Color 255,200,0
	For i = 0 To 49
		Oval x(i) - 4, y(i) - 4, 8, 8, True
	Next
	Color 255,255,255
	Text 10,10,"Fifty points with Rnd. Esc: quit"
	Flip
Wend
End
```
