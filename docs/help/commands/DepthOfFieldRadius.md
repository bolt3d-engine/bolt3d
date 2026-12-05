Sets how strong the blur is for what is fully out of focus.

## Parameters

- `dof`: a depth-of-field effect made by `CreateDepthOfField`.
- `pixels#`: the largest blur radius, in pixels of a picture 480 pixels high. The default is 6.

## Things to know

- The radius is scaled to the height of the picture drawn into.
- A radius must be 0 or more. A negative one, or one that is not a number, stops the program with `DepthOfFieldRadius: value must be 0 or more`.
- A radius above 64 acts as 64, without an error.
- An effect of another kind stops the program with `Camera effect is not a depth of field`.

## See also

- `CreateDepthOfField`
- `DepthOfFieldFocus`
- `DepthOfFieldRange`

## Example

```bb
DepthOfFieldRadius dof, 10
```

The island's tour ([tour.bb](example:island/tour.bb)) uses it.
