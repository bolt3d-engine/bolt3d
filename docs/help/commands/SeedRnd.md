Sets where the random number generator starts, so that `Rnd` and `Rand` give a chosen series of numbers.

## Parameters

- `seed`: the starting number. The same seed always gives the same series. Only the low 31 bits count, so a negative seed becomes a large positive one, and a seed of 0 is changed to 1.

## Things to know

- Without `SeedRnd`, every run starts with the seed 4660 and gets the same numbers. This is useful for testing. For different numbers each run, call `SeedRnd MilliSecs()` once, near the start.
- Call it once, not in a loop. Seeding with the same value again restarts the series, and `MilliSecs()` in a fast loop gives nearly the same seed each time.
- To repeat a series, save `RndSeed()` before and pass it to `SeedRnd` later.

## See also

- `RndSeed`
- `Rnd`
- `Rand`
- `MilliSecs`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"The two columns are the same. Esc: quit"
	; The same seed gives the same ten numbers, once on the left and once on the right.
	SeedRnd 42
	For i = 0 To 9
		Color 255,200,0
		Rect 10,40 + i * 40,Rnd(10,300),16,True
	Next
	SeedRnd 42
	For i = 0 To 9
		Color 100,200,255
		Rect 330,40 + i * 40,Rnd(10,300),16,True
	Next
	Flip
Wend
End
```
