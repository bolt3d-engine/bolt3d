Tells what kind of joystick is connected to a port, or whether there is none.

## Parameters

- `port`: which joystick to ask, counting from 0. Leave it out for the first one. Bolt has no joysticks, so every port gives the same answer.

## Returns

A whole number for the kind of joystick. In Bolt it is always 0, which means no joystick is connected.

## Things to know

- Bolt does not read game pads yet: no joystick is ever attached, so this always gives 0. Code written for a pad compiles and runs, but it cannot be tried here; give the player the keyboard as well.
- Check it first in a program that offers a pad: a result of 0 means there is nothing to read.

## See also

- `JoyDown`
- `JoyX`
- `GetJoy`
- `WaitJoy`

## Example

```bb
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	If JoyType() = 0
		Text 10,10,"No joystick: use the keyboard"
	Else
		Text 10,10,"Joystick type " + JoyType()
	EndIf
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```

There is no Run button because Bolt does not read game pads yet.
