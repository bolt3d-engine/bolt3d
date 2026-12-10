Moves the text cursor of `Print`, `Write` and `Input` to a place in the window.

## Parameters

- `x`: the column of the cursor in pixels, counted from the left of the window. A number below 0 becomes 0, and one beyond the width becomes the width.
- `y`: the row of the cursor in pixels, counted from the top of the window. A number below 0 becomes 0, and one beyond the height becomes the height.

## Things to know

- Open a window with `Graphics` first. The place is in pixels, not in letters: with the default font, one letter is 8 pixels wide and one line is 13 pixels high.
- The next `Print`, `Write` or `Input` starts there. `Print` then goes back to column 0 on the next line.
- A program starts with the cursor at 0,0. `Cls` does not move the cursor, so a program that clears the window and prints again calls `Locate 0,0` first.
- `Origin` and `Viewport` have no effect on the cursor. `Text` does not use it.
- A cursor placed at or near the bottom makes the next `Print` scroll the window up, as it does when text reaches the bottom.

## See also

- `Print`
- `Write`
- `Input`
- `Cls`
- `Text`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

n = 0
While Not KeyHit(1)
	Cls
	Color 255,255,255
	Locate 20,20
	Print "Printed at 20,20"
	Print "and the next line follows it."

	Locate 300 + Sin(n) * 100,240
	Write "Moving "
	Write n

	Locate 20,460
	Print "Esc: quit"
	n = n + 3
	Flip
Wend
End
```
