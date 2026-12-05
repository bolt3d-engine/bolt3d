Makes a wobble effect: the picture wavers as if you saw it through water or a heat haze, and the waver changes with time.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Set how far the picture shifts with `WobbleStrength`, how fast the waves move with `WobbleSpeed`, and, if you want your own pattern, the pattern with `WobbleTexture`.
- The waves follow the program's clock, the `MilliSecs` value at each `RenderWorld`. Set `WobbleSpeed` to 0 for a still picture.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.
- An underwater view is a wobble, a colour filter and fog, switched on with `EffectEnable` while the camera is below the water.

## See also

- `WobbleStrength`
- `WobbleSpeed`
- `WobbleTexture`
- `EffectEnable`

## Example

```bb
wobble = CreateWobble()
WobbleStrength wobble, 0.004
AddCameraEffect cam, wobble
```

The sample [effects.bb](example:effects.bb) uses it (key 5).
