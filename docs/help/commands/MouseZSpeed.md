Gives how many notches the mouse wheel has turned since the last time this command was called.

## Returns

The change in `MouseZ` since the previous `MouseZSpeed` call: positive for notches turned away from you, negative for notches turned towards you, 0 when the wheel did not move.

## Things to know

- It compares with the value this command last returned, not with the last frame, so call it once in each pass of the loop.
- `MouseXSpeed`, `MouseYSpeed` and `MouseZSpeed` each keep their own last value.
- The first call gives the whole of `MouseZ`, since the count starts from 0.
- Call `Graphics` first: the pointer, buttons and keys are read from the window it opens.

## See also

- `MouseZ`
- `MouseXSpeed`
- `MouseYSpeed`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

size = 40
While Not KeyHit(1)
	size = size + MouseZSpeed() * 5
	If size < 10 Then size = 10
	If size > 300 Then size = 300

	Cls
	Color 255,255,255
	Text 10,10,"Turn the mouse wheel to change the size (Esc quits)."
	Color 255,200,0
	Oval 320 - size / 2,240 - size / 2,size,size,True
	Flip
Wend
End
```
