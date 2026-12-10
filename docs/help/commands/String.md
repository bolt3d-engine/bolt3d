Builds a new string by repeating a piece of text a number of times.

## Parameters

- `string$`: the text to repeat.
- `repeat`: how many copies to join together. 0 or less gives an empty string.

## Returns

The repeated text. An empty `string$` or a `repeat` of 0 or less gives an empty string and no error.

## Things to know

- The result may be at most 256 megabytes. A longer one stops the program with `Out of memory`.
- To pad a string to a fixed width, `LSet` and `RSet` are shorter than building the padding with `String`.

## See also

- `LSet`
- `RSet`
- `Len`
- `Replace`

## Example

```bb run
Graphics 640,480,0,2
Print String("-", 20)
Print String("ab", 5)
Print "[" + String("x", 0) + "]"
Print "Length: " + Len(String("hello ", 3))
Print String("=", 20)
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
