Gives the width in pixels that a string takes when drawn in the current font.

## Parameters

- `string$`: the text to measure.

## Returns

The width in pixels. An empty string gives 0.

## Things to know

- Open a window with `Graphics` first. The answer follows `SetFont`, so measure after you choose the font you will draw with.
- In the default font every character is 8 pixels wide, so `"abc"` is 24. Other fonts give each letter its own width.
- Use it to centre or right-align text by hand, or to draw a box around a string. `Text` can centre a string by itself.

## See also

- `StringHeight`
- `FontWidth`
- `Text`
- `SetFont`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

f = LoadFont("Arial",24)
SetFont f
label$ = "Right-aligned at 600"
w = StringWidth(label$)
h = StringHeight(label$)

While Not KeyHit(1)
	Cls
	Color 60,60,120
	Rect 600 - w - 4,100 - 4,w + 8,h + 8
	Color 255,255,255
	Text 600 - w,100,label$
	Text 20,460,"Esc: quit"
	Flip
Wend

FreeFont f
End
```
