Chooses whether keyboard and mouse input is read through DirectInput, a Windows input system, and throws away the input that has not been read yet.

## Parameters

- `enable`: 1 (or any value other than 0) turns it on; 0 turns it off.

## Things to know

- In Blitz3D the switch changes how input is read only in a full-screen display. Bolt reads input one way in a window and in full screen, so here the keyboard and mouse work the same whichever value you pass, on every system.
- The value is remembered: `DirectInputEnabled` gives it back.
- Whatever the value, the call throws away pending input, as `FlushKeys` and `FlushMouse` together do: the `GetKey` and `GetMouse` queues empty and every `KeyHit` and `MouseHit` count goes to 0.
- A key or button held down stays down, so `KeyDown` and `MouseDown` still give 1 for it.
- Old games often call it once at the start; such programs run unchanged.

## See also

- `DirectInputEnabled`
- `FlushKeys`
- `FlushMouse`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

Color 255,255,255
Text 10,10,"Press some keys in the next three seconds."
Flip
Delay 3000

EnableDirectInput False
left = 0
While GetKey() <> 0 : left = left + 1 : Wend

Cls
Text 10,10,"Presses left after EnableDirectInput: " + left
Text 10,30,"DirectInputEnabled() = " + DirectInputEnabled()
Text 10,60,"Esc quits."
Flip
While Not KeyHit(1) : Wend
End
```
