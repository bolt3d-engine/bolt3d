Returns a copy of a string with every lower-case letter changed to upper case.

## Parameters

- `string$`: the text to change.

## Returns

The text in capitals.

## Things to know

- Only the letters a to z change. Accented letters such as `é` and every other character stay as they are.
- The string given in `string$` does not change; use the result.
- Upper-casing both texts first is the way to compare them without regard to case.

## See also

- `Lower`
- `Instr`
- `Replace`
- `Trim`

## Example

```bb run
Graphics 640,480,0,2
Print Upper("Hello, World 123")

; Compare two texts without regard to case.
a$ = "Yes"
b$ = "YES"
If a$ = b$ Then Print "Same" Else Print "Different as typed"
If Upper(a$) = Upper(b$) Then Print "Same in capitals"
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
