Sets how far from the camera a directional light's shadows are drawn.

## Parameters

- `light`: the light.
- `distance#`: the distance along the camera's view, in world units. The default is 100.

## Things to know

- The shadows fade out over the last tenth of the distance.
- A shorter distance gives sharper shadows near the camera.
- It is not the light's reach. That is `LightRange`.
- It does not apply to spot and point lights. Their shadows reach 10 times `LightRange`.
- A bad handle stops the program with `Entity does not exist`. An entity that is not a light stops it with `Entity is not a light`. A distance of 0 or less, or one that is not a number or is infinite, stops it with `LightShadowDistance: distance must be more than 0`.

## See also

- `LightShadows`
- `LightShadowSize`
- `LightShadowSoftness`

## Example

```bb
LightShadowDistance sun, 60
```

The island ([world.bb](example:island/world.bb)) uses it for the sun.
