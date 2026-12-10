Returns a copy of a string without the blank characters at its start and end.

## Parameters

- `string$`: the text to clean up.

## Returns

The text with blanks cut off both ends. A text made only of blanks gives an empty string.

## Things to know

- A blank here is any character that is not a visible ASCII character (`!` to `~`): spaces, tabs, line breaks, control characters and characters 128 to 255.
- Blanks inside the text stay.
- The string given in `string$` does not change; use the result.

## See also

- `Replace`
- `Left`
- `Right`
- `Len`

## Example

```bb run
Graphics 640,480,0,2
a$ = "   spaced out   "
Print "[" + a$ + "]"
Print "[" + Trim(a$) + "]"
Print "Length " + Len(a$) + " becomes " + Len(Trim(a$))

; Tabs and line breaks count as blanks too.
b$ = Chr(9) + "tabbed" + Chr(13) + Chr(10)
Print "[" + Trim(b$) + "]"
Print "[" + Trim("     ") + "]"
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
