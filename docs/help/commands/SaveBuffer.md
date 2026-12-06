Saves the whole of a buffer as a picture file in the BMP format.

## Parameters

- `buffer`: a buffer handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. 0 is not accepted here.
- `bmpfile$`: the file name, with its folder if it is not in the current one.

## Returns

1 when the file was written, or 0 when it could not be written, for example for an empty name or a folder that does not exist.

## Things to know

- The file is an uncompressed 24-bit BMP whatever the name ends in, so give it a name ending in `.bmp`.
- An existing file of that name is overwritten.
- `LoadBuffer` or `LoadImage` reads the file back.
- A handle that is not a buffer, 0 included, stops the program with "Buffer does not exist". To save the current buffer, pass `GraphicsBuffer()`.

## See also

- `LoadBuffer`
- `SaveImage`
- `BackBuffer`
- `ImageBuffer`
- `LoadImage`

## Example

The program saves one picture in the temporary folder and deletes it again.

```bb
Graphics 320,240,0,2
SetBuffer BackBuffer()

Color 40,60,120 : Rect 0,0,320,240
Color 255,200,0 : Oval 60,40,200,160
file$ = SystemProperty$("tempdir") + "bolt-savebuffer.bmp"

If SaveBuffer(BackBuffer(),file$)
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
