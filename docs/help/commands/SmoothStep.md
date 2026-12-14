Gives 0 below one edge, 1 above another, and a smooth S-curve between them.

## Parameters

- `edge0#`: where the curve starts to rise from 0.
- `edge1#`: where it reaches 1.
- `value#`: the value to measure.

## Returns

0 when `value#` is at or below `edge0#`, 1 at or above `edge1#`, and between them a curve that starts and ends gently. When the two edges are equal, 0 below that value and 1 at it and above.

## Things to know

- It is the `smoothstep` of shader languages, with its arguments in the same order.
- Use it to fade something in over a distance: `alpha# = SmoothStep(20, 5, distance)` is 1 near and 0 far, because the edges may run backwards.
- `Ease` gives other curves from 0 to 1.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Ease`
- `InvLerp`
- `Clamp`

## Example

```bb run
For x = 0 To 10 Step 2
	Print x + ": " + SmoothStep(2, 8, x)
Next
```
