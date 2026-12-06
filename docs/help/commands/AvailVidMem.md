Returns how many bytes of video memory the graphics card has free.

## Returns

The free video memory in bytes. Bolt always answers 268435456 (256 MB), whatever the machine has.

## Things to know

- The number never changes while a program runs: loading images or textures does not lower it. Do not use it to decide how much a program may load.
- In Blitz3D the number comes from the graphics card. Bolt answers a fixed 256 MB, and `TotalVidMem` answers the same.
- It works without `Graphics`, using the default 400 by 300 window.

## See also

- `TotalVidMem`
- `Graphics`
- `GraphicsDepth`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Text 10,10,"Free video memory: " + AvailVidMem() / 1048576 + " MB"
	Text 10,30,"Total video memory: " + TotalVidMem() / 1048576 + " MB"
	Text 10,60,"Esc: quit"
	Flip
Wend
End
```
