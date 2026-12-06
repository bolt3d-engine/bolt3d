Returns how many characters a string holds.

## Parameters

- `string$`: the text to measure.

## Returns

The number of characters. An empty string gives 0.

## Things to know

- Spaces, tabs and every other character count, including a character with code 0.
- A number put into a string with `+` is counted by the characters it prints, for example `Len("" + 150)` is 3.
- The last character of a text is `Mid(text$, Len(text$), 1)`.

## See also

- `Left`
- `Right`
- `Mid`
- `Trim`

## Example

```bb run
Graphics 640,480,0,2
Print Len("Bolt3D")
Print Len("")
Print Len("a b")
Print Len("" + 150)

; Print the text backwards.
text$ = "stressed"
out$ = ""
For i = Len(text$) To 1 Step -1
	out$ = out$ + Mid(text$, i, 1)
Next
Print out$
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
