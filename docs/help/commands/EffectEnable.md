Switches an effect on or off on every camera it is on. A switched-off effect stays attached and can be switched on again.

## Parameters

- `effect`: the effect to switch.
- `on`: 0 switches it off, anything else switches it on.

## Things to know

- Effects start switched on.
- A camera whose effects are all switched off draws exactly as a camera with no effects.
- Handle 0 stops the program with `Camera effect does not exist`, as any other bad handle does.
- An underwater view is made this way: a fog, a colour filter and a wobble, switched on while the camera is below the water and off above it.

## See also

- `AddCameraEffect`
- `RemoveCameraEffect`
- `CreateWobble`

## Example

```bb
; Show the glow only while the camera is below y = 0.
If EntityY(cam) < 0 Then EffectEnable glow, 1 Else EffectEnable glow, 0
```

The sample [effects.bb](example:effects.bb) switches one effect on at a time with the number keys.
