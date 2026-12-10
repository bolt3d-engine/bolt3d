Gives the angle in degrees whose sine is the given number: the reverse of `Sin`.

## Parameters

- `float#`: a sine, from -1 to 1.

## Returns

An angle in degrees from -90 to 90. `ASin(1)` is 90 and `ASin(0.5)` is 30.

## Things to know

- A value below -1 or above 1 has no angle. The result is the number NaN ("not a number"), which prints as `NaN`, and the program goes on. Any sum with NaN is NaN too.
- Because the sine repeats, there are two angles for each sine. `ASin` returns only the one from -90 to 90.

## See also

- `Sin`
- `ACos`
- `ATan`
- `ATan2`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	; The height of the mouse above the centre line gives a sine from -1 to 1.
	s# = (240 - MouseY()) / 200.0
	If s > 1 Then s = 1
	If s < -1 Then s = -1
	a# = ASin(s)
	Color 80,80,80
	Line 0,240,640,240
	Color 255,200,0
	Line 320,240,320 + Cos(a) * 150, 240 - Sin(a) * 150
	Color 255,255,255
	Text 10,10,"Sine " + s + " is the angle " + a + " degrees"
	Text 10,30,"Move the mouse up and down. Esc: quit"
	Flip
Wend
End
```
