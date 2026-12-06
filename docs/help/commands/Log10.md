Gives the logarithm of a number to base 10: how many times 10 is multiplied together to make it.

## Parameters

- `float#`: the number. It should be above 0.

## Returns

The base-10 logarithm as a float. `Log10(1)` is 0, `Log10(10)` is 1 and `Log10(1000)` is 3.

## Things to know

- `Log10(0)` gives -Infinity, which prints as `-Infinity`. A negative number gives NaN ("not a number"), which prints as `NaN`. The program goes on in both cases.
- `Floor(Log10(n)) + 1` is the number of digits in a whole number `n` above 0.
- For the natural logarithm, use `Log`.

## See also

- `Log`
- `Exp`
- `Floor`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

n = 1
While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Number: " + n
	Text 10,30,"Log10:  " + Log10(n)
	Text 10,50,"Digits: " + (Floor(Log10(n)) + 1)
	Text 10,90,"Esc: quit"
	Delay 60
	n = n * 3
	If n > 100000 Then n = 1
	Flip
Wend
End
```
