Writes a line of text in the window at the text cursor, then moves the cursor to the start of the next line.

## Parameters

- `text$`: the text to write. A number is turned into text, so `Print 7` writes 7. Leave it out to write an empty line.

## Things to know

- The text goes where the cursor is: at the top left to begin with, then below the last line. `Locate` moves the cursor, and `Cls` does not.
- It is drawn in the colour `Color` last set and the font `SetFont` last chose.
- When a line would pass the bottom of the window, the whole window scrolls up by just enough, and the strip that is freed takes the `ClsColor` colour.
- `Origin` and `Viewport` have no effect on `Print`, and it draws on the window even when a picture is the current buffer.
- Run with `bolt run`, what a program prints is also written to the console.
- `Write` is the same without the new line, and `Text` draws at a place you give instead of at the cursor.

## See also

- `Write`
- `Input`
- `Locate`
- `Text`
- `DebugLog`

## Example

```bb run
Graphics 640,480,0,2
Color 255,200,0
Print "Counting to five:"
Color 255,255,255
For i = 1 To 5
	Print i
	Delay 300
Next
Print
Print "Done. Press a key."
WaitKey
```
