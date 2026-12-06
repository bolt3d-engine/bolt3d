Tells which way a joystick or game pad stick is pushed left or right, as a whole number.

## Parameters

- `port`: which joystick to ask, counting from 0. Leave it out for the first one. Bolt has no joysticks, so every port gives the same answer.

## Returns

A whole number for the direction of the left-right axis. In Bolt it is always 0.

## Things to know

- Bolt does not read game pads yet: no joystick is ever attached, so this always gives 0. Code written for a pad compiles and runs, but it cannot be tried here; give the player the keyboard as well.
- `JoyX` gives the same axis as a decimal number.

## See also

- `JoyX`
- `JoyYDir`
- `JoyHat`
- `JoyType`

## Example

```bb
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"JoyXDir: " + JoyXDir()
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```

There is no Run button because Bolt does not read game pads yet.
