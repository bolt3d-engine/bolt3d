Writes a line of text to the error output of the program, where it does not disturb what the window shows.

## Parameters

- `text$`: the text to write. It ends with a new line.

## Things to know

- The line does not appear in the window. With `bolt run` it goes to the console's standard error, so it can be told apart from what `Print` writes to standard output.
- It works the same in debug and release mode.
- Use it to follow what a program does while it runs without drawing over the screen.

## See also

- `Print`
- `Write`
- `Stop`

## Example

```bb run
Graphics 640,480,0,2
Color 255,255,255
Text 20,20,"Look at the console for the log lines."
Flip

For i = 1 To 3
	DebugLog "Step " + i + " of 3"
Next
DebugLog "Finished"
WaitKey
```
