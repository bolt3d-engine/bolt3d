Gives the natural logarithm of a number: the power to which e (about 2.71828) must be raised to make it. It reverses `Exp`.

## Parameters

- `float#`: the number. It should be above 0.

## Returns

The natural logarithm as a float. `Log(1)` is 0, `Log(10)` is about 2.30259 and a number below 1 gives a negative result.

## Things to know

- `Log(0)` gives -Infinity, which prints as `-Infinity`. A negative number gives NaN ("not a number"), which prints as `NaN`. The program goes on in both cases.
- This is the logarithm to base e. For base 10, use `Log10`.
- `Log(x) / Log(2)` gives the logarithm to base 2, for example how many times a number can be halved.

## See also

- `Exp`
- `Log10`
- `Sqr`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	; A curve of Log across the window: it rises fast and then flattens.
	Color 255,200,0
	For px = 1 To 639
		x# = px / 60.0
		Plot px, 440 - Log(x) * 80 - 100
	Next
	Color 255,255,255
	t# = MouseX() / 60.0
	Text 10,10,"Log(" + t + ") = " + Log(t)
	Text 10,30,"Move the mouse left and right. Esc: quit"
	Flip
Wend
End
```
