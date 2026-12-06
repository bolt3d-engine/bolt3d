Throws away the joystick button presses that were not read yet.

## Things to know

- Bolt does not read game pads yet, so there is never anything to throw away and the command does nothing. It is safe to call.
- It is the joystick form of `FlushKeys` and `FlushMouse`.

## See also

- `GetJoy`
- `FlushKeys`
- `FlushMouse`
- `JoyHit`

## Example

```bb
Graphics 640,480,0,2
SetBuffer BackBuffer()
FlushJoy

While Not KeyHit(1)
	Cls
	Color 255,255,255
	Text 10,10,"Button presses waiting: " + GetJoy()
	Text 10,30,"Esc: quit"
	Flip
Wend
End
```

There is no Run button because Bolt does not read game pads yet.
