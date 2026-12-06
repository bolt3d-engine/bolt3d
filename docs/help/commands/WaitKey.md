Stops the program until a key that types a character is pressed, and gives that character's code.

## Returns

The ASCII code of the character typed (65 for a capital A, 97 for a small a, 13 for Enter, 27 for Esc), the same codes `GetKey` gives.

## Things to know

- The window keeps working while the program waits, and closing it ends the program.
- Keys that type no character, such as `F1` or Shift, are passed over and the command goes on waiting. A key pressed before the call and not yet read counts, so call `FlushKeys` first to wait for a new press.
- It takes the press off the queue, so `GetKey` does not see it afterwards.
- It does not give the scan code `KeyDown` and `KeyHit` use.
- Call `Graphics` first: the pointer, buttons and keys are read from the window it opens.

## See also

- `GetKey`
- `FlushKeys`
- `WaitMouse`
- `KeyHit`
- `Input`

## Example

```bb run
Graphics 640,480,0,2
Print "Press any key that types a character."
Print "Esc quits."
Repeat
	FlushKeys
	k = WaitKey()
	If k <> 27 Then Print "Code " + k + " is " + Chr$(k)
Until k = 27
End
```
