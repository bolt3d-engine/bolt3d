Reads the position of the fourth axis of a joystick or game pad, such as a second stick or a throttle.

## Parameters

- `port`: which joystick to ask, counting from 0. Leave it out for the first one. Bolt has no joysticks, so every port gives the same answer.

## Returns

The position as a decimal number. In Bolt it is always 0.0.

## Things to know

- Bolt does not read game pads yet: no joystick is ever attached, so this always gives 0.0. Code written for a pad compiles and runs, but it cannot be tried here; give the player the keyboard as well.
- `JoyUDir` gives the same axis as a whole number instead of a decimal one.

## See also

- `JoyV`
- `JoyUDir`
- `JoyX`
- `JoyType`

## Example

```bb
Graphics 640,480,0,2
SetBuffer BackBuffer()

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"JoyU: " + JoyU()
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```

There is no Run button because Bolt does not read game pads yet.
