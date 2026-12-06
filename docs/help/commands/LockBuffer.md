Prepares a buffer for the fast pixel commands, which are meant to be used between a `LockBuffer` and an `UnlockBuffer`.

## Parameters

- `buffer`: a buffer handle from `BackBuffer`, `FrontBuffer`, `ImageBuffer` or `TextureBuffer`. Leave it out, or pass 0, to lock the current drawing buffer.

## Things to know

- In Bolt a lock is only a hint: `ReadPixelFast`, `WritePixelFast` and `CopyPixelFast` work with or without it, and so do `ReadPixel` and `WritePixel`. Keep the lock anyway, so that the program also suits Blitz3D.
- In Blitz3D the fast commands outside a lock read garbage or crash.
- Locks count: a buffer locked twice stays locked until it has been unlocked twice.
- Unlock every buffer you lock, once for each `LockBuffer`.
- A buffer handle that is not a buffer stops the program with "Buffer does not exist".

## See also

- `UnlockBuffer`
- `ReadPixelFast`
- `WritePixelFast`
- `BufferDirty`
- `BackBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

t = 0
While Not KeyHit(1)
	Cls
	LockBuffer BackBuffer()
	For y = 0 To 479
		For x = 0 To 639
			c = (x + y + t) And 255
			WritePixelFast x,y,c Shl 8 Or $200040
		Next
	Next
	UnlockBuffer BackBuffer()
	t = t + 3

	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
