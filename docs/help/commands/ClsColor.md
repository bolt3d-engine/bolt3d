Sets the colour that `Cls` clears the buffer to.

## Parameters

- `red`: the red part, 0 to 255.
- `green`: the green part, 0 to 255.
- `blue`: the blue part, 0 to 255.

## Things to know

- Nothing changes on screen until `Cls` runs. The colour is also not the colour drawing commands use: that is set by `Color`.
- The colour starts as black (0,0,0), and every `Graphics` call sets it back to black.
- A part is not limited to 0 to 255: a larger number spills into the next part, so a `blue` of 256 gives one step of green. Keep the parts in range.
- The colour is stored for the whole program, not for one buffer.

## See also

- `Cls`
- `Color`
- `Graphics`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

n = 0
While Not KeyHit(1)
	n = n + 1
	ClsColor 0,(n Mod 256) / 2,100
	Cls
	Color 255,255,255
	Text 10,10,"The clear colour changes each frame. Esc: quit"
	Flip
Wend
End
```
