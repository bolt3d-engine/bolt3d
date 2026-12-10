Saves one frame of an image as a picture file in the BMP format.

## Parameters

- `image`: the image handle.
- `bmpfile$`: the file name, with its folder if it is not in the current one.
- `frame`: the frame to save, counting from 0. Leave it out to save the first frame.

## Returns

1 when the file was written, or 0 when it could not be written, for example for an empty name or a folder that does not exist.

## Things to know

- The file is an uncompressed 24-bit BMP whatever the name ends in, so give it a name ending in `.bmp`. The file keeps no mask colour; set it again with `MaskImage` after loading.
- An existing file of that name is overwritten.
- `LoadImage` reads the file back as a one-frame image, and `LoadAnimImage` can cut a file that holds several saved frames.
- A handle that is 0, was never an image or has been freed stops the program with "Image does not exist". A frame outside the image stops it with "Image frame out of range".

## See also

- `SaveBuffer`
- `LoadImage`
- `CreateImage`
- `ImageBuffer`

## Example

The program saves a picture in the temporary folder, loads it back, and deletes the file.

```bb
Graphics 320,240,0,2
SetBuffer BackBuffer()

pic = CreateImage(100,60)
SetBuffer ImageBuffer(pic)
Color 40,60,120 : Rect 0,0,100,60
Color 255,200,0 : Oval 10,5,80,50
SetBuffer BackBuffer()

file$ = SystemProperty$("tempdir") + "bolt-saveimage.bmp"
If SaveImage(pic,file$)
	back = LoadImage(file$)
	DrawImage back,110,90
	Text 10,10,"Saved " + FileSize(file$) + " bytes"
Else
	Text 10,10,"The file could not be written"
EndIf
DeleteFile file$
Text 10,30,"Press a key"
Flip
WaitKey
End
```

This example has no Run button because it writes a file.
