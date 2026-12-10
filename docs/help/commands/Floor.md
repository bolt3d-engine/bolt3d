Rounds a number down to the nearest whole number below it or equal to it, and gives it as a float.

## Parameters

- `float#`: the number to round.

## Returns

The largest whole number that is not above `float#`, as a float. `Floor(2.7)` is 2.0, `Floor(5)` is 5.0 and `Floor(-2.2)` is -3.0.

## Things to know

- For a negative number it goes further from zero: `Floor(-2.2)` is -3, not -2. `Ceil` goes the other way.
- The answer is a float. Assign it to a variable without `#` (an integer) or wrap it in `Int` to get an integer; the value is already whole, so nothing is lost.

## See also

- `Ceil`
- `Sqr`
- `Rnd`
- `Rand`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

value# = -3
While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Number: " + value
	Text 10,30,"Floor:  " + Floor(value)
	Text 10,50,"Ceil:   " + Ceil(value)
	Text 10,90,"Esc: quit"
	value = value + 0.02
	If value > 3 Then value = -3
	Flip
Wend
End
```
