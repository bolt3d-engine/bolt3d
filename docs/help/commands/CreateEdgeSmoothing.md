Makes an edge-smoothing effect, which smooths jagged edges in the finished picture.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- It has no settings.
- Attach it last, so that it smooths what the other effects made too.
- It works on the finished picture, so it also smooths the edges of cut-out (masked) textures, which `AntiAlias` cannot see. For the edges of ordinary shapes `AntiAlias` is the better choice.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.

## See also

- `AddCameraEffect`
- `CreateBlur`

## Example

```bb
smooth = CreateEdgeSmoothing()
AddCameraEffect cam, smooth   ; after all the other effects
```

The sample [effects.bb](example:effects.bb) uses it (key 7).
