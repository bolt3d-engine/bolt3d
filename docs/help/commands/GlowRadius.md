Sets how far the glow reaches around a bright part.

## Parameters

- `glow`: a glow effect made by `CreateGlow`.
- `pixels#`: the reach, in pixels of a picture 480 pixels high. The default is 8.

## Things to know

- The radius is scaled to the height of the picture drawn into, so a glow looks the same at any resolution.
- A radius must be 0 or more. A negative one, or one that is not a number, stops the program with `GlowRadius: value must be 0 or more`.
- A radius above 64 acts as 64, without an error.
- An effect of another kind stops the program with `Camera effect is not a glow`.

## See also

- `CreateGlow`
- `GlowThreshold`
- `GlowStrength`

## Example

```bb
GlowRadius glow, 14
```

The sample [effects.bb](example:effects.bb) uses it.
