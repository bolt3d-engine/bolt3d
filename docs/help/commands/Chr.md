Returns the one-character string for a character code.

## Parameters

- `ascii`: the character code, 0 to 255. 65 is `A` and 32 is a space.

## Returns

A string one character long.

## Things to know

- Only the lowest 8 bits of `ascii` are used, so 256 gives the same character as 0 and -1 the same as 255. No error is raised.
- Codes 0 to 31 are control characters, for example 9 for a tab and 13 for a carriage return.
- A quotation mark cannot be typed inside a string, so use `Chr(34)` to put one in.
- `Asc` is the opposite: it turns a character into its code.

## See also

- `Asc`
- `String`
- `Upper`
- `Len`

## Example

```bb run
Graphics 640,480,0,2
Print Chr(72) + Chr(105)
Print "A quoted word: " + Chr(34) + "bolt" + Chr(34)

; All the capital letters.
letters$ = ""
For code = 65 To 90
	letters$ = letters$ + Chr(code)
Next
Print letters$
Print "Chr(321) is the same as Chr(65): " + Chr(321)
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
