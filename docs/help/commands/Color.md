Sets the colour that drawing commands use from now on.

## Parameters

- `red`: the red part, 0 to 255.
- `green`: the green part, 0 to 255.
- `blue`: the blue part, 0 to 255.

## Things to know

- `Rect`, `Oval`, `Line`, `Plot`, `Text`, `Print` and `Write` draw in this colour. `Cls` does not: it uses the colour from `ClsColor`.
- The colour starts as white (255,255,255), and every `Graphics` call sets it back to white.
- A part is not limited to 0 to 255: a larger number spills into the next part, so a `blue` of 256 gives one step of green. Keep the parts in range.
- `ColorRed`, `ColorGreen` and `ColorBlue` read the colour back.
- The colour belongs to the program, not to a buffer: it stays when `SetBuffer` changes the buffer.

## See also

- `ClsColor`
- `ColorRed`
- `Rect`
- `Text`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,0,0
	Rect 40,100,140,140,True
	Color 0,255,0
	Rect 250,100,140,140,True
	Color 0,0,255
	Rect 460,100,140,140,True
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
