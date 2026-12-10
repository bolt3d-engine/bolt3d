Tells whether a screen size and colour depth is in the list of display modes.

## Parameters

- `width`: the width of the mode in pixels.
- `height`: the height of the mode in pixels.
- `depth`: the colour depth in bits, 16 or 32 in Bolt's list.

## Returns

1 when the list holds a mode of exactly this width, height and depth, and 0 when it does not.

## Things to know

- It works without `Graphics` and without making the list first.
- Bolt's list is the same on every computer: 640x480, 800x600, 1024x768, 1280x720 and 1920x1080, each at 16 and 32 bits. Any other size or depth, such as 641x480 or 24 bits, gives 0.
- A 0 does not stop `Graphics` from opening a window of that size. Every `Graphics` mode is a window, and a size from 1 to 16384 pixels a side is accepted, as long as the graphics card can hold it.
- To ask about the 3D modes use `GfxMode3DExists`; in Bolt it gives the same answer.

## See also

- `GfxMode3DExists`
- `CountGfxModes`
- `GfxModeWidth`
- `Graphics`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	Text 10,40,"640x480 at 32 bits: " + GfxModeExists(640,480,32)
	Text 10,60,"1024x768 at 16 bits: " + GfxModeExists(1024,768,16)
	Text 10,80,"1024x768 at 24 bits: " + GfxModeExists(1024,768,24)
	Text 10,100,"641x480 at 32 bits: " + GfxModeExists(641,480,32)
	Flip
Wend
End
```
