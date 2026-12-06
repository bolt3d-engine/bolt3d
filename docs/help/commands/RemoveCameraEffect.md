Takes an effect off one camera. The effect stays alive and stays on any other camera it is on.

## Parameters

- `camera`: the camera to take the effect off.
- `effect`: the effect to take off.

## Things to know

- Nothing happens if the effect was not on the camera.
- To stop an effect on every camera and keep it for later, use `EffectEnable`. To get rid of it for good, use `FreeEffect`.
- A bad handle stops the program with `Entity does not exist`, `Entity is not a camera` or `Camera effect does not exist`.

## See also

- `AddCameraEffect`
- `EffectEnable`
- `FreeEffect`
