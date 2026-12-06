Gives the next joystick button that was pressed and has not been read yet.

## Parameters

- `port`: which joystick to ask, counting from 0. Leave it out for the first one. Bolt has no joysticks, so every port gives the same answer.

## Returns

The number of the button, or 0 when none is waiting. In Bolt it is always 0.

## Things to know

- Bolt does not read game pads yet: no joystick is ever attached, so this always gives 0. Code written for a pad compiles and runs, but it cannot be tried here; give the player the keyboard as well.
- `FlushJoy` throws away the presses that were not read.

## See also

- `FlushJoy`
- `JoyDown`
- `JoyHit`
- `GetKey`
- `GetMouse`

## Example

```bb
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"GetJoy: " + GetJoy()
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```

There is no Run button because Bolt does not read game pads yet.
