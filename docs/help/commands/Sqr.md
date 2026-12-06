Gives the square root of a number: the number that, multiplied by itself, makes the one you passed.

## Parameters

- `float#`: the number. It should be 0 or more.

## Returns

The square root as a float. `Sqr(9)` is 3 and `Sqr(2)` is about 1.41421.

## Things to know

- The name is short for "square root", not "square". To square a number write `x * x` or `x ^ 2`.
- A negative number has no square root. The result is NaN ("not a number"), which prints as `NaN`, and the program goes on. Any sum with NaN is NaN too.
- The distance between two points is `Sqr(dx * dx + dy * dy)`, which is the usual use.

## See also

- `Exp`
- `Log`
- `ATan2`
- `Floor`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	dx# = MouseX() - 320
	dy# = MouseY() - 240
	distance# = Sqr(dx * dx + dy * dy)
	Color 255,200,0
	Line 320,240,MouseX(),MouseY()
	Color 255,255,255
	Text 10,10,"Distance from the centre: " + distance + " pixels"
	Text 10,30,"Move the mouse. Esc: quit"
	Flip
Wend
End
```
