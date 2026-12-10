Tells whether a screen size and colour depth is in the list of modes that can be used for 3D.

## Parameters

- `width`: the width of the mode in pixels.
- `height`: the height of the mode in pixels.
- `depth`: the colour depth in bits, 16 or 32 in Bolt's list.

## Returns

1 when the list holds a mode of exactly this width, height and depth, and 0 when it does not.

## Things to know

- It works without `Graphics` and without making the list first.
- Bolt's list is the same on every computer: 640x480, 800x600, 1024x768, 1280x720 and 1920x1080, each at 16 and 32 bits. Any other size or depth, such as 641x480 or 24 bits, gives 0.
- A 0 does not stop `Graphics3D` from opening a window of that size. Every `Graphics3D` mode is a window, and a size from 1 to 16384 pixels a side is accepted, as long as the graphics card can hold it.
- `GfxModeExists` answers the same question and gives the same results.

## See also

- `GfxModeExists`
- `GfxMode3D`
- `CountGfxModes3D`
- `Graphics3D`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	Text 10,40,"640x480 at 32 bits for 3D: " + GfxMode3DExists(640,480,32)
	Text 10,60,"800x600 at 16 bits for 3D: " + GfxMode3DExists(800,600,16)
	Text 10,80,"800x600 at 24 bits for 3D: " + GfxMode3DExists(800,600,24)
	Text 10,100,"700x500 at 32 bits for 3D: " + GfxMode3DExists(700,500,32)
	Flip
Wend
End
```
