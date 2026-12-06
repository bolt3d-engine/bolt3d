Gives the height in pixels that a string takes when drawn in the current font.

## Parameters

- `string$`: the text to measure.

## Returns

The height of one line of the current font in pixels, the same number as `FontHeight()`.

## Things to know

- Open a window with `Graphics` first. The answer follows `SetFont`.
- The string makes no difference: an empty string and one with a new-line character in it both give the height of one line. `Text` draws one line only, so the answer is the height of what it draws.
- Use it with `StringWidth` to put a box round a string.

## See also

- `StringWidth`
- `FontHeight`
- `Text`
- `SetFont`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

f = LoadFont("Arial",28)
SetFont f
label$ = "Boxed text"
w = StringWidth(label$)
h = StringHeight(label$)

While Not KeyHit(1)
	Cls
	Color 255,200,0
	Rect 100 - 6,100 - 6,w + 12,h + 12,False
	Color 255,255,255
	Text 100,100,label$
	Text 100,100 + h + 20,"Width " + w + ", height " + h
	Text 20,460,"Esc: quit"
	Flip
Wend

FreeFont f
End
```
