Returns a copy of a string with every upper-case letter changed to lower case.

## Parameters

- `string$`: the text to change.

## Returns

The text in small letters.

## Things to know

- Only the letters A to Z change. Accented letters such as `É` and every other character stay as they are.
- The string given in `string$` does not change; use the result.
- Lower-casing both texts first is the way to compare them without regard to case.

## See also

- `Upper`
- `Instr`
- `Replace`
- `Trim`

## Example

```bb run
Graphics 640,480,0,2
Print Lower("Hello, World 123")

; Search without regard to case.
text$ = "The Quick Brown Fox"
If Instr(text$, "quick") = 0 Then Print "'quick' not found as typed"
If Instr(Lower(text$), "quick") > 0 Then Print "'quick' found in the lower-case text"
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
