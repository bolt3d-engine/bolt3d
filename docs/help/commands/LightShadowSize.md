Sets how big a light's shadow maps are. Bigger maps give sharper shadows.

## Parameters

- `light`: the light.
- `pixels`: the side of each shadow map, from 64 to 2048. The default is 1024. The value is kept as the nearest power of two, and halfway goes up.

## Things to know

- A directional light has three maps of this side, a spot light one, and a point light six of half this side.
- All maps share one atlas of 4096 by 4096 pixels (2048 by 2048 on a graphics card whose largest texture is smaller). Large maps can run out of room. Then the light lights without shadows, and in debug mode a warning says so.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`. A size outside 64 to 2048 stops it with `LightShadowSize must be 64 to 2048`.

## See also

- `LightShadows`
- `LightShadowSoftness`
- `LightShadowDistance`

## Example

```bb
LightShadowSize sun, 2048
```

The island ([world.bb](example:island/world.bb)) uses it for the torches and the sun.
