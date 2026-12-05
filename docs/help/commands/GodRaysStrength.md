Sets how much of the sky's light the rays add to the picture.

## Parameters

- `rays`: a god-rays effect made by `CreateGodRays`.
- `value#`: the amount. It starts at 0.5. 0 means none, and more means stronger rays.

## Things to know

- Above about 0.5 a bright sky washes out.
- A negative value or NaN stops the program with `GodRaysStrength: value must be 0 or more`. Infinity stops it with `GodRaysStrength: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not god rays`.

## See also

- `CreateGodRays`
- `GodRaysLight`
- `GodRaysLength`

## Example

```bb
GodRaysStrength rays, 0.4
```

The sample [effects.bb](example:effects.bb) uses it.
