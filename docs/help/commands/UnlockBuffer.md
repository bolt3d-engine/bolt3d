Ends the lock that `LockBuffer` placed on a buffer, so that the program may draw on it again in the usual way.

## Parameters

- `buffer`: a buffer handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. Leave it out, or pass 0, to unlock the current drawing buffer.

## Things to know

- In Bolt a lock is only a hint, so forgetting `UnlockBuffer` changes nothing that shows. Call it anyway, as Blitz3D needs it.
- Locks count: each `LockBuffer` needs its own `UnlockBuffer`.
- A buffer handle that is not a buffer stops the program with "Buffer does not exist".

## See also

- `LockBuffer`
- `ReadPixelFast`
- `WritePixelFast`
- `BufferDirty`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	LockBuffer BackBuffer()
	For i = 0 To 639
		WritePixelFast i,240,$FFFFFF
		WritePixelFast i,100 + (i Mod 50),$FF8000
	Next
	UnlockBuffer BackBuffer()

	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
