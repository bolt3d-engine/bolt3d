Sets how far from the focus distance things stay sharp.

## Parameters

- `dof`: a depth-of-field effect made by `CreateDepthOfField`.
- `range#`: the half-width of the sharp band, in world units. The default is 5.

## Things to know

- Things are sharp within the range of the focus distance, and fully blurred at twice the range from it.
- A negative value, or one that is not a number, stops the program with `DepthOfFieldRange: value must be 0 or more`.
- An effect of another kind stops the program with `Camera effect is not a depth of field`.

## See also

- `CreateDepthOfField`
- `DepthOfFieldFocus`
- `DepthOfFieldRadius`

## Example

```bb
DepthOfFieldRange dof, 3
```

The sample [effects.bb](example:effects.bb) uses it.
