Tells the graphics system that the pixels of a buffer were changed by hand, after writing them with commands such as `WritePixelFast`.

## Parameters

- `buffer`: a buffer handle from `BackBuffer`, `FrontBuffer`, `GraphicsBuffer` or `ImageBuffer`.

## Things to know

- In Bolt the command only checks the handle and then does nothing: pixels written on a buffer show without it. It is kept so that programs written for Blitz3D compile and run.
- A handle that is not a buffer, such as 0, stops the program with "Buffer does not exist".
- Calling it is harmless, so a program may call it after every batch of pixel writes.

## See also

- `LockBuffer`
- `UnlockBuffer`
- `WritePixelFast`
- `BackBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	LockBuffer BackBuffer()
	For x = 100 To 539
		WritePixelFast x,240,$FFFFFF,BackBuffer()
	Next
	UnlockBuffer BackBuffer()
	BufferDirty BackBuffer()
	Text 10,10,"A white line written pixel by pixel. Esc: quit"
	Flip
Wend
End
```
