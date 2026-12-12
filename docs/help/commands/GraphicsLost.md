Tells whether the graphics device was lost since the program last looked.

## Returns

Always 0 in Bolt: the display is never lost.

## Things to know

- Programs written for a full-screen display used it to find out that the screen had been taken away. Bolt keeps everything, in a window and in full screen, so there is nothing to react to.
- It works without `Graphics`.

## See also

- `Graphics`
- `BufferDirty`
- `FrontBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	If GraphicsLost() Then
		Text 10,40,"The display was lost"
	Else
		Text 10,40,"The display is fine"
	EndIf
	Flip
Wend
End
```
