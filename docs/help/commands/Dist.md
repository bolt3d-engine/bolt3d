Gives the distance between two points on a flat surface.

## Parameters

- `x1#`: the x of the first point.
- `y1#`: the y of the first point.
- `x2#`: the x of the second point.
- `y2#`: the y of the second point.

## Returns

The straight-line distance between the points, never negative.

## Things to know

- For points in 3D use `Dist3`, and for two entities `EntityDistance`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Dist3`
- `EntityDistance`

## Example

```bb run
px = 100 : py = 100
ex = 130 : ey = 140
If Dist(px, py, ex, ey) < 60 Then Print "The enemy sees you"
```
