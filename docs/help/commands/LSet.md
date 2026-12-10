Returns a string of an exact length, with the text at the left, filled with spaces on the right or cut short.

## Parameters

- `string$`: the text to fit.
- `size`: the length of the result in characters. 0 gives an empty string.

## Returns

The text padded with spaces on the right up to `size` characters. A longer text is cut to its first `size` characters.

## Things to know

- A negative `size` stops the program with `parameter must be positive`.
- A `size` so large that the result would pass 256 megabytes stops the program with `Out of memory`.
- `RSet` pads on the left instead, which suits numbers.

## See also

- `RSet`
- `Left`
- `String`
- `Len`

## Example

```bb run
Graphics 640,480,0,2
Print "[" + LSet("Bolt", 10) + "]"
Print "[" + LSet("Engine room", 6) + "]"
Print "[" + LSet("Bolt", 0) + "]"

; A table with the names on the left.
Print LSet("Name", 8) + "Score"
Print LSet("Ann", 8) + 120
Print LSet("Robert", 8) + 95
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
