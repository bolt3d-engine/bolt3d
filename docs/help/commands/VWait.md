Waits for the next frame of the screen without showing anything.

## Parameters

- `frames`: how many frames to wait for. Bolt accepts it and always waits for one frame. Leave it out for 1.

## Things to know

- A frame is one tick of a 60 frames a second clock, whatever rate the monitor has, so a call takes about 16 milliseconds.
- `Flip` already waits for the frame, and also shows the picture. Use `VWait` when a program waits for the frame without drawing.
- Passing a larger `frames` does not wait longer. To wait three frames, call `VWait` three times.

## See also

- `Flip`
- `Delay`
- `MilliSecs`
- `ScanLine`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

frames = 0
start = MilliSecs()
While Not KeyHit(1)
	VWait
	frames = frames + 1
	Cls
	Text 10,10,"Esc: quit"
	Text 10,40,frames + " frames in " + (MilliSecs() - start) + " ms"
	Flip False
Wend
End
```
