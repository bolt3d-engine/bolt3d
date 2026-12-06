Returns the first characters of a string.

## Parameters

- `string$`: the text to take characters from.
- `count`: how many characters to keep from the start. 0 gives an empty string. A `count` longer than the text gives the whole text.

## Returns

The first `count` characters of `string$`.

## Things to know

- A negative `count` stops the program with `parameter must be positive`.
- The string itself does not change; the result is a new string.
- `Right` takes characters from the end and `Mid` from any position.

## See also

- `Right`
- `Mid`
- `Len`
- `Instr`

## Example

```bb run
Graphics 640,480,0,2
name$ = "Bolt3D Engine"
Print Left(name$, 5)
Print Left(name$, 0) + "|"
Print Left(name$, 100)

; Cut a long line down and mark that it was cut.
line$ = "This line is far too long to fit"
If Len(line$) > 12 Then line$ = Left(line$, 12) + "..."
Print line$
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
