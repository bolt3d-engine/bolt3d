Tells whether a joystick button is held down now.

## Parameters

- `button`: which button to ask about, counting from 1.
- `port`: which joystick to ask, counting from 0. Leave it out for the first one. Bolt has no joysticks, so every port gives the same answer.

## Returns

1 while the button is held and 0 when it is not. In Bolt it is always 0.

## Things to know

- Bolt does not read game pads yet: no joystick is ever attached, so this always gives 0. Code written for a pad compiles and runs, but it cannot be tried here; give the player the keyboard as well.
- `JoyHit` counts presses instead of reporting the state now.

## See also

- `JoyHit`
- `GetJoy`
- `KeyDown`
- `MouseDown`

## Example

```bb
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Button 1 held: " + JoyDown(1)
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```

There is no Run button because Bolt does not read game pads yet.
