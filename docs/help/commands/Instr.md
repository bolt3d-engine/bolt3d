Finds a piece of text inside a string and returns the position where it starts.

## Parameters

- `string$`: the text to search.
- `find$`: the text to look for.
- `from`: the position to start searching at, where 1 is the first character. Leave it out to search from the start. Must be 1 or more.

## Returns

The position of the first match at or after `from`, counted from 1. 0 means there is no match.

## Things to know

- The search is case-sensitive.
- A `from` of 0 or less stops the program with `parameter must be greater than 0`.
- A `from` past the end of the text gives 0.
- An empty `find$` matches at `from` as long as `from` is at most the length of the text plus 1; further on it gives 0.
- To find every match, search again from the position found plus 1.

## See also

- `Mid`
- `Replace`
- `Left`
- `Len`

## Example

```bb run
Graphics 640,480,0,2
text$ = "one two one two"
Print "First 'two': " + Instr(text$, "two")
Print "Second 'two': " + Instr(text$, "two", 6)
Print "'Two': " + Instr(text$, "Two")
Print "Not found gives " + Instr(text$, "three")

; Count how many times "one" appears.
count = 0
p = Instr(text$, "one")
While p > 0
	count = count + 1
	p = Instr(text$, "one", p + 1)
Wend
Print "'one' appears " + count + " times"
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
