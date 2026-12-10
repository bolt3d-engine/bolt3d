Returns a copy of a string with every occurrence of one piece of text swapped for another.

## Parameters

- `string$`: the text to search.
- `from$`: the text to look for.
- `to$`: the text to put in its place. An empty `to$` removes every match.

## Returns

The changed text. If `from$` is not found, the result is the same as `string$`.

## Things to know

- The search is case-sensitive: `"A"` does not match `"a"`.
- Matches are found from left to right and do not overlap, so replacing `"aa"` in `"aaa"` finds it once.
- The replacement text is not searched again, so replacing `"b"` with `"bb"` does not run on for ever.
- An empty `from$` changes nothing and returns `string$` as it is.
- A result longer than 256 megabytes stops the program with `Out of memory`.
- In Blitz3D an empty `from$` makes the program hang. Bolt returns the text unchanged.
- The string given in `string$` does not change; use the result.

## See also

- `Instr`
- `Mid`
- `Upper`
- `Lower`
- `Len`

## Example

```bb run
Graphics 640,480,0,2
a$ = "the cat sat on the mat"
Print Replace(a$, "at", "og")
Print Replace(a$, " ", "")
Print Replace(a$, "the", "a")
Print Replace(a$, "dog", "wolf")
Print Replace("abab", "b", "bb")

; Replace does not change the original.
Print a$
Print "Esc: quit"

While Not KeyHit(1)
	Delay 20
Wend
End
```
