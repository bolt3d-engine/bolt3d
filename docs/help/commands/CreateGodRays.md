Makes a god-rays effect: light seems to stream from a light through gaps in what stands in front of it. The sky seen around those things is smeared away from the light.

## Returns

The handle of the new effect. Attach it to a camera with `AddCameraEffect`.

## Things to know

- Tell it which light the rays come from with `GodRaysLight`. Without a light, nothing is drawn.
- Nothing is drawn either when the light is hidden or behind the camera.
- A point or spot light's place is its position. For a directional light the place is where its sun would be.
- Change the amount with `GodRaysStrength` and the reach with `GodRaysLength`.
- Without `Graphics3D` the program stops with `3D Graphics mode not set`.

## See also

- `GodRaysLight`
- `GodRaysStrength`
- `GodRaysLength`

## Example

```bb
rays = CreateGodRays()
GodRaysLight rays, sun
AddCameraEffect cam, rays
```

The sample [effects.bb](example:effects.bb) uses it (key 6).
