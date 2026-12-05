Sets the colour that the whole picture is multiplied by, last of all the filter's steps.

## Parameters

- `filter`: a colour filter made by `CreateColorFilter`.
- `red#`: the red channel, 0 to 255 as in `EntityColor`.
- `green#`: the green channel.
- `blue#`: the blue channel.

## Things to know

- 255,255,255 keeps the picture as it is. That is the default.
- 0 removes a channel. More than 255 makes it stronger.
- A negative value, or one that is not a number, stops the program with `ColorFilterTint: value must be 0 or more`. Infinity stops it with `ColorFilterTint: value must be a number`.
- An effect of another kind stops the program with `Camera effect is not a colour filter`.

## See also

- `CreateColorFilter`
- `ColorFilterBrightness`
- `ColorFilterSaturation`

## Example

```bb
ColorFilterTint filter, 80, 200, 190   ; a blue-green tint, as for an underwater view
```

The sample [effects.bb](example:effects.bb) uses it.
