Throws away the mouse button presses that have not been read yet.

## Things to know

- It empties the queue that `GetMouse` reads from, and it sets the `MouseHit` count of each button to 0.
- A button that is held down stays down: `MouseDown` still gives 1 for it. The pointer position is not changed.
- Call it after a pause, such as a menu or a long `Delay`, so clicks made meanwhile do not leak into the next step.
- It reads the window's pending events first, so a click made just before the call is thrown away too.

## See also

- `GetMouse`
- `MouseHit`
- `MouseDown`
- `FlushKeys`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

Color 255,255,255
Text 10,10,"Round 1: click as often as you like for three seconds."
Flip
Delay 3000
kept = 0
While GetMouse() <> 0 : kept = kept + 1 : Wend

Cls
Text 10,10,"Round 2: click again for three seconds."
Flip
Delay 3000
FlushMouse
flushed = 0
While GetMouse() <> 0 : flushed = flushed + 1 : Wend

Cls
Text 10,10,"Clicks read without FlushMouse: " + kept
Text 10,30,"Clicks read after FlushMouse: " + flushed
Text 10,60,"Esc quits."
Flip
While Not KeyHit(1) : Wend
End
```
