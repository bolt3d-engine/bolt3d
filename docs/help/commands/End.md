Stops the program at once, from anywhere in it.

## Things to know

- It works inside a function too: the whole program ends, not only the function.
- A program that runs off its last line in debug mode prints "Program has ended" and waits for a key. `End` closes at once without that wait.

## See also

- `AppTitle`
- `RuntimeError`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

frames = 0
While True
	frames = frames + 1
	If KeyHit(1) Then Quit()
	Cls
	Color 255,255,255
	Text 10,10,"Frames: " + frames + "   Esc: quit"
	Flip
Wend

Function Quit()
	; ends the whole program, not just this function
	End
End Function
```
