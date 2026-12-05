Sets how far the rays reach from the light.

## Parameters

- `rays`: a god-rays effect made by `CreateGodRays`.
- `value#`: the reach as a fraction of the diagonal of the camera's viewport. The default is 0.5. 0 means none.

## Things to know

- A value above 1 acts as 1, without an error.
- A negative value, or one that is not a number, stops the program with `GodRaysLength: value must be 0 to 1`.
- An effect of another kind stops the program with `Camera effect is not god rays`.

## See also

- `CreateGodRays`
- `GodRaysLight`
- `GodRaysStrength`

## Example

```bb
GodRaysLength rays, 0.8
```

The island's tour ([tour.bb](example:island/tour.bb)) uses it.
