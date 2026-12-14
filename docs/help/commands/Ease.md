Shapes a value from 0 to 1 with an easing curve, so that movement starts or ends gently, or bounces.

## Parameters

- `t#`: how far along, from 0 to 1. Values outside are held at 0 or 1.
- `kind$`: the curve, such as `"out-cubic"`.

## Returns

0 when `t#` is 0, 1 when it is 1, and the curve between. `back` and `elastic` go a little past 0 or 1 on the way.

## Things to know

- `kind$` is `"linear"`, or `in-`, `out-` or `in-out-` followed by one of `quad`, `cubic`, `quart`, `quint`, `sine`, `expo`, `circ`, `back`, `elastic` or `bounce`. Letter case does not matter.
- `in` starts slowly, `out` ends slowly, `in-out` does both. `out` suits things that arrive, such as a menu sliding in; `in` suits things that leave.
- Any other kind stops the program with an error that lists the kinds.
- Use it with `Lerp`: `x# = Lerp(startX, endX, Ease(t#, "out-back"))`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Lerp`
- `SmoothStep`
- `Clamp`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
For frame = 0 To 90
	t# = frame / 60.0
	Cls
	Color 90, 90, 90 : Text 20, 50, "linear" : Text 20, 130, "out-cubic" : Text 20, 210, "out-bounce"
	Color 255, 200, 40
	Oval Lerp(120, 560, Ease(t#, "linear")), 40, 30, 30
	Oval Lerp(120, 560, Ease(t#, "out-cubic")), 120, 30, 30
	Oval Lerp(120, 560, Ease(t#, "out-bounce")), 200, 30, 30
	Flip
Next
WaitKey
```
