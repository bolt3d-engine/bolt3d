# Menus that slide in

Things that move into place, a menu, a score, a "Level complete" banner, look much better when they slow down as they arrive or overshoot a little and settle. Count the time since the movement started, turn it into a value from 0 to 1, shape that with `Ease`, and place things with `Lerp`.

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
Dim item$(3)
item(0) = "Play" : item(1) = "Load" : item(2) = "Settings" : item(3) = "Quit"

start = MilliSecs()
While Not KeyHit(1)
	If KeyHit(57) Then start = MilliSecs()           ; space plays it again
	t# = (MilliSecs() - start) / 1000.0              ; seconds since the menu opened
	Cls
	For i = 0 To 3
		k# = Clamp((t# - i * 0.08) / 0.5, 0, 1)      ; each item 0.08 s after the one above, 0.5 s to arrive
		x# = Lerp(-220, 220, Ease(k#, "out-back"))
		Color 40, 60, 110 : Rect x#, 120 + i * 64, 200, 48
		Color 255, 255, 255 : Text x# + 100, 144 + i * 64, item(i), True, True
	Next
	Color 150, 150, 150 : Text 10, 10, "Space: again. Esc ends."
	Flip
Wend
```

## How it works

- `(t# - i * 0.08) / 0.5` is how far item `i` is through its own movement; `Clamp` keeps it at 0 before the item starts and at 1 once it has arrived.
- `Ease(k#, "out-back")` starts fast, goes a little past the end and comes back. Try `"out-cubic"` for a plain slow-down or `"out-bounce"` for a bounce.
- `Lerp` turns 0 to 1 into the positions on screen.

## Variations

- **Fading**: use the same `k#` for brightness: `Color 255 * k#, 255 * k#, 255 * k#`.
- **Leaving**: run `k#` from 1 down to 0, or use an `in-` curve, which starts slowly and leaves fast.
- **A score that counts up**: `shown = Lerp(oldScore, newScore, Ease(k#, "out-quad"))`.
