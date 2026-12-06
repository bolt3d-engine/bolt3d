Loads a picture file into a buffer, stretching it to fill the whole buffer.

## Parameters

- `buffer`: a buffer handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. 0 is not accepted here.
- `bmpfile$`: the file name of the picture, with its folder if it is not in the current one. It can be any picture `LoadImage` reads.

## Returns

1 when the picture was loaded, or 0 when the file could not be loaded.

## Things to know

- The picture is scaled to the size of the buffer, so one of another shape is stretched. `TFormFilter` chooses whether the scaling is smoothed.
- The picture is copied as it is, with no mask colour, and replaces what the buffer held. `Viewport` cuts it off; `Origin` is set back to 0,0 on that buffer.
- A handle that is not a buffer, 0 included, stops the program with "Buffer does not exist". To load into the current buffer, pass `GraphicsBuffer()`.
- A picture that is loaded again and again is better kept with `LoadImage` and drawn with `DrawImage`.

## See also

- `SaveBuffer`
- `LoadImage`
- `TFormFilter`
- `BackBuffer`
- `ImageBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

stretched = CreateImage(300,200)
ok = LoadBuffer(ImageBuffer(stretched),"../media/stones.png")

While Not KeyHit(1)
	Cls
	LoadBuffer BackBuffer(),"../media/stones.png"
	DrawImage stretched,20,20
	Color 255,255,255
	Text 10,260,"Whole buffer, then a 300 x 200 image. Loaded: " + ok
	Text 10,280,"Esc: quit"
	Flip
Wend
End
```
