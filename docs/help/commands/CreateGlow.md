Makes a glow effect: the bright parts of the picture are blurred and added back, so they seem to shine.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Change it with `GlowThreshold`, `GlowStrength` and `GlowRadius`.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.
- It runs inside the camera's viewport, after the camera has drawn.

## See also

- `GlowThreshold`
- `GlowStrength`
- `GlowRadius`
- `AddCameraEffect`

## Example

```bb
glow = CreateGlow()
GlowThreshold glow, 0.9
AddCameraEffect cam, glow
```

The sample [effects.bb](example:effects.bb) uses it (key 1).
