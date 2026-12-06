Makes a depth-of-field effect: what is near the focus distance stays sharp, and what is further in front or behind is blurred, as in a photograph.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Choose the sharp distance with `DepthOfFieldFocus`, how wide the sharp band is with `DepthOfFieldRange` and how strong the blur gets with `DepthOfFieldRadius`.
- Things are sharp within the range of the focus distance and fully blurred at twice the range from it, in front and behind.
- Where nothing was drawn, such as the sky, counts as far away.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.

## See also

- `DepthOfFieldFocus`
- `DepthOfFieldRange`
- `DepthOfFieldRadius`
- `CreateBlur`

## Example

```bb
dof = CreateDepthOfField()
DepthOfFieldFocus dof, 9
DepthOfFieldRange dof, 3
AddCameraEffect cam, dof
```

The sample [effects.bb](example:effects.bb) uses it (key 4).
