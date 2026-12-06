Sets what the picture's colours are multiplied by first, which makes the picture brighter or darker.

## Parameters

- `filter`: a colour filter made by `CreateColorFilter`.
- `value#`: the multiplier. 1 leaves the picture as it is, which is where it starts. 0 makes it black and 2 makes it twice as bright.

## Things to know

- A negative value or NaN stops the program with `ColorFilterBrightness: value must be 0 or more`. Infinity stops it with `ColorFilterBrightness: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a colour filter`.

## See also

- `CreateColorFilter`
- `ColorFilterContrast`
- `ColorFilterSaturation`

## Example

```bb
ColorFilterBrightness filter, 0.6   ; dusk
```

The island's tour ([tour.bb](example:island/tour.bb)) uses it.
