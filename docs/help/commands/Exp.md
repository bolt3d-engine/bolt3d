Gives e (about 2.71828) raised to a power: the reverse of `Log`.

## Parameters

- `float#`: the power.

## Returns

e to the power `float#`, as a float. `Exp(0)` is 1 and `Exp(1)` is 2.71828. A negative power gives a number between 0 and 1.

## Things to know

- `Exp` grows quickly. A large power (above about 88) is too big for a float and the result is Infinity, which prints as `Infinity`.
- It is the natural exponential, not 10 to a power. For 10 to a power, write `10 ^ x`.
- `Log(Exp(x))` gives `x` back, apart from rounding.

## See also

- `Log`
- `Log10`
- `Sqr`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	; A curve of Exp across the window: it starts slowly and then climbs.
	Color 255,200,0
	For px = 0 To 639
		x# = (px - 320) / 80.0
		y# = 440 - Exp(x) * 25
		Plot px,y
	Next
	Color 255,255,255
	t# = (MouseX() - 320) / 80.0
	Text 10,10,"Exp(" + t + ") = " + Exp(t)
	Text 10,30,"Move the mouse left and right. Esc: quit"
	Flip
Wend
End
```
