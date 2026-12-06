Shows the picture drawn on the back buffer and waits for the next frame, which keeps a program running at a steady speed.

## Parameters

- `vwait`: 1 waits for the next frame before showing the picture. 0 shows it at once, without waiting. Any other value waits. Leave it out to wait.

## Things to know

- Open a window with `Graphics` first, and call `SetBuffer BackBuffer()` so that drawing goes to the back buffer. A loop of `Cls`, drawing and `Flip` gives a picture without flicker.
- In Bolt the front and the back buffer are one surface, so `Flip` copies no pixels: it shows the picture and waits.
- The wait is for a clock of 60 frames a second, whatever rate the monitor has. A loop with one `Flip` in it runs about 60 times a second. With a `vwait` of 0 it runs as fast as the computer can, so a program that moves things by a fixed step then moves at a different speed on each computer.
- Without a `Flip`, the window is still brought up to date every so often, at the next call that waits or reads input.
- `VWait` waits for a frame without showing anything.

## See also

- `BackBuffer`
- `SetBuffer`
- `Cls`
- `VWait`
- `FrontBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

x = 0
While Not KeyHit(1)
	Cls
	Color 255,200,0
	Rect x,200,60,60,True
	Color 255,255,255
	Text 10,10,"Flip shows each finished frame. Esc: quit"
	x = (x + 3) Mod 640
	Flip
Wend
End
```
