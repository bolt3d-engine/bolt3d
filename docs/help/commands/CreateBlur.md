Makes a blur effect, which blurs the whole picture.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Set the amount of blur with `BlurRadius`. The default is 4 pixels.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.

## See also

- `BlurRadius`
- `CreateDepthOfField`
- `AddCameraEffect`

## Example

```bb
blur = CreateBlur()
BlurRadius blur, 3
AddCameraEffect cam, blur
```

The sample [effects.bb](example:effects.bb) uses it (key 2).
