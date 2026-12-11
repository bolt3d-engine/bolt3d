Tells whether input is read through DirectInput, a Windows input system, as `EnableDirectInput` last set it.

## Returns

1 when the last `EnableDirectInput` turned it on, else 0. It is 0 until the program calls `EnableDirectInput`, as in a Blitz3D window.

## Things to know

- Bolt always runs in a window and never uses DirectInput, so the value changes nothing about how the keyboard and mouse are read, on any system. It only reports the last setting.

## See also

- `EnableDirectInput`
- `FlushKeys`
- `FlushMouse`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

Color 255,255,255
Text 10,10,"At start: " + DirectInputEnabled()
EnableDirectInput True
Text 10,30,"After EnableDirectInput True: " + DirectInputEnabled()
EnableDirectInput False
Text 10,50,"After EnableDirectInput False: " + DirectInputEnabled()
Text 10,80,"Press any key to quit."
Flip
WaitKey
End
```
