Sets how bright a part of the picture must be to glow.

## Parameters

- `glow`: a glow effect made by `CreateGlow`.
- `value#`: the brightness, from 0 to 1, judged by the brightest colour channel of each pixel. The default is 0.8.

## Things to know

- 0 makes everything glow. 1 or more makes nothing glow.
- A negative value, or one that is not a number, stops the program with `GlowThreshold: value must be 0 or more`. Infinity stops it with `GlowThreshold: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a glow`.

## See also

- `CreateGlow`
- `GlowStrength`
- `GlowRadius`

## Example

```bb
GlowThreshold glow, 0.9   ; only the very brightest parts glow
```

The sample [effects.bb](example:effects.bb) uses it.
