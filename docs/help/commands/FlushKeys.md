Throws away the key presses that have not been read yet, so a program starts a new read with a clean slate.

## Things to know

- It empties the queue that `GetKey` and `WaitKey` read from, and it sets every key's `KeyHit` count to 0.
- A key that is held down stays down: `KeyDown` still gives 1 for it.
- Call it after a pause (a title screen, a loading step or a long `Delay`) so keys pressed meanwhile do not leak into the next step.
- It reads the window's pending events first, so a press made just before the call is thrown away too.

## See also

- `GetKey`
- `WaitKey`
- `KeyHit`
- `FlushMouse`
- `KeyDown`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

Color 255,255,255
Text 10,10,"Round 1: type for three seconds."
Flip
Delay 3000
kept = 0
While GetKey() <> 0 : kept = kept + 1 : Wend

Cls
Text 10,10,"Round 2: type again for three seconds."
Flip
Delay 3000
FlushKeys
flushed = 0
While GetKey() <> 0 : flushed = flushed + 1 : Wend

Cls
Text 10,10,"Presses read without FlushKeys: " + kept
Text 10,30,"Presses read after FlushKeys: " + flushed
Text 10,60,"Esc quits."
Flip
While Not KeyHit(1) : Wend
End
```
