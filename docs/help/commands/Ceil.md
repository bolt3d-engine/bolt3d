Rounds a number up to the nearest whole number above it or equal to it, and gives it as a float.

## Parameters

- `float#`: the number to round.

## Returns

The smallest whole number that is not below `float#`, as a float. `Ceil(2.1)` is 3.0, `Ceil(5)` is 5.0 and `Ceil(-2.7)` is -2.0.

## Things to know

- Any fraction rounds up, however small: `Ceil(2.001)` is 3.
- For a negative number it goes towards zero: `Ceil(-2.7)` is -2.
- The answer is a float. Assign it to a variable without `#` (an integer) or wrap it in `Int` to get an integer; the value is already whole, so nothing is lost.
- `Floor` rounds down instead.

## See also

- `Floor`
- `Sqr`
- `Rnd`
- `Rand`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

; How many 100-pixel pages are needed for a length?
length# = 50
While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Length: " + length
	Text 10,30,"Pages of 100: " + Ceil(length / 100.0)
	Color 255,200,0
	Rect 10,60,length,20,True
	Text 10,100,"Esc: quit"
	length = length + 0.5
	If length > 450 Then length = 50
	Flip
Wend
End
```
