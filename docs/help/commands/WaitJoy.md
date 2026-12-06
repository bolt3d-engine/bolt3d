Waits until a joystick button is pressed and gives its number.

## Parameters

- `port`: which joystick to ask, counting from 0. Leave it out for the first one. Bolt has no joysticks, so every port gives the same answer.

## Returns

The number of the button that was pressed. In Bolt the command never returns a number.

## Things to know

- Bolt does not read game pads yet, so a program that reaches this command stops with the error `No joystick`. Check `JoyType` first, and do not wait for a pad that may not be there.
- `JoyWait` is the same command under its other name. `GetJoy` does not wait; it gives 0 when no button was pressed.

## See also

- `JoyWait`
- `JoyType`
- `GetJoy`
- `WaitKey`
- `WaitMouse`

## Example

```bb
If JoyType() = 0
	Print "No joystick, so there is nothing to wait for."
Else
	Print "Press a joystick button."
	b = WaitJoy()
	Print "Button " + b
EndIf
Print "Press a key."
WaitKey
End
```

There is no Run button because Bolt does not read game pads yet.
