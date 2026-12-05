Sets how much of the glow is added back to the picture.

## Parameters

- `glow`: a glow effect made by `CreateGlow`.
- `value#`: the amount added. The default is 1. Larger values make a stronger glow.

## Things to know

- An effect of another kind stops the program with `Camera effect is not a glow`.
- A negative value, or one that is not a number, stops the program with `GlowStrength: value must be 0 or more`.

## See also

- `CreateGlow`
- `GlowThreshold`
- `GlowRadius`

## Example

```bb
GlowStrength glow, 0.5
```

The island's tour ([tour.bb](example:island/tour.bb)) uses it.
