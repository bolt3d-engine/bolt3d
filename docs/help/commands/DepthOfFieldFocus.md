Sets the distance from the camera that is in focus.

## Parameters

- `dof`: a depth-of-field effect made by `CreateDepthOfField`.
- `distance#`: the distance in world units along the camera's view. It must be more than 0. The default is 10.

## Things to know

- A value of 0 or less, or one that is not a number, stops the program with `DepthOfFieldFocus: value must be more than 0`.
- An effect of another kind stops the program with `Camera effect is not a depth of field`.

## See also

- `CreateDepthOfField`
- `DepthOfFieldRange`
- `DepthOfFieldRadius`

## Example

```bb
DepthOfFieldFocus dof, 9
```

The sample [effects.bb](example:effects.bb) uses it.
