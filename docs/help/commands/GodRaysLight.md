Says which light a god-rays effect streams from.

## Parameters

- `rays`: a god-rays effect made by `CreateGodRays`.
- `light`: the light. 0 means none. It starts as none.

## Things to know

- If you free the light, the rays are left without one.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`.
- An effect of another kind stops the program with `Camera effect is not god rays`.

## See also

- `CreateGodRays`
- `GodRaysStrength`
- `GodRaysLength`

## Example

```bb
GodRaysLight rays, sun
```

The sample [effects.bb](example:effects.bb) uses it.
