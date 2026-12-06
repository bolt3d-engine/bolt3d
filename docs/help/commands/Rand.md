Gives a random whole number between two limits, both included, like rolling a die.

## Parameters

- `from`: the lower limit. With only this one given, it is one end of the range and 1 is the other: `Rand(6)` gives 1 to 6.
- `to`: the upper limit. Leave it out to use 1, so that `Rand(6)` is 1, 2, 3, 4, 5 or 6.

## Returns

A whole number from `from` to `to`, both possible. If `from` is larger than `to`, the two are swapped, so `Rand(3,1)` works like `Rand(1,3)`.

## Things to know

- With one argument below 1, the lower limit stays the argument: `Rand(-3)` gives a number from -3 to 1, and `Rand(0)` gives 0 or 1.
- A new run starts the generator at the same place, so a program rolls the same numbers each time it runs. Call `SeedRnd MilliSecs()` once at the start for numbers that differ from run to run.
- `Rand` and `Rnd` share one generator. Every call of either moves it on.

## See also

- `Rnd`
- `SeedRnd`
- `RndSeed`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
SeedRnd MilliSecs()

Dim count(6)

; Count how often each face of a die comes up in 600 rolls.
For i = 1 To 600
	roll = Rand(6)
	count(roll) = count(roll) + 1
Next

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"600 rolls of a die. Esc: quit"
	For face = 1 To 6
		Text 10,20 + face * 30,face + ": " + count(face)
		Color 255,200,0
		Rect 60,20 + face * 30,count(face),16,True
		Color 255,255,255
	Next
	Flip
Wend
End
```
