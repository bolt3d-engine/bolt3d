Sets how far a wobble effect shifts the picture at most.

## Parameters

- `wobble`: a wobble effect made by `CreateWobble`.
- `value#`: the largest shift, as a fraction of the display's width across and of its height down. The default is 0.01. 0 means no shift.

## Things to know

- A negative value, or one that is not a number, stops the program with `WobbleStrength: value must be 0 or more`.
- An effect of another kind stops the program with `Camera effect is not a wobble`.

## See also

- `CreateWobble`
- `WobbleSpeed`
- `WobbleTexture`

## Example

```bb
WobbleStrength wobble, 0.004
```

The sample [effects.bb](example:effects.bb) uses it.
