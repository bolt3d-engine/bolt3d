Gives the distance between two points in 3D.

## Parameters

- `x1#`: the x of the first point.
- `y1#`: the y of the first point.
- `z1#`: the z of the first point.
- `x2#`: the x of the second point.
- `y2#`: the y of the second point.
- `z2#`: the z of the second point.

## Returns

The straight-line distance between the points, never negative.

## Things to know

- For two entities, `EntityDistance` is shorter to write; this is for points that are not entities, such as a waypoint read from a file.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `Dist`
- `EntityDistance`

## Example

```bb run
Print Dist3(0, 0, 0, 2, 3, 6)
```
