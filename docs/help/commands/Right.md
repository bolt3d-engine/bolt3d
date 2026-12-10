Returns the last characters of a string.

## Parameters

- `string$`: the text to take characters from.
- `count`: how many characters to keep from the end. 0 gives an empty string. A `count` longer than the text gives the whole text.

## Returns

The last `count` characters of `string$`.

## Things to know

- A negative `count` stops the program with `parameter must be positive`.
- The string itself does not change; the result is a new string.
- `Left` takes characters from the start and `Mid` from any position.

## See also

- `Left`
- `Mid`
- `Len`
- `RSet`

## Example

```bb run
Graphics 640,480,0,2
file$ = "level01.txt"
Print "Extension: " + Right(file$, 3)
Print "Last character: " + Right(file$, 1)
Print "Whole text: " + Right(file$, 50)
Print "Nothing: [" + Right(file$, 0) + "]"

; Show only the end of a long text.
text$ = "A long message about nothing"
Print "..." + Right(text$, 10)
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
