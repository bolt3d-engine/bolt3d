Loads a picture file and returns an image that `DrawImage` can draw.

## Parameters

- `bmpfile$`: the file name, with its folder if it is not in the current one. BMP, PNG and JPG files are read.

## Returns

The image handle, or 0 when the file is missing, is not a readable picture, or is too big (more than about 67 million pixels, or wider or taller than the largest picture the computer can draw).

## Things to know

- Always check for 0 before using the handle; drawing with 0 stops the program with "Image does not exist".
- The image has one frame, the mask colour black and the handle at the top-left corner. After `AutoMidHandle True` the handle is in the middle instead.
- Transparency in the file is ignored. To draw a picture with a cut-out shape, give it a background of one colour and set that colour with `MaskImage`.
- A file name without a folder is looked up in the folder of the program's `.bb` file. Use `LoadAnimImage` for a file that holds several frames.
- Loading again and again wastes time and memory: load once, keep the handle, and free it with `FreeImage` when it is no longer needed.

## See also

- `LoadAnimImage`
- `DrawImage`
- `MaskImage`
- `FreeImage`
- `CreateImage`
- `AutoMidHandle`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

stones = LoadImage("../media/stones.png")
rover = LoadImage("../sprites/rover.bmp")
If stones = 0 Or rover = 0 Then RuntimeError "A picture was not found"

x = 0
While Not KeyHit(1)
	Cls
	DrawImage stones,40,40
	x = (x + 3) Mod 640
	DrawImage rover,x,350
	Text 10,10,"stones.png is " + ImageWidth(stones) + " x " + ImageHeight(stones)
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```
