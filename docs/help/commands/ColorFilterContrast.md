Sets how far the picture's colours are pushed away from middle grey. A higher contrast makes lights lighter and darks darker.

## Parameters

- `filter`: a colour filter made by `CreateColorFilter`.
- `value#`: 1 leaves the picture as it is, which is where it starts. 0 makes everything middle grey. More than 1 gives more contrast.

## Things to know

- A negative value or NaN stops the program with `ColorFilterContrast: value must be 0 or more`. Infinity stops it with `ColorFilterContrast: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a colour filter`.

## See also

- `CreateColorFilter`
- `ColorFilterBrightness`
- `ColorFilterSaturation`

## Example

```bb
ColorFilterContrast filter, 1.3
```

The island's tour ([tour.bb](example:island/tour.bb)) uses it.
