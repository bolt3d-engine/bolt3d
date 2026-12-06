Returns the character code of the first character of a string.

## Parameters

- `string$`: the text whose first character is wanted. The rest of the text is ignored.

## Returns

A number from 0 to 255. An empty string gives -1.

## Things to know

- Upper-case and lower-case letters have different codes: `A` is 65 and `a` is 97.
- Characters beyond 255 are not stored in a string, so the result is never larger than 255.
- `Chr` is the opposite: it turns a code into a character.

## See also

- `Chr`
- `Left`
- `Mid`
- `Len`

## Example

```bb run
Graphics 640,480,0,2
Print "A is " + Asc("A")
Print "a is " + Asc("a")
Print "Bolt starts with " + Asc("Bolt")
Print "An empty string gives " + Asc("")

; Shift each letter of a word on by one.
word$ = "HAL"
out$ = ""
For i = 1 To Len(word$)
	out$ = out$ + Chr(Asc(Mid(word$, i, 1)) + 1)
Next
Print word$ + " becomes " + out$
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
