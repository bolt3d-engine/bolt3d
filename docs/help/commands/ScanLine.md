Gives the line the monitor is drawing at the moment, in programs that wait for a point of the frame.

## Returns

Always 0 in Bolt, which does not follow the monitor's scan.

## Things to know

- A loop that waits for `ScanLine` to reach any line other than 0 never ends in Bolt. To keep a program in step with the frames use `Flip` or `VWait`.
- It works without `Graphics`.

## See also

- `VWait`
- `Flip`
- `Graphics`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Text 10,10,"Esc: quit"
	Text 10,40,"ScanLine gives " + ScanLine()
	Flip
Wend
End
```
