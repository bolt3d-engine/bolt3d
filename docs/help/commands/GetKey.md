Takes the next typed key from the queue of key presses and gives its character code, or 0 when nothing is waiting.

## Returns

The ASCII code of the character the key typed (65 for a capital A, 97 for a small a, 13 for Enter, 27 for Esc), or 0 when no press is waiting or the key has no character, such as `F1` or a Shift key. A press that has no character is taken off the queue all the same.

## Things to know

- Every press goes into a queue, and each call takes one off in the order they were pressed. Call it in a loop to read everything typed since the last call.
- The queue holds the first 32 presses not yet read. When a program does not read for a long time, later presses are not queued, though `KeyHit` still counts them.
- It gives characters, so Shift changes the code. `KeyDown` and `KeyHit` take the key's scan code and do not care about Shift.
- The arrow keys and the editing keys have fixed codes: Up 28, Down 29, Right 30, Left 31, Insert 3, Delete 4, Home 1, End 2, Page Up 5, Page Down 6.
- `FlushKeys` empties the queue. `WaitKey` is the same but waits for a press and skips keys that have no character.

## See also

- `WaitKey`
- `FlushKeys`
- `KeyHit`
- `KeyDown`
- `GetMouse`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

typed$ = ""
While Not KeyHit(1)
	k = GetKey()
	If k >= 32 And k < 127 Then typed$ = typed$ + Chr$(k)
	If k = 8 And Len(typed$) > 0 Then typed$ = Left$(typed$, Len(typed$) - 1)

	Cls
	Color 255,255,255
	Text 10,10,"Type something (Backspace deletes, Esc quits):"
	Text 10,40,typed$
	Text 10,70,"Last code: " + k
	Flip
Wend
End
```
