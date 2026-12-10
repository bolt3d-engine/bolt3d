Gives the size of the video memory in bytes.

## Returns

Always 268435456, which is 256 megabytes, on every computer.

## Things to know

- The number is fixed and is not read from the graphics card, so it says nothing about the computer. `AvailVidMem` gives the same number.
- It works without `Graphics`.

## See also

- `AvailVidMem`
- `Graphics`
- `GraphicsDepth`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	Text 10,40,"Video memory: " + TotalVidMem() / 1048576 + " megabytes"
	Flip
Wend
End
```
