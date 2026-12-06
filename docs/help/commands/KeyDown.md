Tells whether a key is being held down right now.

## Parameters

- `key`: the scan code of the key, from 0 to 255. A scan code numbers a place on the keyboard, not a letter, so it does not change with Shift or Caps Lock. Some codes: Esc 1, the digit row 2 to 11 (1 to 9, then 0), Q W E R T Y U I O P 16 to 25, A S D F G H J K L 30 to 38, Z X C V B N M 44 to 50, Enter 28, Space 57, left Shift 42, left Ctrl 29, F1 to F10 59 to 68, and the arrows Up 200, Left 203, Right 205 and Down 208.

## Returns

1 while the key is down and 0 when it is not. A `key` below 0 or above 255 gives 0.

## Things to know

- To find the scan code of a key not listed above, run a short program that loops `For k = 1 To 255` and prints `k` whenever `KeyDown(k)` is 1, then press that key. Keys on the number pad and the right-hand Ctrl and Alt have codes of their own, different from the main keys.
- It reports the state at the moment of the call, so a quick tap between two calls is missed. Use `KeyHit` to count presses.
- Any number of keys can be asked in one frame, so a program can see Left and Space held together.
- Call `Graphics` first: the keys are read from the window it opens.
- `FlushKeys` does not change what `KeyDown` says for a key that is still held.

## See also

- `KeyHit`
- `GetKey`
- `WaitKey`
- `MouseDown`
- `FlushKeys`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

x = 320
y = 240
While Not KeyHit(1)
	If KeyDown(203) Then x = x - 3
	If KeyDown(205) Then x = x + 3
	If KeyDown(200) Then y = y - 3
	If KeyDown(208) Then y = y + 3
	If KeyDown(57) Then Color 255,80,80 Else Color 255,200,0

	Cls
	Rect x - 15,y - 15,30,30,True
	Color 255,255,255
	Text 10,10,"Arrow keys move, Space turns it red, Esc quits."
	Flip
Wend
End
```
