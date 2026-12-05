Sets how colourful the picture is.

## Parameters

- `filter`: a colour filter made by `CreateColorFilter`.
- `value#`: 1 leaves the picture as it is, which is where it starts. 0 makes it grey. More than 1 makes the colours stronger.

## Things to know

- A negative value or NaN stops the program with `ColorFilterSaturation: value must be 0 or more`. Infinity stops it with `ColorFilterSaturation: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a colour filter`.

## See also

- `CreateColorFilter`
- `ColorFilterBrightness`
- `ColorFilterContrast`

## Example

```bb
ColorFilterSaturation filter, 0   ; black and white
```

The sample [effects.bb](example:effects.bb) uses it.
