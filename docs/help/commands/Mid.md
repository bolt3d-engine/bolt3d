Returns a piece cut out of the middle of a string, or everything from a position to the end.

## Parameters

- `string$`: the text to cut from.
- `start`: the position of the first character to take, where 1 is the first character. Must be 1 or more.
- `count`: how many characters to take. Leave it out, or pass a negative number, to take everything to the end. 0 gives an empty string.

## Returns

The piece of text. A `start` past the end of the text gives an empty string.

## Things to know

- A `start` of 0 or less stops the program with `parameter must be greater than 0`. Positions count from 1, not from 0.
- A `count` that runs past the end of the text stops at the end; it is not an error.
- To get one character at a time, use `Mid(text$, i, 1)` in a loop from 1 to `Len(text$)`.

## See also

- `Left`
- `Right`
- `Len`
- `Instr`

## Example

```bb run
Graphics 640,480,0,2
text$ = "Hello, world"
Print Mid(text$, 8, 5)
Print Mid(text$, 8)
Print "[" + Mid(text$, 20) + "]"

; Spell the text one character at a time.
out$ = ""
For i = 1 To Len(text$)
	out$ = out$ + Mid(text$, i, 1) + "."
Next
Print out$
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
