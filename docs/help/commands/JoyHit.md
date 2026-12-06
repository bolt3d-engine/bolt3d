Counts how many times a joystick button was pressed since it was last asked.

## Parameters

- `button`: which button to ask about, counting from 1.
- `port`: which joystick to ask, counting from 0. Leave it out for the first one. Bolt has no joysticks, so every port gives the same answer.

## Returns

The number of presses since the last `JoyHit` on that button. In Bolt it is always 0.

## Things to know

- Bolt does not read game pads yet: no joystick is ever attached, so this always gives 0. Code written for a pad compiles and runs, but it cannot be tried here; give the player the keyboard as well.
- `JoyDown` tells whether the button is held now instead of counting presses.

## See also

- `JoyDown`
- `GetJoy`
- `KeyHit`
- `MouseHit`

## Example

```bb
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Presses of button 1: " + JoyHit(1)
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```

There is no Run button because Bolt does not read game pads yet.
