Gives smooth random-looking values: nearby points give nearby values, for hills, clouds and wobble.

## Parameters

- `x#`: where to sample.
- `y#`: where to sample in a second direction, for a pattern on a surface. Leave it out for 0.
- `z#`: where to sample in a third direction, for a pattern in space, or a surface that changes over time. Leave it out for 0.

## Returns

A value between -1 and 1. It is 0 on whole-number points, so sample between them: `Noise(x * 0.1)` changes slowly, `Noise(x * 0.9)` quickly.

## Things to know

- It is Ken Perlin's improved noise. The values are the same in every run and on every system, so a level made from them looks the same for every player.
- For a different pattern, move the point: `Noise(x + 100, y)` is unrelated to `Noise(x, y)`. `SeedRnd` does not change it.
- Add a few layers for more detail: `n# = Noise(x * 0.05) + Noise(x * 0.2) * 0.25`.
- The cookbook page "Camera shake" uses it to shake a camera smoothly.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Rnd`
- `SmoothStep`

## Example

```bb run
Graphics 640, 480, 0, 2
For x = 0 To 639
	h# = Noise(x * 0.01) + Noise(x * 0.04, 7.5) * 0.3
	Color 90, 160, 70
	Line x, 240 + h# * 150, x, 479
Next
WaitKey
```
