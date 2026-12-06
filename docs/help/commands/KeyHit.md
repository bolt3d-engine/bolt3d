Counts how many times a key has been pressed since the last time the program asked about it.

## Parameters

- `key`: the scan code of the key, from 0 to 255. Esc is 1, Space is 57 and Enter is 28; `KeyDown` lists more and says how to find the code of any key.

## Returns

The number of presses since the last `KeyHit` for this key, which is 0 when there were none. Asking resets the count for that key to 0, so a second call at once gives 0. A `key` below 0 or above 255 gives 0.

## Things to know

- Holding the key does not count again: only a new press does. Use `KeyDown` to know that a key is held.
- The count keeps building while the program does something else, such as a `Delay`, so the first call afterwards can give more than 1. `FlushKeys` clears the counts first.
- Each key has its own count; asking about one key does not clear another.
- Call `Graphics` first: the pointer, buttons and keys are read from the window it opens.

## See also

- `KeyDown`
- `GetKey`
- `WaitKey`
- `FlushKeys`
- `MouseHit`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

presses = 0
While Not KeyHit(1)
	presses = presses + KeyHit(57)

	Cls
	Color 255,255,255
	Text 10,10,"Press Space (Esc quits)."
	Text 10,40,"Presses so far: " + presses
	If KeyDown(57) Then Text 10,70,"Space is held down now."
	Flip
Wend
End
```
