Takes an effect off every camera it is on and frees it. Its handle is no good afterwards.

## Parameters

- `effect`: the effect to free.

## Things to know

- `FreeEffect 0` does nothing.
- Freeing an effect twice stops the program with `Camera effect does not exist`.
- `ClearWorld` does not free effects, but it frees the cameras they were on. All effects are freed when the 3D mode closes.

## See also

- `RemoveCameraEffect`
- `EffectEnable`
- `AddCameraEffect`
