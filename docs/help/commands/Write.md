Writes text in the window at the text cursor and leaves the cursor just after it, so that the next text continues on the same line.

## Parameters

- `text$`: the text to write. A number is turned into text.

## Things to know

- The text goes where the cursor is, in the colour `Color` last set and the font `SetFont` last chose. The cursor then moves right by the width of the text.
- Use `Print` to end the line: `Print` with nothing after it moves to the next line without writing anything.
- `Locate` moves the cursor, and `Cls` does not.
- `Origin` and `Viewport` have no effect on `Write`.
- Text that would pass the bottom of the window scrolls the window up, as with `Print`.
- Run with `bolt run`, what a program writes is also written to the console.

## See also

- `Print`
- `Input`
- `Locate`
- `Text`

## Example

```bb run
Graphics 640,480,0,2
Color 255,255,255
Write "Loading"
For i = 1 To 5
	Write "."
	Delay 300
Next
Print " done"
Print "Press a key."
WaitKey
```
