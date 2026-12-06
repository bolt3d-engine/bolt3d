Returns a string of an exact length, with the text at the right, filled with spaces on the left or cut short.

## Parameters

- `string$`: the text to fit.
- `size`: the length of the result in characters. 0 gives an empty string.

## Returns

The text padded with spaces on the left up to `size` characters. A longer text is cut to its last `size` characters.

## Things to know

- A negative `size` stops the program with `parameter must be positive`.
- A `size` so large that the result would pass 256 megabytes stops the program with `Out of memory`.
- Cutting keeps the end of the text, unlike `LSet`, which keeps the start.

## See also

- `LSet`
- `Right`
- `String`
- `Len`

## Example

```bb run
Graphics 640,480,0,2
Print "[" + RSet("Bolt", 10) + "]"
Print "[" + RSet("Engine room", 6) + "]"
Print "[" + RSet("Bolt", 0) + "]"

; A table with the numbers lined up on the right.
Print "Name   " + RSet("Score", 5)
Print "Ann    " + RSet(120, 5)
Print "Robert " + RSet(95, 5)
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
