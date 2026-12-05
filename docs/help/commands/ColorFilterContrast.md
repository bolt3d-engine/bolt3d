Sets how far the picture's colours are pushed away from middle grey. A higher contrast makes lights lighter and darks darker.

## Parameters

- `filter`: a colour filter made by `CreateColorFilter`.
- `value#`: 1 leaves the picture as it is, which is the default. 0 makes everything middle grey. More than 1 gives more contrast.

## Things to know

- A negative value, or one that is not a number, stops the program with `ColorFilterContrast: value must be 0 or more`.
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
