Gives the current state of the random number generator, a number that can be passed to `SeedRnd` to repeat the series from this point.

## Returns

A whole number above 0. A new run starts at 4660. Every `Rnd` or `Rand` call changes it, and `SeedRnd` sets it.

## Things to know

- It is not a random number to use in the game: it is the generator's inner state. Use `Rnd` or `Rand` for numbers.
- Save it, draw some random numbers, then call `SeedRnd` with the saved value to get the same numbers again.
- After `SeedRnd 7`, `RndSeed()` is 7.

## See also

- `SeedRnd`
- `Rnd`
- `Rand`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

saved = RndSeed()
one# = Rnd(100)
two# = Rnd(100)
; Going back to the saved state repeats the numbers.
SeedRnd saved
again# = Rnd(100)

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Seed saved:    " + saved
	Text 10,30,"First draw:    " + one
	Text 10,50,"Second draw:   " + two
	Text 10,70,"After SeedRnd: " + again
	Text 10,90,"State now:     " + RndSeed()
	Text 10,130,"Esc: quit"
	Flip
Wend
End
```
