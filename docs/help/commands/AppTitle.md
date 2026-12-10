Sets the text in the title bar of the program's window and, when given a question, makes closing the window ask it first.

## Parameters

- `title$`: the window title.
- `close_prompt$`: a question to ask when the user closes the window. Leave it out, or pass an empty string, to close without asking.

## Things to know

- Until `AppTitle` is called the title is a single space.
- With a prompt, closing the window shows the question inside the window with "Y / N". Y or Enter ends the program, and N or Esc goes back to it with the display as it was. In Blitz3D the question appears in a message box.
- Without a prompt, closing the window ends the program at its next command that touches the window.

## See also

- `Graphics`
- `End`
- `RuntimeError`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()
AppTitle "Title demo","Really quit the program?"

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"The title bar reads: Title demo"
	Text 10,30,"Close the window to see the question. Esc: quit"
	Flip
Wend
End
```
