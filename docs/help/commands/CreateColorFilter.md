Makes a colour filter effect, which changes the colours of the whole picture: brighter or darker, flatter or harsher, paler or more vivid, or tinted.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Each pixel is multiplied by the brightness, pushed away from middle grey by the contrast, made more or less colourful by the saturation, and then multiplied by the tint, in that order.
- It changes nothing until you change one of its settings with `ColorFilterBrightness`, `ColorFilterContrast`, `ColorFilterSaturation` or `ColorFilterTint`.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.

## See also

- `ColorFilterTint`
- `ColorFilterBrightness`
- `ColorFilterContrast`
- `ColorFilterSaturation`

## Example

```bb
filter = CreateColorFilter()
ColorFilterSaturation filter, 0.3
ColorFilterTint filter, 255, 220, 170   ; a warm, faded look
AddCameraEffect cam, filter
```

The sample [effects.bb](example:effects.bb) uses it (key 3).
